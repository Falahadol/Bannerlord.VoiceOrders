using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class SiegePhrasesTests
{
    [Theory]
    [InlineData("Пехота, к тарану!", "Infantry: Man (Ram)")]
    [InlineData("Первая группа, толкайте таран", "Group1: Man (Ram)")]
    [InlineData("Пехота, к левой осадной башне", "Infantry: Man (Left SiegeTower)")]
    [InlineData("Вторая группа, катите башню к стене", "Group2: Man (SiegeTower)")]
    [InlineData("Первые лучники, займите башню слева", "Ranged1: Man (Left SiegeTower)")]
    [InlineData("Пехота, на лестницу!", "Infantry: Man (Ladder)")]
    [InlineData("Пехота, к лестнице", "Infantry: Man (Ladder)")]
    [InlineData("Пехота, на центральную лестницу", "Infantry: Man (Middle Ladder)")]
    [InlineData("Третья группа, лезьте по правой лестнице", "Group3: Man (Right Ladder)")]
    [InlineData("Поднимайте лестницу!", "Man (Ladder)")]
    [InlineData("Лучники, к катапульте", "Ranged: Man (Catapult)")]
    [InlineData("Третья группа, к катапульте.", "Group3: Man (Catapult)")]
    [InlineData("Лучники, стреляйте из баллисты", "Ranged: Man (Ballista)")]
    [InlineData("Четвёртая группа, встаньте к требушету", "Group4: Man (Trebuchet)")]
    [InlineData("Займите правое орудие", "Man (Right SiegeEngine)")]
    [InlineData("Лучники, сбрасывайте камни", "Ranged: Man (Stones)")]
    [InlineData("Кидайте камни!", "Man (Stones)")]
    public void Man_is_heard(string phrase, string plan) => Verify(phrase, plan);

    [Fact]
    public void Troops_may_be_named_at_the_end() => SimpleOrders.Find("К тарану, пехота!")!.Describe().Should().Be("Infantry: Man (Ram)");

    [Theory]
    [InlineData("Пехота, закройте левые ворота", "Infantry: CloseGate (Left Gate)")]
    public void Side_of_the_gate_is_kept(string phrase, string plan) => Verify(phrase, plan);

    [Theory]
    [InlineData("Все, займите катапульты", "All: Man (every Catapult)")]
    [InlineData("Все к орудиям!", "All: Man (every SiegeEngine)")]
    [InlineData("Лучники, займите все левые баллисты", "Ranged: Man (every Left Ballista)")]
    [InlineData("Пехота, на лестницы!", "Infantry: Man (every Ladder)")]
    [InlineData("Сбрасывайте камни со всех точек", "Man (every Stones)")]
    [InlineData("Уничтожьте их катапульты", "Destroy (every Catapult)")]
    [InlineData("Отойдите от орудий", "Leave (every SiegeEngine)")]
    public void Plural_means_every_object(string phrase, string plan) => Verify(phrase, plan);

    [Theory]
    [InlineData("Пехота, отойдите от орудия", "Infantry: Leave (SiegeEngine)")]
    [InlineData("Бросьте таран", "Leave (Ram)")]
    [InlineData("Вторая группа, оставьте левую лестницу", "Group2: Leave (Left Ladder)")]
    public void Leave_is_heard(string phrase, string plan) => Verify(phrase, plan);

    [Theory]
    [InlineData("Пехота, ломайте ворота", "Infantry: Destroy (Gate)")]
    [InlineData("Выбивайте ворота!", "Destroy (Gate)")]
    [InlineData("Конница, уничтожьте их катапульту", "Cavalry: Destroy (Catapult)")]
    [InlineData("Пехота, разбейте левую вражескую башню", "Infantry: Destroy (Left SiegeTower)")]
    [InlineData("Пехота, в атаку на ворота", "Infantry: Destroy (Gate)")]
    [InlineData("На ворота!", "Destroy (Gate)")]
    [InlineData("Первый отряд, на ворота", "Group1: Destroy (Gate)")]
    [InlineData("Все, вперёд на ворота", "All: Destroy (Gate)")]
    [InlineData("Штурмуйте ворота", "Destroy (Gate)")]
    [InlineData("Конница, штурмуй внутренние ворота", "Cavalry: Destroy (Gate)")]
    [InlineData("К воротам, в атаку!", "Destroy (Gate)")]
    [InlineData("Пехота, к воротам и в атаку", "Infantry: Destroy (Gate)")]
    [InlineData("Второй отряд, к внутренним воротам, в атаку", "Group2: Destroy (Gate)")]
    [InlineData("Ломайте вторые ворота", "Destroy (Gate)")]
    [InlineData("Пехота, в атаку на внутренние ворота", "Infantry: Destroy (Gate)")]
    [InlineData("Пехота, на вторые ворота", "Infantry: Destroy (Gate)")]
    [InlineData("Выбивайте следующие ворота", "Destroy (Gate)")]
    public void Destroy_is_heard(string phrase, string plan) => Verify(phrase, plan);

    [Theory]
    [InlineData("Пехота, закройте ворота", "Infantry: CloseGate")]
    [InlineData("Закрыть ворота!", "CloseGate")]
    [InlineData("Первая группа, откройте ворота", "Group1: OpenGate")]
    public void Gate_orders_are_heard(string phrase, string plan) => Verify(phrase, plan);

    [Theory]
    [InlineData("Пехота, к воротам", "Infantry: Guard (Gate)")]
    [InlineData("Встаньте к воротам", "Guard (Gate)")]
    [InlineData("Вторая группа, охраняйте ворота", "Group2: Guard (Gate)")]
    [InlineData("Пехота, встаньте у левой лестницы", "Infantry: Guard (Left Ladder)")]
    [InlineData("Первая группа лучников, встаньте возле средней башни", "Ranged1: Guard (Middle SiegeTower)")]
    [InlineData("Лучники, прикройте таран", "Ranged: Guard (Ram)")]
    public void Guard_is_heard(string phrase, string plan) => Verify(phrase, plan);

    [Theory]
    [InlineData("Все, кроме второй группы, на лестницу", FormationKind.Group2)]
    [InlineData("Все, кроме лучников, к тарану", FormationKind.Ranged)]
    [InlineData("К тарану все, кроме первых лучников", FormationKind.Ranged1)]
    public void Everyone_except_some_is_heard(string phrase, FormationKind excepted)
    {
        var group = SimpleOrders.Find(phrase)!.Groups.Should().ContainSingle().Subject;

        group.Formations.Should().Equal(FormationKind.All);
        group.Except.Should().Equal(excepted);
    }

    [Theory]
    [InlineData("Стреляйте по тарану", "ShootAt (Ram)")]
    [InlineData("Стреляйте по башне и тарану", "ShootAt (SiegeTower) > ShootAt (Ram)")]
    [InlineData("Лучники, огонь по левой башне и по правой башне", "Ranged: ShootAt (Left SiegeTower) > ShootAt (Right SiegeTower)")]
    [InlineData("Стреляйте по башням", "ShootAt (every SiegeTower)")]
    [InlineData("Стреляйте по вражеской катапульте", "ShootAt (Catapult)")]
    [InlineData("Стреляйте по кому хотите", "ShootAt")]
    public void Targets_of_the_guns_are_heard(string phrase, string plan) => Verify(phrase, plan);

    [Theory]
    [InlineData("Войска с лестницами, стоять!", "crew of every Ladder: StandYourGround")]
    [InlineData("Кто у тарана, стоять", "crew of Ram: StandYourGround")]
    [InlineData("Все, кто у тарана, в атаку", "crew of Ram: Charge")]
    [InlineData("Отряд на левой башне, стойте", "crew of Left SiegeTower: StandYourGround")]
    [InlineData("Расчёты катапульт, назад", "crew of every Catapult: FallBack")]
    [InlineData("Люди у камней, за мной", "crew of Stones: FollowMe")]
    public void Troops_are_called_by_their_work(string phrase, string plan) => Verify(phrase, plan);

    [Theory]
    [InlineData("Их таран уже у ворот")]
    [InlineData("Стреляйте по лестнице")]
    [InlineData("Стреляйте по лучникам и тарану")]
    [InlineData("Войска с лестницами")]
    [InlineData("Кто у тарана")]
    [InlineData("Ворота сломаны")]
    [InlineData("Они лезут по лестницам")]
    [InlineData("Наша катапульта горит")]
    [InlineData("Вчера нам не открыли ворота")]
    [InlineData("К тарану?")]
    [InlineData("Не к тарану")]
    [InlineData("Отойдите от ворот")]
    [InlineData("Бросьте камни")]
    [InlineData("Отойдите от камней")]
    [InlineData("Пехота, у ворот")]
    [InlineData("Закройте внутренние ворота")]
    [InlineData("Смотрите на ворота")]
    [InlineData("Сломайте лестницу")]
    [InlineData("К тарану, потом в атаку")]
    [InlineData("Первая группа, на левую лестницу, вторая группа, на правую")]
    [InlineData("К стене")]
    [InlineData("К таранам лестницу")]
    public void Unclear_phrase_is_left_to_the_model(string phrase) => SimpleOrders.Find(phrase).Should().BeNull();

    private static void Verify(string phrase, string plan)
    {
        foreach (var heard in new[] { phrase, phrase + ".", phrase.ToUpperInvariant(), phrase.Replace(",", "") })
        {
            (SimpleOrders.Find(heard)?.Describe() ?? "").Should().Be(plan.Contains(":") ? plan : $"All: {plan}", "it was heard as '{0}'", heard);
        }
    }
}
