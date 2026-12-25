using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class InventedDetailsTests
{
    private const string ToTheEnemy = """{"order":"MoveTo","target":{"side":"Enemy","formation":"All"}}""";

    private readonly FakeModels _models = new();
    private readonly FakeBattlefield _field = new();

    public InventedDetailsTests() => _field.Siege = new FakeSiege(_field);

    public static IEnumerable<object[]> ExamplesForTheModel
    {
        get
        {
            var assembly = typeof(VoicePlan).Assembly;
            using var reader = new StreamReader(assembly.GetManifestResourceStream(assembly.GetManifestResourceNames().Single(name => name.EndsWith("system-prompt.txt")))!);
            var lines = reader.ReadToEnd().Split('\n').Select(line => line.Trim()).ToList();
            return lines
                .Zip(lines.Skip(1), (phrase, answer) => (phrase, answer))
                .Select((example, index) => new object[] { example.phrase, example.answer, ReportBefore(example.phrase, lines.Take(index)) })
                .Where(example => (string)example[1] is var answer && answer.StartsWith("[{") && !answer.Contains("\"do\":[]"))
                .ToList();
        }
    }

    public static IEnumerable<object[]> ExpectedPlans => PhraseSets.Orders.Select(plan => new object[] { plan.Phrase, plan.Answer, "" });

    private static string ReportBefore(string phrase, IEnumerable<string> lines) =>
        phrase.StartsWith("Приказ:") ? string.Join("\n", lines.Reverse().TakeWhile(line => line != "Отряды:")) : "";

    [Theory]
    [InlineData("Пехота, бегом к холму", 70)]
    [InlineData("Вторая группа, подойдите поближе", 2)]
    [InlineData("Седьмой отряд, к врагу", 7)]
    [InlineData("Пехота, на двадцать пять метров", 20)]
    [InlineData("Пехота, на двадцать пять метров", 5)]
    public async Task Distance_nobody_named_is_dropped(string phrase, float meters) =>
        (await Step(phrase, MoveTo(meters))).Distance.Should().BeNull();

    [Theory]
    [InlineData("на 70 метров", 70)]
    [InlineData("на 50м", 50)]
    [InlineData("в 70-ти метрах", 70)]
    [InlineData("на 100-150 метров", 150)]
    [InlineData("на два метра", 2)]
    [InlineData("в трёх шагах", 3)]
    [InlineData("в четырёх шагах", 4)]
    [InlineData("в пяти метрах", 5)]
    [InlineData("в восьми метрах", 8)]
    [InlineData("в десяти метрах", 10)]
    [InlineData("в двенадцати метрах", 12)]
    [InlineData("в двадцати метрах", 20)]
    [InlineData("на тридцать метров", 30)]
    [InlineData("в тридцати пяти шагах", 35)]
    [InlineData("в сорока метрах", 40)]
    [InlineData("в пятидесяти метрах", 50)]
    [InlineData("на восемьдесят метров", 80)]
    [InlineData("в девяноста метрах", 90)]
    [InlineData("на сто метров", 100)]
    [InlineData("в ста двадцати метрах", 120)]
    [InlineData("на двести пятьдесят пять метров", 255)]
    [InlineData("на сотню метров", 100)]
    [InlineData("на две сотни шагов", 200)]
    [InlineData("на полторы сотни шагов", 150)]
    [InlineData("на полсотни метров", 50)]
    [InlineData("на десяток шагов", 10)]
    [InlineData("на пару десятков шагов", 20)]
    [InlineData("на пятьдесят шестьдесят метров", 60)]
    [InlineData("на полкилометра", 500)]
    [InlineData("на километр", 1000)]
    public async Task Distance_named_by_the_player_is_kept(string distance, float meters) =>
        (await Step($"Вторая группа, подойдите к врагу {distance} и ждите", MoveTo(meters))).Distance!.Meters.Should().Be(meters);

    [Fact]
    public async Task Missile_range_is_not_a_number() =>
        (await Step("Лучники, подойдите, чтобы доставать", """{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"distance":"MissileRange"}"""))
            .Distance.Should().BeSameAs(StepDistance.MissileRange);

    [Theory]
    [InlineData("Пехота, штурм вторых ворот", "Right")]
    [InlineData("Пехота, поспешите к левой башне", "Right")]
    [InlineData("Пехота, отправляйтесь к башне", "Right")]
    [InlineData("Пехота, к первой башне", "Left")]
    [InlineData("Пехота, к ближней башне", "Middle")]
    public async Task Side_nobody_named_is_dropped(string phrase, string side) =>
        (await Step(phrase, Man(side))).Object!.Side.Should().BeNull();

    [Theory]
    [InlineData("левую башню", Flank.Left)]
    [InlineData("башню слева", Flank.Left)]
    [InlineData("самую левую башню", Flank.Left)]
    [InlineData("правую башню", Flank.Right)]
    [InlineData("башню справа", Flank.Right)]
    [InlineData("ту башню, что правее", Flank.Right)]
    [InlineData("среднюю башню", Flank.Middle)]
    [InlineData("башню посередине", Flank.Middle)]
    [InlineData("башню посредине", Flank.Middle)]
    [InlineData("центральную башню", Flank.Middle)]
    [InlineData("башню в центре", Flank.Middle)]
    public async Task Side_named_by_the_player_is_kept(string tower, Flank side) =>
        (await Step($"Пехота, налегайте на {tower}", Man(side.ToString()))).Object!.Side.Should().Be(side);

    [Theory]
    [InlineData("Пехота, подбегайте к воротам")]
    [InlineData("Пехота, скорее к внутренним воротам")]
    [InlineData("Пехота, подойдите к их воротам")]
    public async Task Order_to_the_gate_does_not_lead_to_the_enemy(string phrase)
    {
        foreach (var answer in new[] { ToTheEnemy, MoveTo(70) })
        {
            (await Understand(phrase, answer)).Describe().Should().Be("Infantry: Guard (Gate)");
        }
    }

    [Theory]
    [InlineData("Пехота, встаньте за врагом у ворот", ToTheEnemy)]
    [InlineData("Пехота, преследуйте их к воротам", ToTheEnemy)]
    [InlineData("Пехота, подойдите к противнику, туда, к воротам", ToTheEnemy)]
    [InlineData("Пехота, подойдите к защитникам у ворот", ToTheEnemy)]
    [InlineData("Пехота, подойдите к воротам на сорок метров", """{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"distance":40}""")]
    [InlineData("Пехота, зайдите в тыл, к воротам", """{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"approach":"Rear"}""")]
    [InlineData("Пехота, к стрелкам, к воротам", """{"order":"MoveTo","target":{"side":"Enemy","formation":"Ranged"}}""")]
    [InlineData("Пехота, за лучниками к воротам", """{"order":"MoveTo","target":{"side":"Own","formation":"Ranged"},"approach":"Rear"}""")]
    [InlineData("Пехота, займите холм ближе к воротам", """{"order":"Move"}""")]
    [InlineData("Пехота, к воротам и в бой", ToTheEnemy + """,{"order":"Charge"}""")]
    public async Task Other_orders_near_the_gate_stay_as_they_are(string phrase, string steps) =>
        (await Understand(phrase, steps)).Describe().Should().Be(VoicePlan.Parse(Answer(steps)).Describe());

    [Theory]
    [InlineData(true)]
    [InlineData(null)]
    public async Task Only_an_assault_replaces_the_enemy_with_the_gate(bool? isDefense)
    {
        _field.Siege = isDefense is { } defends ? new FakeSiege(_field) { IsDefense = defends } : null;

        (await Understand("Пехота, подбегайте к воротам", ToTheEnemy)).Describe().Should().Be("Infantry: MoveTo (Enemy All)");
    }

    [Theory]
    [MemberData(nameof(ExamplesForTheModel))]
    [MemberData(nameof(ExpectedPlans))]
    public async Task Right_answers_stay_as_they_are(string phrase, string answer, string report)
    {
        PlaceTroopsOf(report);

        WithoutReplacements((await Read(phrase, answer)).Describe()).Should().Be(VoicePlan.Parse(answer).Describe());
    }

    private void PlaceTroopsOf(string report) =>
        _field.Own.AddRange(
            from Match line in Regex.Matches(report, @"^(\d) — ([^,]+), \d+ чел\.", RegexOptions.Multiline)
            select new FakeTroop(KindsInReport[line.Groups[2].Value], 0, 0) { Number = int.Parse(line.Groups[1].Value) });

    private static readonly IReadOnlyDictionary<string, FormationKind> KindsInReport = new Dictionary<string, FormationKind>
    {
        ["пехота"] = FormationKind.Infantry,
        ["лучники"] = FormationKind.Ranged,
        ["конница"] = FormationKind.Cavalry,
        ["конные лучники"] = FormationKind.HorseArcher
    };

    private static string WithoutReplacements(string description) => Regex.Replace(description, @" or Group\d|\b(?:Left|Right) half of ", "");

    private static string MoveTo(float meters) => $$"""{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"distance":{{meters}}}""";

    private static string Man(string side) => $$$"""{"order":"Man","object":{"kind":"SiegeTower","side":"{{{side}}}"}}""";

    private static string Answer(string steps) => $$"""{"groups":[{"to":"пехота","formations":["Infantry"],"steps":[{{steps}}]}]}""";

    private async Task<PlanStep> Step(string phrase, string step) => (await Understand(phrase, step)).Groups.Single().Steps.Single();

    private async Task<VoicePlan> Understand(string phrase, string steps)
    {
        var asked = _models.QwenRequests;
        var plan = await Read(phrase, Answer(steps));
        _models.QwenRequests.Should().Be(asked + 1, "only the answers of the model are checked");
        return plan;
    }

    private async Task<VoicePlan> Read(string phrase, string answer)
    {
        _models.QwenAnswer = answer;
        var report = BattleReport.Of(_field, new Viewpoint(new FieldVector(0, 0), FakeTroop.North));
        var result = await _models.Interpreter.InterpretOrderAsync(phrase, phrase, report, CancellationToken.None);
        result.Problem.Should().BeNull();
        return result.Meaning!;
    }
}
