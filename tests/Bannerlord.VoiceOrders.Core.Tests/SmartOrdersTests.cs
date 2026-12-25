using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class SmartOrdersTests
{
    private readonly FakeBattlefield _field = new();
    private readonly List<string> _messages = new();
    private readonly PlanExecutor _executor;
    private readonly FakeTroop _infantry = new(FormationKind.Infantry, 0, 0);
    private readonly FakeTroop _archers = new(FormationKind.Ranged, 0, -20) { MissileRange = 100 };
    private readonly FakeTroop _cavalry = new(FormationKind.Cavalry, -60, 0);
    private readonly FakeTroop _horseArchers = new(FormationKind.HorseArcher, 60, 0) { MissileRange = 80 };
    private readonly FakeTroop _enemyInfantry = new(FormationKind.Infantry, 0, 300) { Facing = FakeTroop.South, Width = 60 };
    private readonly FakeTroop _enemyCavalry = new(FormationKind.Cavalry, 150, 300) { Facing = FakeTroop.South };
    private float _now = 100;

    public SmartOrdersTests()
    {
        _field.Own.AddRange([_infantry, _archers, _cavalry, _horseArchers]);
        _field.Enemies.AddRange([_enemyInfantry, _enemyCavalry]);
        _executor = new PlanExecutor(_field, _messages.Add);
    }

    [Theory]
    [InlineData("""{"order":"FallBack"}""", -40)]
    [InlineData("""{"order":"FallBack","distance":25}""", -25)]
    public void Troop_strikes_before_it_falls_back(string retreat, float shift)
    {
        Start("Cavalry", """{"order":"Charge"}""", retreat, """{"order":"StandYourGround"}""");
        Wait(20);
        Issued().Should().Equal([OrderKind.Charge], "nobody has been struck yet");

        _cavalry.IsInMelee = true;
        Wait(4);
        Issued().Should().Equal([OrderKind.Charge], "the strike has only begun");

        var here = _cavalry.Position;
        Wait(3);
        Issued().Should().Equal(OrderKind.Charge, OrderKind.MoveTo);
        _field.Orders.Last().Point.DistanceTo(here).Should().BeApproximately(Math.Abs(shift), 0.1f);
        _field.Orders.Last().Point.Y.Should().BeLessThan(here.Y);
        _cavalry.Goal.Should().NotBeNull("it is still on its way back");
    }

    [Fact]
    public void Second_enemy_is_attacked_after_the_first_one_is_gone()
    {
        Start("Cavalry", """{"order":"Charge","target":{"side":"Enemy","formation":"Cavalry"}}""", """{"order":"Charge","target":{"side":"Enemy","formation":"Infantry"}}""");
        _cavalry.IsInMelee = true;
        Wait(30);
        _field.Orders.Select(order => order.Target).Should().Equal(_enemyCavalry);

        _enemyCavalry.UnitCount = 0;
        Wait(1);
        _field.Orders.Select(order => order.Target).Should().Equal(_enemyCavalry, _enemyInfantry);
    }

    [Fact]
    public void Horse_archers_know_themselves_how_to_ride_around_the_enemy_and_shoot()
    {
        Start("HorseArcher", """{"order":"Circle","target":{"side":"Enemy","formation":"Infantry"}}""");
        Wait(60);

        Issued().Should().Equal(OrderKind.FireAtWill, OrderKind.Charge);
        _field.Orders[1].Target.Should().Be(_enemyInfantry);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Horse_archers_ride_around_at_the_ordered_distance()
    {
        Start("HorseArcher", """{"order":"Circle","target":{"side":"Enemy","formation":"Infantry"},"distance":40}""");

        var places = new List<FieldVector>();
        for (var second = 0; second < 240; second++)
        {
            Wait(1);
            _horseArchers.Walk(10);
            places.Add(_horseArchers.Position - _enemyInfantry.Position);
        }

        _field.Orders[0].Order.Should().Be(OrderKind.FireAtWill);
        _field.Orders.Skip(1).Should().OnlyContain(order => order.Troops.Single() == _horseArchers);
        var circle = places.Skip(60).ToList();
        circle.Should().Contain(place => place.X > 50).And.Contain(place => place.X < -50).And.Contain(place => place.Y > 20).And.Contain(place => place.Y < -20);
        circle.Should().OnlyContain(place => GapTo(_enemyInfantry, place) > 15, "a circle is not an attack");
        circle.Should().OnlyContain(place => GapTo(_enemyInfantry, place) < _horseArchers.MissileRange);
        _messages.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Left", -1, 0)]
    [InlineData("Right", 1, 0)]
    [InlineData("Front", 0, 1)]
    [InlineData("Rear", 0, -1)]
    public void Troop_stands_beside_the_player_and_not_beside_the_army(string side, int toTheRight, int ahead)
    {
        _field.PlayerPosition = new FieldVector(300, -200);
        _field.PlayerLooks = new FieldVector(1, 0);

        Start("Cavalry", $$"""{"order":"MoveTo","target":{"side":"Player","formation":"All"},"approach":"{{side}}"}""");

        var order = _field.Orders.Should().ContainSingle().Subject;
        var offset = order.Point - _field.PlayerPosition.Value;
        Math.Sign(Math.Round(offset.Dot(_field.PlayerLooks.Right))).Should().Be(toTheRight);
        Math.Sign(Math.Round(offset.Dot(_field.PlayerLooks))).Should().Be(ahead);
        order.Facing.Should().Be(_field.PlayerLooks);
    }

    [Fact]
    public void Circle_ends_with_the_next_order()
    {
        Start("HorseArcher", """{"order":"Circle","target":{"side":"Enemy","formation":"All"},"distance":40}""");
        Start("HorseArcher", """{"order":"StandYourGround"}""");
        var given = _field.Orders.Count;

        Wait(10);

        _field.Orders.Should().HaveCount(given);
    }

    [Fact]
    public void Protectors_meet_the_attacker_and_come_back()
    {
        Start("Cavalry", """{"order":"Protect","target":{"side":"Own","formation":"Ranged"}}""");
        Issued().Should().Equal(OrderKind.MoveTo);
        Settle(_cavalry);
        Wait(5);
        Issued().Should().Equal([OrderKind.MoveTo], "nobody threatens the archers");

        _enemyCavalry.Position = new FieldVector(0, 45);
        _enemyCavalry.IsMoving = true;
        Wait(2);
        _field.Orders.Last().Order.Should().Be(OrderKind.Charge);
        _field.Orders.Last().Target.Should().Be(_enemyCavalry);
        _field.Orders.Last().Troops.Should().Equal(_cavalry);

        Wait(5);
        Issued().Should().Equal([OrderKind.MoveTo, OrderKind.Charge], "the order is not repeated");

        _enemyCavalry.UnitCount = 0;
        Wait(2);
        Issued().Should().Equal(OrderKind.MoveTo, OrderKind.Charge, OrderKind.MoveTo);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Protectors_ignore_whom_they_were_not_told_about()
    {
        Start("Infantry", """{"order":"Protect","against":"Cavalry","target":{"side":"Own","formation":"Ranged"}}""");
        Settle(_infantry);

        _enemyInfantry.Position = new FieldVector(0, 15);
        _enemyInfantry.IsMoving = true;
        Wait(3);

        Issued().Should().NotContain(OrderKind.Charge);
    }

    [Fact]
    public void Everyone_told_to_protect_the_archers_leaves_the_archers_in_place()
    {
        Start("All", """{"order":"Protect","target":{"side":"Own","formation":"Ranged"}}""");

        _field.Orders.SelectMany(order => order.Troops).Should().BeEquivalentTo([_infantry, _cavalry, _horseArchers]);
    }

    [Fact]
    public void Square_is_formed_only_when_the_cavalry_attacks_the_archers()
    {
        Start("Infantry", """{"order":"ArrangementSchiltron","waitFor":{"event":"Attacked","formation":"Ranged","by":"Cavalry"}}""");
        _enemyInfantry.Position = new FieldVector(0, 50);
        _enemyInfantry.IsMoving = true;
        _enemyCavalry.Position = new FieldVector(0, 60);
        Wait(3);
        Issued().Should().BeEmpty("the cavalry stands and the infantry was not named");

        _enemyCavalry.IsMoving = true;
        Wait(1);
        Issued().Should().Equal(OrderKind.ArrangementSchiltron);
    }

    [Fact]
    public void Archers_attack_when_the_arrows_are_gone()
    {
        Start("Ranged", """{"order":"Charge","waitFor":{"event":"NoArrows","formation":"Ranged"}}""");
        Wait(3);
        Issued().Should().BeEmpty();

        _archers.HasMissiles = false;
        Wait(1);
        Issued().Should().Equal(OrderKind.Charge);
    }

    [Fact]
    public void Line_is_formed_where_the_player_stops()
    {
        _field.PlayerPosition = new FieldVector(0, 0);
        Start("Infantry", """{"order":"FollowMe"}""", """{"order":"ArrangementLine","waitFor":{"event":"PlayerStopped"}}""");
        Wait(5);
        Issued().Should().Equal([OrderKind.FollowMe], "the player has not set out yet");

        for (var step = 1; step <= 10; step++)
        {
            _field.PlayerPosition = new FieldVector(0, step * 3);
            Wait(1);
        }

        Issued().Should().Equal(OrderKind.FollowMe);
        Wait(3);
        Issued().Should().Equal(OrderKind.FollowMe, OrderKind.ArrangementLine);
    }

    [Fact]
    public void Enemy_is_surrounded_from_all_sides()
    {
        _field.Enemies.Remove(_enemyCavalry);

        Start("All", """{"order":"Surround","target":{"side":"Enemy","formation":"All"}}""");
        for (var second = 0; second < 120; second++)
        {
            Wait(1);
            _field.Own.ForEach(troop => troop.Walk(10));
        }

        _infantry.Position.Y.Should().BeLessThan(280);
        _cavalry.Position.Y.Should().BeGreaterThan(320);
        _horseArchers.Position.X.Should().BeLessThan(-30);
        _archers.Position.X.Should().BeGreaterThan(30);
    }

    [Fact]
    public void Troops_fall_back_by_turns()
    {
        _executor.Start(VoicePlan.Parse("""{"groups":[{"formations":["Ranged"],"steps":[{"order":"FallBack"}]},{"formations":["Infantry"],"steps":[{"order":"StandYourGround"},{"order":"FallBack","waitFor":{"event":"Arrived","formation":"Ranged"}}]}]}"""), null, _now);
        Wait(5);
        _field.Orders.Where(order => order.Troops.Contains(_infantry)).Select(order => order.Order).Should().Equal([OrderKind.StandYourGround], "the archers are still on their way");

        Settle(_archers);
        Wait(2);
        _field.Orders.Last().Troops.Should().Equal(_infantry);
        _field.Orders.Last().Order.Should().Be(OrderKind.FallBack);
    }

    [Fact]
    public void Steps_forward_are_counted_from_the_place_of_the_troop()
    {
        _field.Enemies.Remove(_enemyCavalry);

        Start("Infantry", """{"order":"Advance","distance":100}""", """{"order":"StandYourGround"}""");
        Issued().Should().Equal([OrderKind.MoveTo], "it has to get there first");
        _field.Orders.Single().Point.DistanceTo(new FieldVector(0, 100)).Should().BeLessThan(0.1f);

        Settle(_infantry);
        Wait(2);
        Issued().Should().Equal(OrderKind.MoveTo, OrderKind.StandYourGround);
    }

    [Fact]
    public void Archers_shoot_at_the_named_enemy()
    {
        Start("Ranged", """{"order":"FireAtWill","target":{"side":"Enemy","formation":"Cavalry"}}""");

        _field.Orders.Single().Order.Should().Be(OrderKind.FireAtWill);
        _field.Orders.Single().Target.Should().Be(_enemyCavalry);
    }

    [Fact]
    public void Archers_change_the_target_after_the_first_one_is_gone()
    {
        Start("Ranged", """{"order":"FireAtWill","target":{"side":"Enemy","formation":"Cavalry"}}""", """{"order":"FireAtWill","target":{"side":"Enemy","formation":"Infantry"}}""");
        Wait(20);
        _field.Orders.Select(order => order.Target).Should().Equal(_enemyCavalry);

        _enemyCavalry.UnitCount = 0;
        Wait(1);
        _field.Orders.Select(order => order.Target).Should().Equal(_enemyCavalry, _enemyInfantry);
    }

    [Theory]
    [InlineData("""{"wait":null,"do":"Charge","at":"Enemy Cavalry"}""", "MoveTo (Enemy Cavalry, Right) > Charge (Enemy Cavalry)")]
    [InlineData("""{"wait":null,"do":"Charge"}""", "MoveTo (Enemy All, Right) > Charge")]
    [InlineData("""{"wait":null,"do":"StandYourGround"}""", "MoveTo (Own All, Right) > StandYourGround")]
    [InlineData("""{"wait":{"Elapsed":20},"do":"Charge"}""", "MoveTo (Own All, Right) > Charge (after 20 s)")]
    public async Task Attack_from_the_flank_goes_around_the_enemy_and_not_to_our_line(string next, string plan)
    {
        var models = new FakeModels { QwenAnswer = $$"""[{"to":"кавалерия","who":["Cavalry"],"do":[{"wait":null,"do":"MoveTo","at":"Own All","side":"Right"},{{next}}]}]""" };

        var order = await models.Interpreter.InterpretOrderAsync("", "Кавалерия, на правый фланг и дальше как сказано, через двадцать секунд.", null, CancellationToken.None);

        order.Meaning!.Describe().Should().Be($"Cavalry: {plan}");
    }

    [Theory]
    [InlineData("Конница и конные лучники, возьмите их в клещи.", """[{"to":"","who":["Cavalry","HorseArcher"],"do":[{"wait":null,"do":"Surround","at":"Enemy Infantry"}]}]""", "Cavalry: MoveTo (Enemy Infantry, Left) > Charge (Enemy Infantry); HorseArcher: MoveTo (Enemy Infantry, Right) > Charge (Enemy Infantry)")]
    [InlineData("Конница справа, пехота слева, ударьте с двух сторон.", """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"Charge"}]},{"to":"","who":["Infantry"],"do":[{"wait":null,"do":"Charge"}]}]""", "Cavalry: MoveTo (Enemy All, Right) > Charge; Infantry: MoveTo (Enemy All, Left) > Charge")]
    [InlineData("Пехота, в атаку, а конница и конные лучники с двух сторон.", """[{"to":"","who":["Infantry"],"do":[{"wait":null,"do":"Charge"}]},{"to":"","who":["Cavalry","HorseArcher"],"do":[{"wait":null,"do":"MoveTo","at":"Enemy All","side":"Left"},{"wait":null,"do":"MoveTo","at":"Enemy All","side":"Right"}]}]""", "Infantry: Charge; Cavalry: MoveTo (Enemy All, Left) > Charge; HorseArcher: MoveTo (Enemy All, Right) > Charge")]
    [InlineData("Все за мной, а как дойдём, в атаку.", """[{"to":"","who":["All"],"do":[{"wait":null,"do":"FollowMe"},{"wait":{"Arrived":"All"},"do":"Charge"}]}]""", "All: FollowMe > Charge (when the player stops)")]
    [InlineData("Лучники, отойдите за пехоту, как только враг подойдёт на сорок метров.", """[{"to":"","who":["Ranged"],"do":[{"wait":null,"do":"MoveTo","at":"Own Infantry","side":"Rear"},{"wait":{"EnemyWithin":40},"do":"FallBack"}]}]""", "Ranged: MoveTo (Own Infantry, Rear, when All enemy is within 40 m)")]
    [InlineData("Лучники, встаньте за пехоту, отойдите, когда враг подойдёт на сорок метров.", """[{"to":"","who":["Ranged"],"do":[{"wait":null,"do":"MoveTo","at":"Own Infantry","side":"Rear"},{"wait":{"EnemyWithin":40},"do":"FallBack"}]}]""", "Ranged: MoveTo (Own Infantry, Rear) > FallBack (when All enemy is within 40 m)")]
    [InlineData("Если на лучников нападут, конница, помогите им.", """[{"to":"","who":["Cavalry"],"do":[{"wait":{"Attacked":"Ranged"},"do":"Charge","at":"Enemy Ranged"}]}]""", "Cavalry: Charge (when Ranged is attacked)")]
    [InlineData("Прикройте лучников.", """[{"to":"","who":["Ranged"],"do":[{"wait":null,"do":"Protect","at":"Own Ranged"}]}]""", "All: Protect (Own Ranged)")]
    [InlineData("Пехота, стена счетов!", "[]", "Infantry: ArrangementCloseOrder")]
    [InlineData("Лучники, зелься.", "[]", "Ranged: TakeAim")]
    [InlineData("Копейщики, ощетиница.", "[]", "Infantry: ArrangementSchiltron")]
    [InlineData("Лучники, залп по моей команде.", """[{"to":"","who":["Ranged"],"do":[{"wait":null,"do":"HoldFire"},{"wait":null,"do":"FireAtWill"}]}]""", "Ranged: TakeAim")]
    [InlineData("Лучники, приготовьтесь дать залп по коннице.", """[{"to":"","who":["Ranged"],"do":[{"wait":null,"do":"TakeAim"},{"wait":null,"do":"Volley","at":"Enemy Cavalry"}]}]""", "Ranged: TakeAim (Enemy Cavalry)")]
    [InlineData("Лучники, натянуть луки, пли по моей команде.", """[{"to":"","who":["Ranged"],"do":[{"wait":null,"do":"TakeAim"},{"wait":null,"do":"Volley"}]}]""", "Ranged: TakeAim")]
    [InlineData("Лучники, дайте залп по моей команде, пехота, в атаку.", """[{"to":"","who":["Ranged"],"do":[{"wait":null,"do":"HoldFire"},{"wait":null,"do":"Volley"}]},{"to":"","who":["Infantry"],"do":[{"wait":null,"do":"Charge"}]}]""", "Ranged: TakeAim; Infantry: Charge")]
    [InlineData("Лучники, отходите, пехота, держите врага, потом отходите за ними.", """[{"to":"","who":["Ranged"],"do":[{"wait":null,"do":"FallBack"}]},{"to":"","who":["Infantry"],"do":[{"wait":null,"do":"StandYourGround"},{"wait":null,"do":"FallBack"}]}]""", "Ranged: FallBack; Infantry: StandYourGround > FallBack (when Ranged arrives)")]
    [InlineData("Конница, в клещи.", """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"Surround","at":"Enemy All"}]}]""", "Left half of Cavalry: MoveTo (Enemy All, Left) > Charge; Right half of Cavalry: MoveTo (Enemy All, Right) > Charge")]
    [InlineData("Конница, поделитесь поровну и возьмите врага в клешни.", """[{"to":"конница","who":["Cavalry"],"do":[{"wait":null,"do":"Split"}]},{"to":"одни","who":["Cavalry"],"do":[{"wait":null,"do":"MoveTo","at":"Enemy All","side":"Left"},{"wait":null,"do":"Charge"}]},{"to":"другие","who":["Cavalry"],"do":[{"wait":null,"do":"MoveTo","at":"Enemy All","side":"Right"},{"wait":null,"do":"Charge"}]}]""", "Left half of Cavalry: MoveTo (Enemy All, Left) > Charge; Right half of Cavalry: MoveTo (Enemy All, Right) > Charge")]
    [InlineData("Пехота, половина стоит на месте, половина обходит слева.", """[{"to":"пехота, половина","who":["Infantry"],"do":[{"wait":null,"do":"StandYourGround"}]},{"to":"половина","who":["Infantry"],"do":[{"wait":null,"do":"MoveTo","at":"Enemy All","side":"Left"}]}]""", "Right half of Infantry: StandYourGround; Left half of Infantry: MoveTo (Enemy All, Left)")]
    [InlineData("Конница, зайдите в тыл их лучникам и атакуйте.", """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"MoveTo","at":"Enemy Ranged","side":"Rear"},{"wait":null,"do":"Charge"}]}]""", "Cavalry: MoveTo (Enemy Ranged, Rear) > Charge (Enemy Ranged)")]
    [InlineData("В прошлый раз лучники стреляли, пока стрелы не кончились.", """[{"to":"","who":["Ranged"],"do":[{"wait":null,"do":"FireAtWill"}]}]""", "")]
    [InlineData("Лучники, залп, когда враг подойдёт на пятьдесят метров.", """[{"to":"","who":["Ranged"],"do":[{"wait":null,"do":"FireAtWill"},{"wait":{"EnemyWithin":50},"do":"FireAtWill"}]}]""", "Ranged: HoldFire > Volley (when All enemy is within 50 m)")]
    [InlineData("Лучники, стреляйте залпами по коннице.", """[{"to":"","who":["Ranged"],"do":[{"wait":null,"do":"Volley","at":"Enemy Cavalry"}]}]""", "Ranged: FireInVolleys (Enemy Cavalry)")]
    [InlineData("Лучники, залп, как враг подойдёт на пятьдесят метров.", """[{"to":"","who":["Ranged"],"do":[{"wait":null,"do":"FireAtWill"},{"wait":{"EnemyWithin":50},"do":"Volley"}]}]""", "Ranged: HoldFire > Volley (when All enemy is within 50 m)")]
    [InlineData("Лучники, ждать команды, залп по моей команде.", """[{"to":"","who":["Ranged"],"do":[{"wait":null,"do":"HoldFire"},{"wait":null,"do":"FireInVolleys"}]}]""", "Ranged: TakeAim")]
    [InlineData("Лучники, отходите, пехота, прикройте всех, потом отходите за ними.", """[{"to":"","who":["Ranged"],"do":[{"wait":null,"do":"FallBack"}]},{"to":"","who":["Infantry"],"do":[{"wait":null,"do":"Protect","at":"Own All"},{"wait":null,"do":"FallBack"}]}]""", "Ranged: FallBack; Infantry: StandYourGround > FallBack (when Ranged arrives)")]
    [InlineData("Конница, пробейте их насквозь и возвращайтесь ко мне.", """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"MoveTo","at":"Enemy All","side":"Through"},{"wait":null,"do":"MoveTo","at":"Own All","side":"Rear"}]}]""", "Cavalry: MoveTo (Enemy All, Through) > FollowMe")]
    [InlineData("Конница, вернитесь ко мне.", "[]", "Cavalry: FollowMe")]
    [InlineData("Конница, ко мне, пехота, в резерв.", """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"FollowMe"}]},{"to":"","who":["Infantry"],"do":[{"wait":null,"do":"MoveTo","at":"Own All","side":"Rear"}]}]""", "Cavalry: FollowMe; Infantry: MoveTo (Own All, Rear)")]
    [InlineData("Правая половина лучников, назад.", """[{"to":"правая половина лучников","who":["Ranged"],"do":[{"wait":null,"do":"FallBack"}]}]""", "Right half of Ranged: FallBack")]
    [InlineData("Конница, в атаку, а потом конница назад.", """[{"to":"конница","who":["Cavalry"],"do":[{"wait":null,"do":"Charge"}]},{"to":"конница","who":["Cavalry"],"do":[{"wait":null,"do":"FallBack"}]}]""", "Cavalry: Charge; Cavalry: FallBack")]
    [InlineData("Конница, пробейте строй и скачите дальше, не останавливаясь.", """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"MoveTo","at":"Enemy Infantry","side":"Through"},{"wait":null,"do":"Charge"}]}]""", "Cavalry: MoveTo (Enemy Infantry, Through)")]
    [InlineData("Конница, прорвитесь насквозь и в атаку.", """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"MoveTo","at":"Enemy Infantry","side":"Through"},{"wait":null,"do":"Charge"}]}]""", "Cavalry: MoveTo (Enemy Infantry, Through) > Charge")]
    [InlineData("Конница, прорвитесь к их лучникам и рубите.", """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"MoveTo","at":"Enemy Ranged","side":"Through"},{"wait":null,"do":"Charge","at":"Enemy Ranged"}]}]""", "Cavalry: Charge (Enemy Ranged)")]
    [InlineData("Конница, пройдите пехоту насквозь.", """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"MoveTo","at":"Enemy Infantry","side":"Through"},{"wait":null,"do":"Charge","at":"Enemy Infantry"}]}]""", "Cavalry: MoveTo (Enemy Infantry, Through)")]
    [InlineData("Конница, насквозь через лучников, потом развернитесь и в атаку.", """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"MoveTo","at":"Enemy Ranged","side":"Through"},{"wait":null,"do":"LookAtDirection"}]}]""", "Cavalry: MoveTo (Enemy Ranged, Through) > Charge")]
    [InlineData("Конница, насквозь через пехоту и потом назад ко мне.", """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"MoveTo","at":"Enemy Infantry","side":"Through"},{"wait":null,"do":"MoveTo","at":"Player","side":"Rear"}]}]""", "Cavalry: MoveTo (Enemy Infantry, Through) > FollowMe")]
    [InlineData("Конница, пробейте их насквозь и назад тем же путём.", """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"MoveTo","at":"Enemy All","side":"Through"},{"wait":null,"do":"FallBack"}]}]""", "Cavalry: MoveTo (Enemy All, Through) > MoveTo (Enemy All, Through)")]
    public async Task Words_of_the_trade_are_read_by_rules(string phrase, string answer, string plan)
    {
        var models = new FakeModels { QwenAnswer = answer };

        var order = await models.Interpreter.InterpretOrderAsync("", phrase, null, CancellationToken.None);

        order.Meaning!.Describe().Should().Be(plan);
    }

    private void Start(string formation, params string[] steps) =>
        _executor.Start(VoicePlan.Parse($$"""{"groups":[{"formations":["{{formation}}"],"steps":[{{string.Join(",", steps)}}]}]}"""), null, _now);

    private static float GapTo(FakeTroop troop, FieldVector place) =>
        new FieldVector(Math.Max(0, Math.Abs(place.X) - troop.Width / 2), Math.Max(0, Math.Abs(place.Y) - troop.Depth / 2)).Length;

    private static void Settle(FakeTroop troop)
    {
        while (troop.Goal is not null)
        {
            troop.Walk(1000);
        }
    }

    private void Wait(float seconds)
    {
        const float tick = 0.25f;
        for (var end = _now + seconds; _now < end;)
        {
            _now += tick;
            _executor.Tick(_now);
        }
    }

    private IEnumerable<OrderKind> Issued() => _field.Orders.Select(order => order.Order);
}
