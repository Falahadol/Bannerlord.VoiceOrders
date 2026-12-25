using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class BrokenOrderTests
{
    [Fact]
    public void Broken_order_of_one_troop_does_not_stop_the_others()
    {
        var field = new FakeBattlefield();
        var infantry = new FakeTroop(FormationKind.Infantry, 0, 0);
        var cavalry = new FakeTroop(FormationKind.Cavalry, 60, 0);
        field.Own.AddRange([infantry, cavalry]);
        field.Enemies.Add(new FakeTroop(FormationKind.Infantry, 0, 300));
        var broken = new BrokenField(field);
        var executor = new PlanExecutor(broken, _ => { });
        executor.Start(VoicePlan.Parse("""{"groups":[{"formations":["Infantry"],"steps":[{"order":"StandYourGround","waitFor":{"event":"Elapsed","seconds":1}}]},{"formations":["Cavalry"],"steps":[{"order":"Charge","waitFor":{"event":"Elapsed","seconds":1}}]}]}"""), null, 0);
        var failures = 0;
        for (var now = 0.5f; now < 5; now += 0.5f)
        {
            try
            {
                executor.Tick(now);
            }
            catch (InvalidOperationException)
            {
                failures++;
            }
        }

        failures.Should().Be(0);
        field.Orders.Select(order => order.Order).Should().Contain(OrderKind.Charge);
    }

    private sealed class BrokenField : IBattlefield
    {
        private readonly FakeBattlefield _field;

        public BrokenField(FakeBattlefield field) => _field = field;

        public IReadOnlyList<ITroop> CommandedTroops => _field.CommandedTroops;

        public IReadOnlyList<ITroop> FriendlyTroops => _field.FriendlyTroops;

        public IReadOnlyList<ITroop> EnemyTroops => _field.EnemyTroops;

        public ISiege? Siege => null;

        public FieldVector? PlayerPosition => null;

        public Viewpoint? PlayerViewpoint => null;

        public FieldVector KeepInside(FieldVector position) => position;

        public void Move(IReadOnlyList<ITroop> troops, GroundPoint destination) => _field.Move(troops, destination);

        public void FormUp(IReadOnlyList<ITroop> troops, FieldVector frontCenter, FieldVector facing, bool isCorrection) => _field.FormUp(troops, frontCenter, facing, isCorrection);

        public void RideThrough(IReadOnlyList<ITroop> troops, FieldVector frontCenter, FieldVector facing) => _field.RideThrough(troops, frontCenter, facing);

        public void LookAt(IReadOnlyList<ITroop> troops, GroundPoint point) => _field.LookAt(troops, point);

        public void Engage(IReadOnlyList<ITroop> troops, OrderKind order, ITroop target) => _field.Engage(troops, order, target);

        public void Issue(IReadOnlyList<ITroop> troops, OrderKind order)
        {
            if (order == OrderKind.StandYourGround)
            {
                throw new InvalidOperationException("the game refused");
            }

            _field.Issue(troops, order);
        }

        public ITroop? SeparateRightHalf(ITroop troop) => null;

        public void Unite(ITroop troop, IReadOnlyList<ITroop> others)
        {
        }
    }
}
