namespace Server.Mobiles;

public class ReflectPhysicalDamage : MonsterAbility
{
    // Rolled by AOS.Damage when the creature owning this ability takes physical damage.
    public override MonsterAbilityType AbilityType => MonsterAbilityType.ReflectPhysicalDamage;

    public override double ChanceToTrigger => 0.1;

    public virtual int PercentReflected => 10;
}
