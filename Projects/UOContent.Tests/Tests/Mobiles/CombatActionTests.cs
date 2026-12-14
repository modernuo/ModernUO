using System;
using System.Collections.Generic;
using Server;
using Server.Items;
using Server.Mobiles;
using Xunit;

namespace UOContent.Tests.Mobiles;

[Collection("Sequential UOContent Tests")]
public class CombatActionTests : IDisposable
{
    private readonly List<Mobile> _created = [];

    // Fists.Initialize does not run under the test host; the swing clock needs a weapon.
    public CombatActionTests() => Mobile.DefaultWeapon ??= new Fists();

    private sealed class TestAction : MonsterAbility
    {
        private readonly TimeSpan _cooldown;

        public TestAction(TimeSpan cooldown) => _cooldown = cooldown;

        public bool Valid { get; set; } = true;
        public int Uses { get; private set; }

        public override MonsterAbilityTrigger AbilityTrigger => MonsterAbilityTrigger.CombatAction;
        public override TimeSpan MinTriggerCooldown => _cooldown;
        public override TimeSpan MaxTriggerCooldown => _cooldown;

        public override bool CanUseActionOn(BaseCreature source, Mobile target) => Valid;

        public override void Trigger(MonsterAbilityTrigger trigger, BaseCreature source, Mobile target)
        {
            Uses++;
            base.Trigger(trigger, source, target);
        }
    }

    private sealed class AlwaysReflect : ReflectPhysicalDamage
    {
        public override double ChanceToTrigger => 1.0;
    }

    private sealed class Actor : BaseCreature
    {
        private readonly MonsterAbility[] _abilities;

        public Actor(AIType ai, params MonsterAbility[] abilities) : base(ai)
        {
            Body = 0xC8;
            _abilities = abilities;
        }

        public override MonsterAbility[] GetMonsterAbilities() => _abilities;
    }

    private T Place<T>(T m, int x) where T : Mobile
    {
        m.MoveToWorld(new Point3D(x, 1600, Map.Felucca.GetAverageZ(x, 1600)), Map.Felucca);
        (m as BaseCreature)?.AIObject?.AITimer.Stop();
        _created.Add(m);
        return m;
    }

    private (Actor actor, Mobile target) Spawn(AIType ai, int distance, params MonsterAbility[] abilities)
    {
        var actor = Place(new Actor(ai, abilities), 1500);
        var target = Place(new Actor(AIType.AI_Melee), 1500 + distance);
        actor.NextCombatTime = Core.TickCount - 1;
        return (actor, target);
    }

    [Fact]
    public void PicksOnlyAValidActionAndStartsItsCooldown()
    {
        var valid = new TestAction(TimeSpan.FromSeconds(10));
        var invalid = new TestAction(TimeSpan.FromSeconds(10)) { Valid = false };
        var (actor, target) = Spawn(AIType.AI_Melee, 1, invalid, valid);

        Assert.True(actor.TryUseCombatAction(target));
        Assert.Equal(1, valid.Uses);
        Assert.Equal(0, invalid.Uses);

        Assert.False(actor.TryUseCombatAction(target));
        Assert.Equal(1, valid.Uses);
    }

    [Fact]
    public void OutOfReachRollsAtMostOncePerSwingDelay()
    {
        var action = new TestAction(TimeSpan.Zero) { Valid = false };
        var (actor, target) = Spawn(AIType.AI_Melee, 5, action);

        Assert.False(actor.TryUseCombatActionOutOfReach(target));

        // The failed opportunity is spent; a valid action must wait for the next one
        action.Valid = true;
        Assert.False(actor.TryUseCombatActionOutOfReach(target));
        Assert.Equal(0, action.Uses);
    }

    [Fact]
    public void OutOfReachActionSpendsTheSwing()
    {
        var action = new TestAction(TimeSpan.Zero);
        var (actor, target) = Spawn(AIType.AI_Melee, 5, action);

        Assert.True(actor.TryUseCombatActionOutOfReach(target));
        Assert.Equal(1, action.Uses);
        Assert.True(actor.NextCombatTime - Core.TickCount > 0);
    }

    [Fact]
    public void InReachLeavesTheChoiceToTheSwing()
    {
        var action = new TestAction(TimeSpan.Zero);
        var (actor, target) = Spawn(AIType.AI_Melee, 1, action);

        Assert.False(actor.TryUseCombatActionOutOfReach(target));
        Assert.Equal(0, action.Uses);
    }

    [Fact]
    public void CastersDoNotUseTheSwingClock()
    {
        var action = new TestAction(TimeSpan.Zero);
        var (actor, target) = Spawn(AIType.AI_Mage, 5, action);

        Assert.True(actor.CombatActionsUseCastClock);
        Assert.False(actor.TryUseCombatActionOutOfReach(target));
        Assert.Equal(0, action.Uses);
    }

    [Fact]
    public void ReflectPhysicalDamageReflectsOntoTheAttacker()
    {
        var reflector = Place(new Actor(AIType.AI_Melee, new AlwaysReflect()), 1500);
        var other = Place(new Actor(AIType.AI_Melee), 1501);
        reflector.SetHits(1000);
        other.SetHits(1000);

        AOS.Damage(reflector, other, 100, 100, 0, 0, 0, 0);
        Assert.True(other.Hits < other.HitsMax);

        var reflectorHits = reflector.Hits;
        other.Hits = other.HitsMax;
        AOS.Damage(other, reflector, 100, 100, 0, 0, 0, 0);
        Assert.Equal(reflectorHits, reflector.Hits);
    }

    public void Dispose()
    {
        foreach (var m in _created)
        {
            m.Delete();
        }
    }
}
