using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class BattleReportTests
{
    private const string Order = "кто слева, ко мне, кто справа, в обход";

    private readonly FakeBattlefield _field = new();
    private FieldVector _look = FakeTroop.North;

    [Fact]
    public async Task Report_is_written_as_the_model_was_taught()
    {
        _field.Own.AddRange(new[]
        {
            new FakeTroop(FormationKind.Cavalry, 0, -61) { Number = 8, UnitCount = 55, IsMoving = true },
            new FakeTroop(FormationKind.Infantry, 34, 0) { Number = 3, UnitCount = 90 },
            new FakeTroop(FormationKind.Ranged, -20, 0) { Number = 5, UnitCount = 40, IsShooting = true },
            new FakeTroop(FormationKind.HorseArcher, 50, 50) { Number = 6, UnitCount = 15, IsFollowingPlayer = true }
        });
        _field.Enemies.AddRange(new[]
        {
            new FakeTroop(FormationKind.Ranged, 0, 212) { UnitCount = 50 },
            new FakeTroop(FormationKind.Infantry, 0, 212) { UnitCount = 100 },
            new FakeTroop(FormationKind.Infantry, 0, 212) { UnitCount = 40 }
        });

        (await Question()).Should().Be(string.Join(
            "\n",
            "Отряды:",
            "3 — пехота, 90 чел., справа 35 м, стоит",
            "5 — лучники, 40 чел., слева 20 м, стреляет",
            "6 — конные лучники, 15 чел., впереди справа 70 м, идёт за тобой, ближе всех к врагу",
            "8 — конница, 55 чел., сзади 60 м, движется",
            "Враг: пехота 140, лучники 50; впереди 210 м",
            "",
            $"Приказ: {Order}"));
    }

    [Theory]
    [InlineData(0, 1, Bearing.Ahead)]
    [InlineData(1, 1, Bearing.AheadRight)]
    [InlineData(1, 0, Bearing.Right)]
    [InlineData(1, -1, Bearing.BehindRight)]
    [InlineData(0, -1, Bearing.Behind)]
    [InlineData(-1, -1, Bearing.BehindLeft)]
    [InlineData(-1, 0, Bearing.Left)]
    [InlineData(-1, 1, Bearing.AheadLeft)]
    [InlineData(-0.1f, -1, Bearing.Behind)]
    [InlineData(0.3f, 1, Bearing.Ahead)]
    public void Place_is_told_from_where_the_player_looks(float right, float ahead, Bearing bearing)
    {
        _look = new FieldVector(1, 0);
        var player = new Viewpoint(new FieldVector(200, 300), _look);

        player.BearingOf(player.Position + _look.Right * right + _look * ahead).Should().Be(bearing);
    }

    [Fact]
    public void Fighting_matters_more_than_everything_else()
    {
        var troop = new FakeTroop(FormationKind.Cavalry, 0, 10) { IsMoving = true };
        _field.Own.Add(troop);
        Activity().Should().Be(TroopActivity.Moving);

        troop.IsFollowingPlayer = true;
        Activity().Should().Be(TroopActivity.FollowingPlayer);

        troop.IsShooting = true;
        Activity().Should().Be(TroopActivity.Shooting);

        troop.IsInMelee = true;
        Activity().Should().Be(TroopActivity.Fighting);
    }

    [Fact]
    public void Troops_of_others_and_dead_troops_are_not_reported()
    {
        var foreign = new FakeTroop(FormationKind.Infantry, 0, 10) { Number = 1 };
        var dead = new FakeTroop(FormationKind.Infantry, 0, 10) { Number = 2, UnitCount = 0 };
        var own = new FakeTroop(FormationKind.Infantry, 0, 10) { Number = 3 };
        _field.Own.AddRange(new[] { foreign, dead, own });
        _field.OutOfCommand.Add(foreign);

        Report().Troops.Select(troop => troop.Number).Should().Equal(3);
        Report().Enemy.Should().BeNull();
    }

    [Theory]
    [InlineData(9, "рядом")]
    [InlineData(11, "справа 10 м")]
    public async Task Troop_around_the_player_is_near(float right, string place)
    {
        _field.Own.Add(new FakeTroop(FormationKind.Infantry, right, 0) { Number = 1 });

        (await Question()).Should().Contain($"1 — пехота, 50 чел., {place}, стоит");
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Assault_is_a_siege_in_which_we_do_not_defend(bool isDefense, bool isAssault)
    {
        Report().IsAssault.Should().BeFalse("a field battle has no gates to storm");

        _field.Siege = new FakeSiege(_field) { IsDefense = isDefense };

        Report().IsAssault.Should().Be(isAssault);
    }

    [Fact]
    public async Task Order_is_sent_alone_when_there_is_nobody_to_report_about() => (await Question()).Should().Be(Order);

    private TroopActivity Activity() => Report().Troops.Single().Activity;

    private BattleReport Report() => BattleReport.Of(_field, new Viewpoint(new FieldVector(0, 0), _look));

    private async Task<string> Question()
    {
        var models = new FakeModels { QwenAnswer = """{"groups":[]}""" };
        await models.Interpreter.InterpretOrderAsync(Order, Order, Report(), CancellationToken.None);
        return models.LastQuestion;
    }
}
