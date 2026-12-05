using System;
using System.Collections.Generic;
using Server;
using Server.Mobiles;
using Server.Targeting;
using Server.Targets;
using Xunit;

namespace UOContent.Tests.Mobiles.AI;

[Collection("Sequential UOContent Tests")]
public class ControlTargetPolicyTests : IDisposable
{
    private readonly List<Mobile> _created = new();

    private (PlayerMobile master, PetTestStub pet, PetTestStub victim) SpawnAttack(Point3D victimLoc)
    {
        var (master, pet) = PetTestSetup.SpawnControlledPet(new Point3D(1000, 1000, 0), new Point3D(1001, 1000, 0));
        var victim = new PetTestStub();
        victim.MoveToWorld(victimLoc, pet.Map);

        _created.Add(master);
        _created.Add(pet);
        _created.Add(victim);

        pet.ControlOrder = OrderType.Follow; // standing order
        pet.IssueOrder(OrderType.Attack, master, victim);

        return (master, pet, victim);
    }

    public void Dispose()
    {
        foreach (var m in _created)
        {
            m?.Delete();
        }

        _created.Clear();
    }

    [Fact]
    public void Acquisition_OutOfRangeTarget_LeavesTheOrderToTheOrderLayer()
    {
        var (_, pet, victim) = SpawnAttack(new Point3D(1003, 1000, 0));
        victim.MoveToWorld(new Point3D(1001 + pet.RangePerception * 2 + 5, 1000, 0), pet.Map);

        Assert.False(pet.AIObject.AcquireFocusMob(pet.RangePerception, FightMode.Closest, false, false, true));

        Assert.Null(pet.FocusMob);
        Assert.Same(victim, pet.ControlTarget);
        Assert.Equal(OrderType.Attack, pet.ControlOrder);

        pet.AIObject.DoOrderAttack();

        Assert.Equal(OrderType.Follow, pet.ControlOrder);
    }

    [Fact]
    public void Acquisition_InRangeTarget_Focuses()
    {
        var (_, pet, victim) = SpawnAttack(new Point3D(1003, 1000, 0));

        Assert.True(pet.AIObject.AcquireFocusMob(pet.RangePerception, FightMode.Closest, false, false, true));

        Assert.Same(victim, pet.FocusMob);
    }

    [Fact]
    public void BeginPickTarget_WithAnotherCursorUp_ReplacesIt()
    {
        var (master, pet) = PetTestSetup.SpawnControlledPet(new Point3D(1000, 1000, 0), new Point3D(1001, 1000, 0));
        _created.Add(master);
        _created.Add(pet);

        var other = new OtherTarget();
        master.Target = other;

        pet.AIObject.BeginPickTarget(master, OrderType.Attack);

        Assert.True(other.Cancelled);
        var cursor = Assert.IsType<AIControlMobileTarget>(master.Target);
        Assert.Equal(OrderType.Attack, cursor.Order);
    }

    [Fact]
    public void BeginPickTarget_SameOrderCursorUp_JoinsIt()
    {
        var (master, pet) = PetTestSetup.SpawnControlledPet(new Point3D(1000, 1000, 0), new Point3D(1001, 1000, 0));
        _created.Add(master);
        _created.Add(pet);

        pet.AIObject.BeginPickTarget(master, OrderType.Attack);
        var first = master.Target;

        pet.AIObject.BeginPickTarget(master, OrderType.Attack);

        Assert.Same(first, master.Target);
    }

    private sealed class OtherTarget : Target
    {
        public bool Cancelled { get; private set; }

        public OtherTarget() : base(-1, false, TargetFlags.None)
        {
        }

        protected override void OnTargetCancel(Mobile from, TargetCancelType cancelType) => Cancelled = true;
    }
}
