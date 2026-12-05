using Server.Network;

namespace Server.Engines.BuffIcons;

/// <summary>
/// The oldest client that can draw each buff icon. The buff bar arrived in 5.0.2b, but most icon IDs
/// shipped in later clients, which only know the IDs that existed when they were built.
/// </summary>
public static class BuffIconClientVersions
{
    // Publish 80 (December 2012) added GrapesOfWrath through WraithForm; 7.0.28.0 (November 2012) is the last build before it.
    public static readonly ClientVersion Publish80 = new(7, 0, 29, 0);

    /// <summary>
    /// Returns the oldest client that knows <paramref name="icon"/>, or null when the buff bar alone is enough.
    /// </summary>
    public static ClientVersion GetMinimumVersion(BuffIcon icon) =>
        icon switch
        {
            // Icon IDs are allocated in release order, so a batch's version is also the floor for every later ID.
            // Add newer batches above older ones.
            >= BuffIcon.GrapesOfWrath => Publish80,
            _                         => null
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
