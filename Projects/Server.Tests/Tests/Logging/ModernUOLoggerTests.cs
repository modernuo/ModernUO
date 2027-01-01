using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using Microsoft.Extensions.Logging;
using Server.Logging;
using Xunit;
using MsLogger = Microsoft.Extensions.Logging.ILogger;
using MsLogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace Server.Tests.Logging;

public class ModernUOLoggerTests
{
    private sealed record Line(MsLogLevel Level, string Text, Exception Exception, KeyValuePair<string, object>[] Values);

    private sealed class Sink(MsLogLevel minimum = MsLogLevel.Information) : ILoggerProvider, MsLogger
    {
        public readonly List<Line> Lines = [];
        public readonly ManualResetEventSlim Gate = new(true);
        public int Thread;

        public MsLogger CreateLogger(string categoryName) => this;

        public void Dispose()
        {
        }

        public IDisposable BeginScope<TState>(TState state) => null;

        public bool IsEnabled(MsLogLevel logLevel) => logLevel >= minimum;

        public void Log<TState>(
            MsLogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter
        )
        {
            Gate.Wait();
            Thread = Environment.CurrentManagedThreadId;
            lock (Lines)
            {
                Lines.Add(
                    new Line(
                        logLevel, formatter(state, exception), exception,
                        [..(IReadOnlyList<KeyValuePair<string, object>>)state]
                    )
                );
            }
        }
    }

    private sealed class Changing
    {
        public string Name = "before";

        public override string ToString() => Name;
    }

    private static string Format(Action<Server.Logging.ILogger> log)
    {
        var sink = new Sink();
        log(new ModernUOLogger(sink));
        return Assert.Single(sink.Lines).Text;
    }

    [Fact]
    public void FormatsLikeTheTemplatesExpect()
    {
        Assert.Equal("Moved 5 to 1.50", Format(l => l.Information("Moved {Count} to {Ratio:F2}", 5, 1.5)));
        Assert.Equal("0x0A", Format(l => l.Information("0x{PacketId:X2}", (byte)10)));
        Assert.Equal("True null", Format(l => l.Information("{Flag} {Nothing}", true, (string)null)));
        Assert.Equal("Running", Format(l => l.Information("{State}", WorldState.Running)));
        Assert.Equal("127.0.0.1", Format(l => l.Information("{Address}", IPAddress.Loopback)));
        Assert.Equal("[1, 2]", Format(l => l.Information("{Values}", new List<int> { 1, 2 })));
        Assert.Equal("Zoë 日本", Format(l => l.Information("{Name}", "Zoë 日本")));
        Assert.Equal("1234567", Format(l => l.Information("{A}{B}{C}{D}{E}{F}{G}", 1, 2, 3, 4, 5, 6, 7)));
        Assert.Equal("{x} 1", Format(l => l.Information("{{x}} {A}", 1)));
        Assert.Equal("1 {Missing}", Format(l => l.Information("{A} {Missing}", 1)));
        Assert.Equal("{not a hole} {", Format(l => l.Information("{not a hole} {", 1)));
        Assert.Equal("plain {Text}", Format(l => l.Information("plain {Text}")));
    }

    [Fact]
    public void FormatsLongValues()
    {
        var text = new string('x', 20_000);
        Assert.Equal($"<{text}>", Format(l => l.Information("<{Text}>", text)));
    }

    [Fact]
    public void SinksReceiveNamedValuesAndTheTemplate()
    {
        var sink = new Sink();
        var exception = new InvalidOperationException();
        new ModernUOLogger(sink).Error(exception, "{Account} bought {Amount}", "bob", 5);

        var line = Assert.Single(sink.Lines);
        Assert.Equal(MsLogLevel.Error, line.Level);
        Assert.Same(exception, line.Exception);
        Assert.Equal(
            [new("Account", "bob"), new("Amount", 5), new("{OriginalFormat}", "{Account} bought {Amount}")],
            line.Values
        );
    }

    [Fact]
    public void ObjectsAreReadDuringTheCall()
    {
        var sink = new Sink();
        sink.Gate.Reset();
        using var queued = new QueuedLoggerProvider(sink, 10);
        var changing = new Changing();

        new ModernUOLogger(queued.CreateLogger("")).Information("{Value}", changing);
        changing.Name = "after";
        sink.Gate.Set();
        queued.Dispose();

        Assert.Equal("before", Assert.Single(sink.Lines).Text);
    }

    [Fact]
    public void ALevelThatIsOffAllocatesNothing()
    {
        var logger = new ModernUOLogger(new Sink());
        logger.Debug("{A} {B} {C} {D} {E} {F}", 1, "b", 3L, 4.0, true, 'f');

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            logger.Debug("{A} {B} {C} {D} {E} {F}", i, "b", 3L, 4.0, true, 'f');
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void AStuckSinkDoesNotHoldUpTheCaller()
    {
        var sink = new Sink();
        sink.Gate.Reset();
        using var queued = new QueuedLoggerProvider(sink, 10);
        var logger = new ModernUOLogger(queued.CreateLogger(""));

        for (var i = 0; i < 100; i++)
        {
            logger.Information("{Index}", i);
        }

        Assert.InRange(queued.Dropped, 89, 90);

        sink.Gate.Set();
        queued.Dispose();

        Assert.NotEqual(Environment.CurrentManagedThreadId, sink.Thread);
        Assert.Equal("0", sink.Lines[0].Text);
        Assert.Contains(sink.Lines, line => line.Level == MsLogLevel.Warning && line.Text.Contains("dropped"));
    }

    [Fact]
    public void AFailingSinkIsIsolated()
    {
        using var queued = new QueuedLoggerProvider(new FailingProvider(), 10);
        var logger = new ModernUOLogger(queued.CreateLogger(""));
        logger.Information("one");
        logger.Information("two");
        queued.Dispose();

        Assert.Equal(0, queued.Dropped);
    }

    private sealed class FailingProvider : ILoggerProvider, MsLogger
    {
        public MsLogger CreateLogger(string categoryName) => this;

        public void Dispose()
        {
        }

        public IDisposable BeginScope<TState>(TState state) => null;

        public bool IsEnabled(MsLogLevel logLevel) => true;

        public void Log<TState>(
            MsLogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter
        ) => throw new InvalidOperationException();
    }
}
