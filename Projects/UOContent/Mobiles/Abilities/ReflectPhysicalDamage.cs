namespace Server.Mobiles;

public class ReflectPhysicalDamage : MonsterAbility
{
    // Passive: AOS.Damage adds PercentReflected when the creature owning this ability takes physical damage.
    public override MonsterAbilityType AbilityType => MonsterAbilityType.ReflectPhysicalDamage;

    public virtual int PercentReflected => 10;
}
