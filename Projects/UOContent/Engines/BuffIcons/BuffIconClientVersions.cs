using Server.Network;

namespace Server.Engines.BuffIcons;

/// <summary>
/// The oldest client that can draw each buff icon. The buff bar arrived in 5.0.2b, but most icon IDs
/// shipped in later clients, which only know the IDs that existed when they were built.
/// </summary>
public static class BuffIconClientVersions
{
    /// <summary>
    /// Returns the oldest client that knows <paramref name="icon"/>, or null when the buff bar alone is enough.
    /// </summary>
    public static ClientVersion GetMinimumVersion(BuffIcon icon) =>
        icon switch
        {
            // Each version is the first archived client whose binary maps the icon to its gump; the archived build
            // before it does not. A build between the two may already have it, so these err on the strict side.
            // IDs past the last known icon can only be newer still.
            >= BuffIcon.PotionGloriousFortune        => ClientVersion.Version707312,
            >= BuffIcon.FeintDebuff                  => ClientVersion.Version70681,
            BuffIcon.UnknownStar                     => ClientVersion.Version70641,
            >= BuffIcon.UnknownGoblin                => ClientVersion.Version70611,
            BuffIcon.BoneBreakerImmune               => ClientVersion.Version706047,
            >= BuffIcon.Sparks                       => ClientVersion.Version705527,
            >= BuffIcon.BarrabHemolymphConcentrate   => ClientVersion.Version704962,
            >= BuffIcon.HumilityDebuff               => ClientVersion.Version704582,
            >= BuffIcon.GrapesOfWrath                => ClientVersion.Version702997, // Publish 80
            BuffIcon.TalonStrike or BuffIcon.FishPie => ClientVersion.Version70103,
            >= BuffIcon.HitLowerAttack               => ClientVersion.Version70180,
            >= BuffIcon.Inspire                      => ClientVersion.Version7082,
            >= BuffIcon.Sleep                        => ClientVersion.Version7011,
            _                                        => null
        };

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
