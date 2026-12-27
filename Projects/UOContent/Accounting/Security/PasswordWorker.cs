/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: PasswordWorker.cs                                               *
 *                                                                       *
 * This program is free software: you can redistribute it and/or modify  *
 * it under the terms of the GNU General Public License as published by  *
 * the Free Software Foundation, either version 3 of the License, or     *
 * (at your option) any later version.                                   *
 *                                                                       *
 * You should have received a copy of the GNU General Public License     *
 * along with this program.  If not, see <http://www.gnu.org/licenses/>. *
 *************************************************************************/

using System;
using System.Collections.Concurrent;
using System.Threading;
using Server.Logging;
using Server.Network;

namespace Server.Accounting.Security;

/// <summary>
/// Work for the password thread, which must not touch game state. A login verifies and may rehash; a password
/// change only hashes.
/// </summary>
internal sealed class PasswordJob
{
    public Account Account;

    /// <summary>The job is skipped once this connection is gone. Null for a password change.</summary>
    public NetState State;

    public string StoredHash;

    // Both algorithms are read on the loop: AccountSecurity.CurrentAlgorithm can change under the worker
    public PasswordProtectionAlgorithm StoredAlgorithm;

    /// <summary>Phrase to verify, or null to skip verification.</summary>
    public string VerifyPhrase;

    /// <summary>Phrase to hash, or null when nothing needs writing.</summary>
    public string HashPhrase;

    public PasswordProtectionAlgorithm TargetAlgorithm;

    /// <summary>Runs before the other jobs. Never set for a password change: those must keep their order.</summary>
    public bool First;

    /// <summary>Runs on the game loop.</summary>
    public Action<PasswordJob, PasswordOutcome> OnComplete;
}

internal readonly struct PasswordOutcome
{
    /// <summary>Also true when there was nothing to verify.</summary>
    public readonly bool Verified;

    /// <summary>Null when nothing was hashed.</summary>
    public readonly string Hash;

    public PasswordOutcome(bool verified, string hash)
    {
        Verified = verified;
        Hash = hash;
    }
}

/// <summary>
/// Runs password hashing off the game loop, where an Argon2 verify costs ~8.9 ms.
///
/// Keep it to one thread. It then takes at most an equal share of one core from the loop, holds one hashing arena,
/// and applies password changes in the order they were made. A <see cref="PasswordJob.First"/> login can overtake
/// a change, but it only rehashes the older password, so the change still wins.
/// </summary>
internal sealed class PasswordWorker
{
    private static readonly ILogger logger = LogFactory.GetLogger(typeof(PasswordWorker));

    // Above the highest network.maxConnections, and a connection has one check at a time. Not a flood defense: a
    // lower cap would reject real players.
    private const int MaxPending = 16384;

    // Nothing signals the end of a save freeze, so the worker polls for it
    private const int SaveGatePollMs = 50;

    private static PasswordWorker _instance;

    // Needs a spare core. Off in DEBUG, where the inline path is easier to follow.
    internal static readonly bool Enabled =
#if DEBUG
        false;
#else
        Environment.ProcessorCount >= 4;
#endif

    private readonly Thread _thread;
    private readonly AutoResetEvent _work = new(false);
    private readonly ConcurrentQueue<PasswordJob> _firstQueue = [];
    private readonly ConcurrentQueue<PasswordJob> _queue = [];

    private int _pending;
    private volatile bool _exit;

    private PasswordWorker()
    {
        _thread = new Thread(Execute)
        {
            IsBackground = true,
            Name = "Password Worker"
        };

        _thread.Start();
    }

    private static PasswordWorker Instance => _instance ??= new PasswordWorker();

    /// <summary>Queues a job. Returns false when full.</summary>
    internal static bool TryEnqueue(PasswordJob job) => Instance.TryEnqueueCore(job);

    private bool TryEnqueueCore(PasswordJob job)
    {
        if (Volatile.Read(ref _pending) >= MaxPending)
        {
            return false;
        }

        Interlocked.Increment(ref _pending);
        (job.First ? _firstQueue : _queue).Enqueue(job);
        _work.Set();

        return true;
    }

    // A save freeze needs every core, and its threads are already spinning during PendingSave
    private static bool CanRunNow() => World.WorldState is WorldState.Running or WorldState.WritingSave;

    private void Execute()
    {
        while (!_exit)
        {
            if (_firstQueue.IsEmpty && _queue.IsEmpty)
            {
                _work.WaitOne();
                continue;
            }

            if (!CanRunNow())
            {
                _work.WaitOne(SaveGatePollMs);
                continue;
            }

            if (!_firstQueue.TryDequeue(out var job) && !_queue.TryDequeue(out job))
            {
                continue;
            }

            Interlocked.Decrement(ref _pending);

            // Running never goes back to true, so a stale read can waste a hash but not skip a live connection
            if (job.State?.Running == false)
            {
                continue;
            }

            PasswordOutcome outcome;

            try
            {
                outcome = Compute(job);
            }
            catch (Exception ex)
            {
                // The connection still needs a reply
                logger.Error(ex, "Password work failed for {Username}", job.Account?.Username);
                outcome = new PasswordOutcome(false, null);
            }

            Core.LoopContext.Post(() => Apply(job, outcome));
        }
    }

    private static PasswordOutcome Compute(PasswordJob job)
    {
        if (job.VerifyPhrase != null &&
            !AccountSecurity.GetPasswordProtection(job.StoredAlgorithm)
                .ValidatePassword(job.StoredHash, job.VerifyPhrase))
        {
            return new PasswordOutcome(false, null);
        }

        return new PasswordOutcome(
            true,
            job.HashPhrase == null
                ? null : AccountSecurity.GetPasswordProtection(job.TargetAlgorithm).EncryptPassword(job.HashPhrase)
        );
    }

    private static void Apply(PasswordJob job, PasswordOutcome outcome)
    {
        // The connection can drop while the result waits for the loop
        if (job.State?.Running == false)
        {
            return;
        }

        if (outcome.Verified && outcome.Hash != null)
        {
            job.Account.ApplyPasswordWrite(outcome.Hash, job.TargetAlgorithm);
        }

        job.OnComplete?.Invoke(job, outcome);
    }

    /// <summary>
    /// Sets a password. It may not be written yet when this returns: <paramref name="onDone"/> runs on the loop
    /// once it is.
    /// </summary>
    internal static void SetPassword(Account account, string plainPassword, Action<bool> onDone)
    {
        if (!Enabled)
        {
            account.SetPassword(plainPassword);
            onDone?.Invoke(true);
            return;
        }

        var job = new PasswordJob
        {
            Account = account,
            HashPhrase = account.GetRehashPhrase(plainPassword),
            TargetAlgorithm = AccountSecurity.CurrentAlgorithm,
            OnComplete = (_, outcome) => onDone?.Invoke(outcome.Hash != null)
        };

        if (!TryEnqueue(job))
        {
            // Unlike a login, a password change must not be dropped
            account.SetPassword(plainPassword);
            onDone?.Invoke(true);
        }
    }

    /// <summary>For tests.</summary>
    internal static PasswordOutcome ComputeInline(PasswordJob job) => Compute(job);

    // Drops pending jobs: nothing saves the world after this point
    internal static void Stop() => _instance?.StopThread();

    // A crash does not raise the Shutdown event
    internal static void OnCrashed(ServerCrashedEventArgs e) => Stop();

    private void StopThread()
    {
        _exit = true;
        _work.Set();
        _thread.Join(TimeSpan.FromSeconds(5));
    }
}
