using ModernUO.Serialization;
using Server.Factions;

namespace Server.Ethics.Hero;

[SerializationGenerator(0, false)]
public sealed partial class HeroEthic : Ethic
{
    public override EthicDefinition Definition { get; } = new(
        0x482,
        "Hero",
        "(Hero)",
        "I will defend the virtues",
        [
            new HolySense(),
            new HolyItem(),
            new SummonFamiliar(),
            new HolyBlade(),
            new Bless(),
            new HolyShield(),
            new HolySteed(),
            new HolyWord()
        ]
    );

    public HeroEthic()
    {
        if (!RegisterEthic(this))
        {
            Delete();
        }
    }

    // Static so callers can sort by allegiance without the ethic existing (ethics disabled).
    public static bool CheckEligibility(Mobile mob) => !mob.Murderer && Faction.Find(mob) is TrueBritannians or CouncilOfMages;

    public override bool IsEligible(Mobile mob) => CheckEligibility(mob);

    [AfterDeserialization]
    private void AfterDeserialization()
    {
        if (!RegisterEthic(this))
        {
            Delete();
        }
    }
}
