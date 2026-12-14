using Server.Spells;

namespace Server.Items
{
    public class LightningArrow : WeaponAbility
    {
        public override int BaseMana => 20;

        public override void OnHit(Mobile attacker, Mobile defender, int damage, WorldLocation worldLocation)
        {
            if (!Validate(attacker))
            {
                return;
            }

            ClearCurrentAbility(attacker);

            var map = attacker.Map;

            if (map == null || attacker.Weapon is not BaseWeapon weapon || !CheckMana(attacker, true))
            {
                return;
            }

            // Reservoir sampling (Algorithm R) of up to two secondary targets
            Mobile first = null;
            Mobile second = null;
            var found = 0;

            foreach (var m in worldLocation.Map.GetMobilesInRange(worldLocation.Location, 5))
            {
                if (m != defender && m != attacker && SpellHelper.ValidIndirectTarget(attacker, m) &&
                    m is { Deleted: false, Alive: true } && attacker.CanSee(m) && attacker.CanBeHarmful(m) &&
                    attacker.InRange(m, weapon.MaxRange) && attacker.InLOS(m))
                {
                    var slot = found < 2 ? found : Utility.Random(found + 1);
                    found++;

                    if (slot == 0)
                    {
                        first = m;
                    }
                    else if (slot == 1)
                    {
                        second = m;
                    }
                }
            }

            // Defender might be already dead/internalized
            if (defender is { Deleted: false, Alive: true })
            {
                defender.BoltEffect(0);
                AOS.Damage(defender, attacker, Utility.RandomMinMax(29, 40), 0, 0, 0, 0, 100);
            }
            else
            {
                Effects.SendBoltEffect(new Entity(Serial.Zero, worldLocation.Location, worldLocation.Map));
            }

            Strike(attacker, first);
            Strike(attacker, second);
        }

        private static void Strike(Mobile attacker, Mobile target)
        {
            if (target == null)
            {
                return;
            }

            target.BoltEffect(0);
            AOS.Damage(target, attacker, Utility.RandomMinMax(29, 40), 0, 0, 0, 0, 100);
        }
    }
}
