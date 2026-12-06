using System;
using Server.Network;

namespace Server.Engines.BuffIcons;

/// <summary>
/// The oldest client that can draw each buff icon. The buff bar arrived in 5.0.2b, but most icon IDs
/// shipped in later clients, which only know the IDs that existed when they were built.
/// </summary>
public static class BuffIconClientVersions
{
    // Each version is the first archived classic client whose icon table (built in code at startup) holds the
    // icons; the archived build before it does not. A build between the two may already have them, so these err on
    // the strict side. IDs were not released in order (TalonStrike predates HitLowerAttack), so every range is
    // explicit. Icons before Sleep shipped with the buff bar itself.
    private static readonly (BuffIcon First, BuffIcon Last, ClientVersion Version)[] _ranges =
    [
        (BuffIcon.Sleep, BuffIcon.Fly, new ClientVersion(7, 0, 0, 0)),
        (BuffIcon.Inspire, BuffIcon.DespairTarget, new ClientVersion(7, 0, 7, 0)),
        (BuffIcon.Unknown425, BuffIcon.Unknown425, new ClientVersion(7, 0, 8, 2)),
        (BuffIcon.FishPie, BuffIcon.FishPie, new ClientVersion(7, 0, 9, 0)),
        (BuffIcon.HitLowerAttack, BuffIcon.Feint, new ClientVersion(7, 0, 16, 0)),
        (BuffIcon.TalonStrike, BuffIcon.TalonStrike, new ClientVersion(7, 0, 9, 0)),
        (BuffIcon.PsychicAttack, BuffIcon.ConsecrateWeapon, new ClientVersion(7, 0, 16, 0)),
        (BuffIcon.GrapesOfWrath, BuffIcon.Unknown465, new ClientVersion(7, 0, 29, 2)), // Publish 80
        (BuffIcon.CityTradeDeal, BuffIcon.CityTradeDeal, new ClientVersion(7, 0, 29, 97)),
        (BuffIcon.HumilityDebuff, BuffIcon.FistsOfFury, new ClientVersion(7, 0, 45, 82)),
        (BuffIcon.BarrabHemolymphConcentrate, BuffIcon.SakkhraProphylaxis, new ClientVersion(7, 0, 49, 62)),
        (BuffIcon.Sparks, BuffIcon.BoneBreakerImmune, new ClientVersion(7, 0, 55, 27)),
        (BuffIcon.UnknownGoblin, BuffIcon.UnknownGoblin, new ClientVersion(7, 0, 60, 47)),
        (BuffIcon.UnknownRedDrop, BuffIcon.UnknownStar, new ClientVersion(7, 0, 61, 1)),
        (BuffIcon.FeintDebuff, BuffIcon.FeintDebuff, new ClientVersion(7, 0, 64, 1)),
        (BuffIcon.CaddelliteInfused, BuffIcon.PotionGloriousFortune, new ClientVersion(7, 0, 68, 1)),
        (BuffIcon.MysticalPolymorphTotem, BuffIcon.UnknownDebuff, new ClientVersion(7, 0, 73, 12)),
        (BuffIcon.ChaliceOfPilfering, BuffIcon.ChaliceOfPilfering, new ClientVersion(7, 0, 94, 2)),
        (BuffIcon.BattleLust, BuffIcon.BattleLust, new ClientVersion(7, 0, 97, 23)),
        (BuffIcon.StaminaProtection, BuffIcon.NerveStrike, new ClientVersion(7, 0, 98, 3)),
        (BuffIcon.Unknown4AB, BuffIcon.Unknown4AC, new ClientVersion(7, 0, 104, 0)),
        (BuffIcon.ParalyzeImmune, BuffIcon.ParalyzeImmune, new ClientVersion(7, 0, 104, 36)),
        (BuffIcon.HonorableExecutionDebuff, BuffIcon.HonorableExecutionDebuff, new ClientVersion(7, 0, 114, 40)),
        (BuffIcon.LuckStatue, BuffIcon.LuckAccessory, new ClientVersion(7, 0, 116, 40)),
        (BuffIcon.Unknown4B1, BuffIcon.Unknown4B1, new ClientVersion(7, 0, 117, 0)),
    ];

    private const BuffIcon FirstIcon = BuffIcon.DismountPrevention;

    private static readonly ClientVersion[] _minimumVersions = BuildLookup();
    private static readonly ClientVersion _newest = FindNewest();

    private static ClientVersion FindNewest()
    {
        ClientVersion newest = null;

        for (var i = 0; i < _ranges.Length; i++)
        {
            if (newest == null || _ranges[i].Version > newest)
            {
                newest = _ranges[i].Version;
            }
        }

        return newest;
    }

    private static ClientVersion[] BuildLookup()
    {
        var lastIcon = FirstIcon;

        for (var i = 0; i < _ranges.Length; i++)
        {
            if (_ranges[i].Last > lastIcon)
            {
                lastIcon = _ranges[i].Last;
            }
        }

        var lookup = new ClientVersion[lastIcon - FirstIcon + 1];

        for (var i = 0; i < _ranges.Length; i++)
        {
            var (first, last, version) = _ranges[i];

            for (var icon = first; icon <= last; icon++)
            {
                ref var slot = ref lookup[icon - FirstIcon];

                if (slot != null)
                {
                    throw new InvalidOperationException($"Buff icon {icon} is in more than one client version range.");
                }

                slot = version;
            }
        }

        return lookup;
    }

    /// <summary>
    /// Returns the oldest client that knows <paramref name="icon"/>, or null when the buff bar alone is enough.
    /// </summary>
    public static ClientVersion GetMinimumVersion(BuffIcon icon)
    {
        var index = icon - FirstIcon;

        if (index < 0)
        {
            return null;
        }

        // An ID past the last known icon can only be newer still.
        return index < _minimumVersions.Length ? _minimumVersions[index] : _newest;
    }

    public static bool CanSendBuffIcon(this NetState ns, BuffIcon icon)
    {
        if (ns?.BuffIcon != true)
        {
            return false;
        }

        var minimum = GetMinimumVersion(icon);
        return minimum == null || ns.Version >= minimum;
    }
}
