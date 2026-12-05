using System;
using Server.Engines.BuffIcons;
using Server.Items;
using Server.Mobiles;

namespace Server.Spells.Necromancy;

public class VampiricEmbraceSpell : TransformationSpell
{
    private static readonly SpellInfo _info = new(
        "Vampiric Embrace",
        "Rel Xen An Sanct",
        203,
        9031,
        Reagent.BatWing,
        Reagent.NoxCrystal,
        Reagent.PigIron
    );

    public VampiricEmbraceSpell(Mobile caster, Item scroll = null) : base(caster, scroll, _info)
    {
    }

    public override TimeSpan CastDelayBase => TimeSpan.FromSeconds(2.0);

    public override double RequiredSkill => 99.0;
    public override int RequiredMana => 23;

    public override int Body => Caster.Female ? 745 : 744;
    public override int Hue => 0x847E;

    public override int FireResistOffset => -25;

    public override void GetCastSkills(out double min, out double max)
    {
        if (Caster.Skills[CastSkill].Value >= RequiredSkill)
        {
            min = 80.0;
            max = 120.0;
        }
        else
        {
            base.GetCastSkills(out min, out max);
        }
    }

    public override void DoEffect(Mobile m)
    {
        Effects.SendLocationParticles(
            EffectItem.Create(m.Location, m.Map, EffectItem.DefaultDuration),
            0x373A,
            1,
            17,
            1108,
            7,
            9914,
            0
        );
        Effects.SendLocationParticles(
            EffectItem.Create(m.Location, m.Map, EffectItem.DefaultDuration),
            0x376A,
            1,
            22,
            67,
            7,
            9502,
            0
        );
        Effects.PlaySound(m.Location, m.Map, 0x4B1);

        // Publish 80 icon; the client gate is in BuffIconClientVersions.
        if (Core.HS)
        {
            // 20% life drain in SpellHelper, +15 SR and +3 MR in RegenRates
            (m as PlayerMobile)?.AddBuff(
                new BuffInfo(
                    BuffIcon.VampiricEmbrace,
                    1028812,
                    1153768,
                    args: $"{20}\t{15}\t{3}\t{-FireResistOffset}"
                )
            );
        }
    }

    public override void RemoveEffect(Mobile m)
    {
        (m as PlayerMobile)?.RemoveBuff(BuffIcon.VampiricEmbrace);
    }
}
