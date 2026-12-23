/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: NetState.AccountLogins.cs                                       *
 *                                                                       *
 * This program is free software: you can redistribute it and/or modify  *
 * it under the terms of the GNU General Public License as published by  *
 * the Free Software Foundation, either version 3 of the License, or     *
 * (at your option) any later version.                                   *
 *                                                                       *
 * You should have received a copy of the GNU General Public License     *
 * along with this program.  If not, see <http://www.gnu.org/licenses/>. *
 *************************************************************************/

using System.Collections.Generic;
using System.Runtime.InteropServices;
using Server.Accounting;

namespace Server.Network;

public partial class NetState
{
    // Password checks one account can have waiting from addresses it never logged in from
    internal const int MaxPasswordChecksFromNewAddresses = 2;

    // The newest connection logged in to each account
    private static readonly Dictionary<IAccount, NetState> _accountLogins = [];

    private static readonly Dictionary<IAccount, List<NetState>> _passwordChecks = [];

    private IAccount _passwordCheckAccount;
    private bool _passwordCheckFromKnownAddress;

    /// <summary>
    /// Reserves a password check for this connection, until its account is set or cleared. Returns false when the
    /// account has too many waiting, and the login must then be rejected. A known address is one the account has
    /// logged in from: those have a check of their own, so logins from elsewhere cannot keep the owner out.
    /// </summary>
    public bool TryReservePasswordCheck(IAccount account, bool knownAddress)
    {
        ReleasePasswordCheck();

        ref var waiting = ref CollectionsMarshal.GetValueRefOrAddDefault(_passwordChecks, account, out _);
        waiting ??= [];

        var fromNewAddresses = 0;

        for (var i = 0; i < waiting.Count; i++)
        {
            var ns = waiting[i];

            if (!ns._running || ns._disconnectQueued)
            {
                continue;
            }

            // The one already waiting keeps its place: replacing it would let a flood push the check back forever
            if (ns.Address.IsSameSubscriber(Address))
            {
                return false;
            }

            if (!ns._passwordCheckFromKnownAddress)
            {
                fromNewAddresses++;
            }
        }

        if (!knownAddress && fromNewAddresses >= MaxPasswordChecksFromNewAddresses)
        {
            return false;
        }

        waiting.Add(this);
        _passwordCheckAccount = account;
        _passwordCheckFromKnownAddress = knownAddress;
        return true;
    }

    private void ReleasePasswordCheck()
    {
        if (_passwordCheckAccount == null)
        {
            return;
        }

        if (_passwordChecks.TryGetValue(_passwordCheckAccount, out var waiting))
        {
            waiting.Remove(this);

            if (waiting.Count == 0)
            {
                _passwordChecks.Remove(_passwordCheckAccount);
            }
        }

        _passwordCheckAccount = null;
    }

    /// <summary>
    /// Keeps one connection per account outside the world. A newer login replaces the one at the server or character
    /// list, which would otherwise stay open for as long as its client likes. Connections in the world are left alone.
    /// </summary>
    private void TrackAccountLogin()
    {
        if (!_running)
        {
            return;
        }

        ref var newest = ref CollectionsMarshal.GetValueRefOrAddDefault(_accountLogins, _account, out _);
        var older = newest;
        newest = this;

        if (older is { _running: true, Mobile: null } && older != this)
        {
            older._disconnectReason = "Replaced by a newer login to the same account.";
            older.Drop();
        }
    }

    private void UntrackAccountLogin()
    {
        if (_account != null && _accountLogins.TryGetValue(_account, out var newest) && newest == this)
        {
            _accountLogins.Remove(_account);
        }
    }
}
