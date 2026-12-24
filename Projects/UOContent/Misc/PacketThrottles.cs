using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Server.Json;
using Server.Logging;

namespace Server.Network;

public static class PacketThrottles
{
    private const int MaxDelay = 5000;
    private const int MaxBurst = 100;

    // A delay of 0 is no throttle. Slot is only reserved once the packet has had one.
    private record struct PacketThrottle(int Delay, int Burst, int Slot);

    private static readonly PacketThrottle[] _throttles = new PacketThrottle[0x100];
    private static readonly ILogger logger = LogFactory.GetLogger(typeof(PacketThrottles));
    private const string ThrottlesConfiguration = "Configuration/throttles.json";

    public static void Configure()
    {
        CommandSystem.Register("GetThrottle", AccessLevel.Administrator, GetThrottle);
        CommandSystem.Register("SetThrottle", AccessLevel.Administrator, SetThrottle);
    }

    public static void Initialize()
    {
        var path = Path.Join(Core.BaseDirectory, ThrottlesConfiguration);

        if (File.Exists(path))
        {
            var throttles = JsonConfig.Deserialize<SortedDictionary<string, JsonElement>>(path);
            foreach (var (k, v) in throttles)
            {
                if (!Utility.ToInt32(k, out var packetId))
                {
                    logger.Warning("Packet Throttles: Error deserializing {Key} from {Path}", k, ThrottlesConfiguration);
                    continue;
                }

                if (packetId is < 0 or > 0xFF || !TryParseThrottle(v, out var delay, out var burst))
                {
                    logger.Warning("Packet Throttles: Invalid throttle {Key} from {Path}", k, ThrottlesConfiguration);
                    continue;
                }

                Apply(packetId, delay, burst);
            }
        }
        else
        {
            Apply(0x03, 25, 1);  // Speech
            Apply(0xAD, 25, 1);  // Speech
            Apply(0x12, 25, 1);  // Text Commands
            Apply(0x75, 500, 1); // Rename request
        }

        SaveThrottles();
    }

    // Either a delay, or { "delay": 25, "burst": 5 }
    internal static bool TryParseThrottle(JsonElement value, out int delay, out int burst)
    {
        burst = 1;

        if (value.ValueKind == JsonValueKind.Number)
        {
            return value.TryGetInt32(out delay) && delay >= 0;
        }

        delay = 0;

        if (value.ValueKind != JsonValueKind.Object ||
            !value.TryGetProperty("delay", out var delayValue) || delayValue.ValueKind != JsonValueKind.Number ||
            !delayValue.TryGetInt32(out delay) || delay < 0)
        {
            return false;
        }

        return !value.TryGetProperty("burst", out var burstValue) ||
               burstValue.ValueKind == JsonValueKind.Number && burstValue.TryGetInt32(out burst) &&
               burst is >= 1 and <= MaxBurst;
    }

    private static unsafe void Apply(int packetId, int delay, int burst)
    {
        ref var throttle = ref _throttles[packetId];

        if (delay > 0)
        {
            // Burst is only 0 before the first throttle
            var slot = throttle.Burst == 0 ? NetState.ReserveThrottleSlot() : throttle.Slot;
            throttle = new PacketThrottle(delay, burst, slot);
            IncomingPackets.RegisterThrottler(packetId, &Throttle);
        }
        else
        {
            throttle.Delay = 0;
            IncomingPackets.RegisterThrottler(packetId, null);
        }
    }

    [Usage("GetThrottle <packetID>")]
    [Description("Gets throttle for the given packet.")]
    public static void GetThrottle(CommandEventArgs e)
    {
        if (e.Length != 1)
        {
            e.Mobile.SendMessage("Invalid Command Format. Should be [GetThrottle <packetID>");
            return;
        }

        var packetID = e.GetInt32(0);

        if (packetID is < 0 or > 0xFF)
        {
            e.Mobile.SendMessage("Invalid Command Format. PacketID must be between 0 and 0xFF.");
            return;
        }

        var throttle = _throttles[packetID];

        if (throttle.Delay == 0)
        {
            e.Mobile.SendMessage($"Packet 0x{packetID:X2} is not throttled.");
            return;
        }

        e.Mobile.SendMessage($"Packet 0x{packetID:X2} throttle is currently {throttle.Delay}ms with a burst of {throttle.Burst}.");
    }

    [Usage("SetThrottle <packetID> <timeInMilliseconds> [burst]")]
    [Description("Sets a throttle for the given packet, and how many can arrive at once before it applies.")]
    public static void SetThrottle(CommandEventArgs e)
    {
        if (e.Length is < 2 or > 3)
        {
            e.Mobile.SendMessage("Invalid Command Format. Should be [SetThrottle <packetID> <timeInMilliseconds> [burst]");
            return;
        }

        var packetID = e.GetInt32(0);
        var delay = e.GetInt32(1);
        var burst = e.Length == 3 ? e.GetInt32(2) : 1;

        if (packetID is < 0 or > 0xFF)
        {
            e.Mobile.SendMessage("Invalid Command Format. PacketID must be between 0 and 0xFF.");
            return;
        }

        if (delay is < 0 or > MaxDelay)
        {
            e.Mobile.SendMessage($"Invalid Command Format. Delay must be between 0 and {MaxDelay} milliseconds.");
            return;
        }

        if (burst is < 1 or > MaxBurst)
        {
            e.Mobile.SendMessage($"Invalid Command Format. Burst must be between 1 and {MaxBurst}.");
            return;
        }

        Apply(packetID, delay, burst);
        SaveThrottles();

        if (delay > 0)
        {
            e.Mobile.SendMessage($"Set throttle for packet 0x{packetID:X2} to {delay}ms with a burst of {burst}.");
        }
        else
        {
            e.Mobile.SendMessage($"Removed throttle for packet 0x{packetID:X2}.");
        }
    }

    private static void SaveThrottles()
    {
        SortedDictionary<string, object> table = [];
        for (var i = 0; i < _throttles.Length; i++)
        {
            var (delay, burst, _) = _throttles[i];

            if (delay != 0)
            {
                table[$"0x{i:X2}"] = burst == 1 ? delay : new { delay, burst };
            }
        }

        var path = Path.Join(Core.BaseDirectory, ThrottlesConfiguration);
        JsonConfig.Serialize(path, table);
    }

    public static bool Throttle(int packetId, NetState ns)
    {
        if (ns.Mobile is not { AccessLevel: AccessLevel.Player })
        {
            return false;
        }

        var throttle = _throttles[packetId];
        return !ns.TryTakePacket(throttle.Slot, throttle.Delay, throttle.Burst);
    }
}
