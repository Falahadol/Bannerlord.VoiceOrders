using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class ShortAnswerTests
{
    [Fact]
    public void Short_and_long_answers_give_the_same_plan()
    {
        var samples = JArray.Parse(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "short-answers.ru.json")));

        samples.Should().NotBeEmpty();
        foreach (var sample in samples)
        {
            var phrase = sample.Value<string>("phrase")!;
            Read(sample["short"]!.ToString(), phrase).Should().BeEquivalentTo(Read(sample["long"]!.ToString(), phrase), options => options.WithStrictOrdering(), phrase);
        }
    }

    [Theory]
    [InlineData("""{"wait":{"Arrived":"Group1"},"do":"Charge"}""", "Charge (when Group1 arrives)")]
    [InlineData("""{"wait":{"Engaged":"Infantry"},"do":"Charge","at":"Enemy Ranged"}""", "Charge (Enemy Ranged, when Infantry is in melee)")]
    [InlineData("""{"wait":{"EnemyWithin":40,"of":"Cavalry"},"do":"HoldFire"}""", "HoldFire (when Cavalry enemy is within 40 m)")]
    [InlineData("""{"wait":{"Elapsed":10},"do":"FollowMe"}""", "FollowMe (after 10 s)")]
    [InlineData("""{"do":"MoveTo","at":"Own Ranged1","side":"Left","m":"MissileRange"}""", "MoveTo (Own Ranged1, Left, MissileRange)")]
    [InlineData("""{"wait":null,"do":"Man","obj":"Catapult","side":"Left","every":true}""", "Man (every Left Catapult)")]
    [InlineData("""{"wait":null,"do":"FallBack","m":3}""", "FallBack (3 m)")]
    [InlineData("""{"wait":{"Attacked":"Ranged","by":"Cavalry"},"do":"Protect","at":"Own Ranged","side":"Left","from":"Cavalry"}""", "Protect (Own Ranged, from Cavalry, Left, when Cavalry attacks Ranged)")]
    [InlineData("""{"do":"MoveTo","at":"Player","side":"Right"}""", "MoveTo (Player, Right)")]
    [InlineData("""{"wait":{"PlayerStopped":true},"do":"Circle","at":"Enemy Infantry"}""", "Circle (Enemy Infantry, when the player stops)")]
    [InlineData("""{"wait":{"NoArrows":"Ranged"},"do":"Surround","at":"Enemy All"}""", "Surround (Enemy All, when Ranged is out of arrows)")]
    public void Every_field_has_its_place(string step, string expected)
    {
        var plan = VoicePlan.Parse($$"""[{"to":"конница","who":["Cavalry"],"do":[{{step}}]}]""");

        plan.Describe().Should().Be($"Cavalry: {expected}");
    }

    [Fact]
    public void Empty_list_is_no_order()
    {
        var plan = VoicePlan.Parse("[]");

        plan.Groups.Should().BeEmpty();
        plan.AwaitsOrder.Should().BeFalse();
    }

    [Fact]
    public async Task Order_is_awaited_when_the_troops_are_only_named()
    {
        var models = new FakeModels { QwenAnswer = """[{"to":"те, кто у тарана","who":["Group2"],"do":[]}]""" };

        var order = await models.Interpreter.InterpretOrderAsync("Те, кто у тарана…", "Те, кто у тарана…", null, default);

        order.IsUnfinished.Should().BeTrue();
        order.Problem.Should().Be("say the order");
    }

    [Fact]
    public void Troops_without_an_order_are_left_alone_when_others_have_one()
    {
        var plan = VoicePlan.Parse("""[{"to":"лучники","who":["Ranged"],"do":[{"wait":null,"do":"FireAtWill"}]},{"to":"пехота","who":["Infantry"],"do":[]}]""");

        plan.AwaitsOrder.Should().BeFalse();
        plan.Describe().Should().Be("Ranged: FireAtWill", "an empty order would cancel what the infantry is doing");
    }

    [Theory]
    [InlineData("""["Charge"]""")]
    [InlineData("""[{"to":"","do":[{"do":"Charge"}]}]""")]
    [InlineData("""[{"to":"","who":[],"do":"Charge"}]""")]
    [InlineData("""[{"to":"","who":[],"do":[{"wait":null}]}]""")]
    [InlineData("""[{"to":"","who":[],"do":[{"wait":{"Sunset":1},"do":"Charge"}]}]""")]
    [InlineData("""[{"to":"","who":[],"do":[{"wait":5,"do":"Charge"}]}]""")]
    [InlineData("""[{"to":"","who":[],"do":[{"do":"Charge","at":"Infantry"}]}]""")]
    [InlineData("""[{"to":"","who":["Elves"],"do":[{"do":"Charge"}]}]""")]
    [InlineData("""[{"to":"","who":[],"do":[{"do":"Charge"}""")]
    public void Broken_answer_is_refused(string answer) =>
        FluentActions.Invoking(() => VoicePlan.Parse(answer)).Should().Throw<JsonException>("other failures are not reported as an unreadable answer");

    [Theory]
    [InlineData("Пехота, стена щитов и на ворота", "Destroy (Gate)")]
    [InlineData("Пехота, стена щитов и на внутренние ворота!", "Destroy (Gate)")]
    [InlineData("Пехота, стена щитов и к воротам", "Guard (Gate)")]
    [InlineData("Пехота, стена щитов, прикройте вход на ворота", "Guard (Gate)")]
    public void Troops_sent_onto_the_gates_break_them(string phrase, string expected) =>
        Read("""[{"to":"пехота","who":["Infantry"],"do":[{"do":"ArrangementCloseOrder"},{"do":"Guard","obj":"Gate"}]}]""", phrase)
            .Describe().Should().Be($"Infantry: ArrangementCloseOrder > {expected}");

    private static VoicePlan Read(string answer, string phrase) => QwenClient.ReadPlan(answer, phrase, null);
}
