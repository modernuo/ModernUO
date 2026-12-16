namespace Server.Regions;

/// <summary>
/// What a <see cref="ShopRegion"/> sells or provides. Stored by name in region JSON, so members may be reordered.
/// </summary>
public enum ShopKind
{
    Unknown,
    Armorer,
    Baker,
    Bank,
    Bard,
    Blacksmith,
    Bowyer,
    Butcher,
    Carpenter,
    Cobbler,
    Healer,
    Inn,
    Jeweler,
    Library,
    Mage,
    Provisioner,
    Reagent,
    Scribe,
    Shipwright,
    Stable,
    Tailor,
    Tanner,
    Tavern,
    Tinker,
    Veterinarian,
    Weaponsmith
}
