using System;

namespace Server.Mobiles;

public class PoisonGasAreaAttack : AreaEffectMonsterAbility
{
    public override MonsterAbilityTrigger AbilityTrigger => MonsterAbilityTrigger.CombatAction;
    public override MonsterAbilityType AbilityType => MonsterAbilityType.MassPoison;

    public override double ChanceToTrigger => 0.5;
    public override TimeSpan MinTriggerCooldown => TimeSpan.FromSeconds(5.0);
    public override TimeSpan MaxTriggerCooldown => TimeSpan.FromSeconds(30.0);

    public virtual int CombatantRange => 3;

    // Only released while fighting a specific target that is close by
    public override bool CanUseActionOn(BaseCreature source, Mobile target) =>
        !target.Deleted && target.Map == source.Map && source.InRange(target.Location, CombatantRange) &&
        source.CanBeHarmful(target) && source.InLOS(target);

    public override void Trigger(MonsterAbilityTrigger trigger, BaseCreature source, Mobile target)
    {
        source.FixedParticles(0x376A, 9, 32, 0x2539, EffectLayer.LeftHand);
        source.PlaySound(0x1DE);

        base.Trigger(trigger, source, target);
    }

    protected override void DoEffectTarget(BaseCreature source, Mobile defender)
    {
        defender.ApplyPoison(source, Poison.Deadly);
    }
}
