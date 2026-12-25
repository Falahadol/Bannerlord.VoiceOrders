using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Bannerlord.VoiceOrders.Events;

internal sealed class PersonalFightModel : EncounterModel
{
    private readonly Func<PartyBase, bool> _isPersonalEnemy;

    public PersonalFightModel(Func<PartyBase, bool> isPersonalEnemy) => _isPersonalEnemy = isPersonalEnemy;

    public override float NeededMaximumLandDistanceForEncounteringMobileParty => BaseModel.NeededMaximumLandDistanceForEncounteringMobileParty;

    public override float NeededMaximumNavalDistanceForEncounteringMobileParty => BaseModel.NeededMaximumNavalDistanceForEncounteringMobileParty;

    public override float MaximumAllowedLandDistanceForEncounteringMobilePartyInArmy => BaseModel.MaximumAllowedLandDistanceForEncounteringMobilePartyInArmy;

    public override float MaximumAllowedNavalDistanceForEncounteringMobilePartyInArmy => BaseModel.MaximumAllowedNavalDistanceForEncounteringMobilePartyInArmy;

    public override float NeededMaximumDistanceForEncounteringTown => BaseModel.NeededMaximumDistanceForEncounteringTown;

    public override float NeededMaximumDistanceForEncounteringBlockade => BaseModel.NeededMaximumDistanceForEncounteringBlockade;

    public override float NeededMaximumDistanceForEncounteringVillage => BaseModel.NeededMaximumDistanceForEncounteringVillage;

    public override float GetEncounterJoiningRadius => BaseModel.GetEncounterJoiningRadius;

    public override float GetSettlementBeingNearFieldBattleRadius => BaseModel.GetSettlementBeingNearFieldBattleRadius;

    public override float PlayerParleyDistance => BaseModel.PlayerParleyDistance;

    public override int MinimumNumberOfMenForAttackingVillageViaScene => BaseModel.MinimumNumberOfMenForAttackingVillageViaScene;

    public override bool IsEncounterExemptFromHostileActions(PartyBase side1, PartyBase side2) =>
        IsPersonal(side1, side2) || IsPersonal(side2, side1) || BaseModel.IsEncounterExemptFromHostileActions(side1, side2);

    public override bool CanMainHeroDoParleyWithParty(PartyBase partyBase, out TextObject explanation) => BaseModel.CanMainHeroDoParleyWithParty(partyBase, out explanation);

    public override Hero GetLeaderOfSiegeEvent(SiegeEvent siegeEvent, BattleSideEnum side) => BaseModel.GetLeaderOfSiegeEvent(siegeEvent, side);

    public override Hero GetLeaderOfMapEvent(MapEvent mapEvent, BattleSideEnum side) => BaseModel.GetLeaderOfMapEvent(mapEvent, side);

    public override int GetCharacterSergeantScore(Hero hero) => BaseModel.GetCharacterSergeantScore(hero);

    public override IEnumerable<PartyBase> GetDefenderPartiesOfSettlement(Settlement settlement, MapEvent.BattleTypes mapEventType) => BaseModel.GetDefenderPartiesOfSettlement(settlement, mapEventType);

    public override PartyBase GetNextDefenderPartyOfSettlement(Settlement settlement, ref int partyIndex, MapEvent.BattleTypes mapEventType) => BaseModel.GetNextDefenderPartyOfSettlement(settlement, ref partyIndex, mapEventType);

    public override MapEventComponent CreateMapEventComponentForEncounter(PartyBase attackerParty, PartyBase defenderParty, MapEvent.BattleTypes battleType) => BaseModel.CreateMapEventComponentForEncounter(attackerParty, defenderParty, battleType);

    public override ExplainedNumber GetBribeChance(MobileParty defenderParty, MobileParty attackerParty) => BaseModel.GetBribeChance(defenderParty, attackerParty);

    public override float GetSurrenderChance(MobileParty defenderParty, MobileParty attackerParty) => BaseModel.GetSurrenderChance(defenderParty, attackerParty);

    public override float GetMapEventSideRunAwayChance(MapEventSide mapEventside) => BaseModel.GetMapEventSideRunAwayChance(mapEventside);

    public override void FindNonAttachedNpcPartiesWhoWillJoinPlayerEncounter(List<MobileParty> partiesToJoinPlayerSide, List<MobileParty> partiesToJoinEnemySide) => BaseModel.FindNonAttachedNpcPartiesWhoWillJoinPlayerEncounter(partiesToJoinPlayerSide, partiesToJoinEnemySide);

    public override bool CanPlayerForceBanditsToJoin(out TextObject explanation) => BaseModel.CanPlayerForceBanditsToJoin(out explanation);

    public override bool IsPartyUnderPlayerCommand(PartyBase party) => BaseModel.IsPartyUnderPlayerCommand(party);

    public override MBReadOnlyList<MobileParty> GetPartiesToTeleportOnMapEventFinalize(MapEvent mapEvent) => BaseModel.GetPartiesToTeleportOnMapEventFinalize(mapEvent);

    private bool IsPersonal(PartyBase player, PartyBase enemy) => player is not null && enemy is not null && player == PartyBase.MainParty && _isPersonalEnemy(enemy);
}
