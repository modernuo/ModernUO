namespace Server.Regions;

/// <summary>
/// The guild a <see cref="GuildHallRegion"/> houses. Stored by name in region JSON, so members may be reordered.
/// </summary>
public enum GuildHallKind
{
    Unknown,
    Armaments,
    Bardic,
    Blacksmiths,
    Cavalry,
    Fishermen,
    Illusionists,
    Mages,
    Merchants,
    Miners,
    Rangers,
    Rogues,
    Sorcerers,
    Thieves,
    Tinkers,
    Warriors,
    Weapons
}
