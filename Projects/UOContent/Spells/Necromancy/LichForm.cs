using System;
using Server.Engines.BuffIcons;
using Server.Mobiles;

namespace Server.Spells.Necromancy;

public class LichFormSpell : TransformationSpell
{
    private static readonly SpellInfo _info = new(
        "Lich Form",
        "Rel Xen Corp Ort",
        203,
        9031,
        Reagent.GraveDust,
        Reagent.DaemonBlood,
        Reagent.NoxCrystal
    );

    public LichFormSpell(Mobile caster, Item scroll = null) : base(caster, scroll, _info)
    {
    }

    public override TimeSpan CastDelayBase => TimeSpan.FromSeconds(2.0);

    public override double RequiredSkill => 70.0;
    public override int RequiredMana => 23;

    public override int Body => 749;

    public override int FireResistOffset => -10;
    public override int ColdResistOffset => +10;
    public override int PoisResistOffset => +10;

    // 1 HP every 2s is OSI's -5 HPR. It ticks apart from regen, so at 0 HP regen and drain trade 0/1 without killing.
    public override double TickRate => 2.0;

    public override void DoEffect(Mobile m)
    {
        m.PlaySound(0x19C);
        m.FixedParticles(0x3709, 1, 30, 9904, 1108, 6, EffectLayer.RightFoot);

        // Publish 80 icon; the client gate is in BuffIconClientVersions.
        if (Core.HS)
        {
            (m as PlayerMobile)?.AddBuff(
                new BuffInfo(
                    BuffIcon.LichForm,
                    1060515,
                    1153767,
                    args: $"{5}\t{13}\t{-FireResistOffset}\t{PoisResistOffset}\t{ColdResistOffset}"
                )
            );
        }
    }

    public override void RemoveEffect(Mobile m)
    {
        (m as PlayerMobile)?.RemoveBuff(BuffIcon.LichForm);
    }

    public override void OnTick(Mobile m)
    {
        --m.Hits;
    }
}