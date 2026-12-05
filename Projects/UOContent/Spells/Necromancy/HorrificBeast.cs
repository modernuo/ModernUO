using System;
using Server.Engines.BuffIcons;
using Server.Mobiles;

namespace Server.Spells.Necromancy;

public class HorrificBeastSpell : TransformationSpell
{
    private static readonly SpellInfo _info = new(
        "Horrific Beast",
        "Rel Xen Vas Bal",
        203,
        9031,
        Reagent.BatWing,
        Reagent.DaemonBlood
    );

    public HorrificBeastSpell(Mobile caster, Item scroll = null) : base(caster, scroll, _info)
    {
    }

    public override TimeSpan CastDelayBase => TimeSpan.FromSeconds(2.0);

    public override double RequiredSkill => 40.0;
    public override int RequiredMana => 11;

    public override int Body => 746;

    public override void DoEffect(Mobile m)
    {
        m.PlaySound(0x165);
        m.FixedParticles(0x3728, 1, 13, 9918, 92, 3, EffectLayer.Head);

        m.Delta(MobileDelta.WeaponDamage);
        m.CheckStatTimers();

        // Publish 80 icon; the client gate is in BuffIconClientVersions.
        if (Core.HS)
        {
            // +20 HPR in RegenRates, +25% damage in BaseWeapon
            (m as PlayerMobile)?.AddBuff(new BuffInfo(BuffIcon.HorrificBeast, 1060514, 1153763, args: $"{20}\t{25}"));
        }
    }

    public override void RemoveEffect(Mobile m)
    {
        m.Delta(MobileDelta.WeaponDamage);
        (m as PlayerMobile)?.RemoveBuff(BuffIcon.HorrificBeast);
    }
}