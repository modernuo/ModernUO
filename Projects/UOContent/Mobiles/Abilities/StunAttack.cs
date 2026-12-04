using System;
using System.Collections.Generic;
using Server.Items;

namespace Server.Mobiles;

public abstract class StunAttack : MonsterAbility
{
    // Prevents infinite loop
    private static readonly HashSet<BaseCreature> _stunning = [];

    // One recovery per target, so an earlier stun cannot unfreeze a target that a later stun still holds.
    private static readonly Dictionary<Mobile, TimerExecutionToken> _recoveries = [];

    public override MonsterAbilityTrigger AbilityTrigger => MonsterAbilityTrigger.GiveMeleeDamage;
    public override MonsterAbilityType AbilityType => MonsterAbilityType.Stun;
    public override double ChanceToTrigger => 0.3;

    public virtual TimeSpan StunDuration => TimeSpan.FromSeconds(5.0);

    public override bool CanTrigger(BaseCreature source, MonsterAbilityTrigger trigger) => !_stunning.Contains(source) && base.CanTrigger(source, trigger);

    public override void Trigger(MonsterAbilityTrigger trigger, BaseCreature source, Mobile target)
    {
        if (source.Weapon is BaseWeapon weapon)
        {
            _stunning.Add(source);
            weapon.OnHit(source, target);
            _stunning.Remove(source);
        }

        if (target.Alive)
        {
            if (_recoveries.Remove(target, out var previous))
            {
                previous.Cancel();
            }

            target.Frozen = true;
            Timer.StartTimer(StunDuration, () => EndStun(target), out var token);
            _recoveries[target] = token;
        }

        base.Trigger(trigger, source, target);
    }

    private void EndStun(Mobile defender)
    {
        _recoveries.Remove(defender);
        Recover(defender);
    }

    protected virtual void Recover(Mobile defender)
    {
        defender.Frozen = false;
        defender.Combatant = null;
    }
}
