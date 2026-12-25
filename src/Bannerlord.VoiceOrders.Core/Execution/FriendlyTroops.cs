using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class FriendlyTroops
{
    private readonly IBattlefield _field;
    private readonly IReadOnlyDictionary<FormationKind, IReadOnlyList<ITroop>> _numberedAtTheStart;

    public FriendlyTroops(IBattlefield field)
    {
        _field = field;
        var troops = field.CommandedTroops;
        _numberedAtTheStart = FormationKindTraits.NumberedInKind.ToDictionary(formation => formation, formation => troops.Called(formation));
    }

    public IReadOnlyList<ITroop> Called(FormationKind formation) =>
        _numberedAtTheStart.TryGetValue(formation, out var numbered) ? numbered.OfKind(FormationKind.All) : _field.FriendlyTroops.Called(formation);
}
