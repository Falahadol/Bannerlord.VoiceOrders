using System.Linq;
using Bannerlord.VoiceOrders.Core.Events;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace Bannerlord.VoiceOrders.Events;

internal sealed class HuntBattles
{
    private readonly HuntCampaign _campaign;
    private bool _isCaptainInBattle;

    public HuntBattles(HuntCampaign campaign) => _campaign = campaign;

    public void Follow()
    {
        CampaignEvents.MapEventStarted.AddNonSerializedListener(_campaign, (_, attacker, defender) => OnBattleStarted(attacker, defender));
        CampaignEvents.HeroPrisonerTaken.AddNonSerializedListener(_campaign, OnPrisonerTaken);
        CampaignEvents.HeroPrisonerReleased.AddNonSerializedListener(_campaign, (prisoner, _, _, detail, _) => OnPrisonerReleased(prisoner, detail));
        CampaignEvents.MapEventEnded.AddNonSerializedListener(_campaign, OnBattleEnded);
        CampaignEvents.HeroKilledEvent.AddNonSerializedListener(_campaign, (victim, killer, detail, _) => OnKilled(victim, killer, detail));
        CampaignEvents.VillageLooted.AddNonSerializedListener(_campaign, village => GrudgeWatch.OnVillageLooted(_campaign.Grudges, village));
    }

    private void OnBattleStarted(PartyBase attacker, PartyBase defender) =>
        _isCaptainInBattle = (attacker == PartyBase.MainParty && IsCaptainOf(defender)) || (defender == PartyBase.MainParty && IsCaptainOf(attacker)) || (_isCaptainInBattle && MapEvent.PlayerMapEvent is not null);

    private bool IsCaptainOf(PartyBase party) => party.LeaderHero is { } leader && _campaign.HuntOnPlayer.IsCaptain(leader.StringId);

    private void OnPrisonerTaken(PartyBase captor, Hero prisoner)
    {
        if (prisoner == Hero.MainHero)
        {
            _campaign.HuntOnPlayer.OnPlayerCaptured(captor.LeaderHero?.StringId ?? "");
            return;
        }

        if (captor.LeaderHero is { } captain)
        {
            _campaign.Manhunts.OnTargetCaptured(captain.StringId, prisoner.StringId);
        }

        if (captor == PartyBase.MainParty && _campaign.Hunt.IsHuntedByPlayer(prisoner.StringId))
        {
            _campaign.Hunt.OnTargetCaptured();
        }
        else
        {
            GrudgeWatch.OnPrisonerTaken(_campaign.Grudges, captor, prisoner);
        }
    }

    private void OnPrisonerReleased(Hero prisoner, EndCaptivityDetail detail)
    {
        if (prisoner == Hero.MainHero)
        {
            _campaign.HuntOnPlayer.OnPlayerFree();
        }

        _campaign.Captains.OnFree(prisoner.StringId);
        if (detail != EndCaptivityDetail.ReleasedAfterBattle || _campaign.Manhunts.FindByTarget(prisoner.StringId) is { State: ManhuntState.Held })
        {
            _campaign.Manhunts.OnTargetFree(prisoner.StringId);
        }

        if (!_campaign.Hunt.IsHuntedByPlayer(prisoner.StringId))
        {
            return;
        }

        if (detail is EndCaptivityDetail.ReleasedByChoice or EndCaptivityDetail.Ransom)
        {
            _campaign.Hunt.OnTargetReleasedByPlayer();
        }
        else if (detail != EndCaptivityDetail.Death)
        {
            _campaign.Hunt.OnTargetEscaped();
        }
    }

    private void OnBattleEnded(MapEvent battle)
    {
        EndSquadsBattle(battle);
        if (battle.IsPlayerMapEvent && EndHuntersBattle(battle))
        {
            return;
        }

        if (!battle.IsPlayerMapEvent || _campaign.Hunt.Contract is not { } contract || !battle.PartiesOnSide(battle.PlayerSide.GetOppositeSide()).Any(party => GrudgeWatch.FindLord(party.Party)?.StringId == contract.Target))
        {
            GrudgeWatch.OnBattleEnded(_campaign.Grudges, battle);
            return;
        }

        TakeInfluenceBack(battle);
        if (battle.WinningSide == battle.PlayerSide)
        {
            _campaign.Hunt.OnTargetBeaten();
        }
        else if (battle.HasWinner)
        {
            _campaign.Hunt.OnPlayerBeaten();
        }
    }

    private void EndSquadsBattle(MapEvent battle)
    {
        var isPlayerWinner = battle.IsPlayerMapEvent && battle.HasWinner && battle.WinningSide == battle.PlayerSide;
        foreach (var hunt in _campaign.Manhunts.All.Where(hunt => hunt.Captain is { } id && CampaignEventWorld.Find(id) is { IsAlive: true, PartyBelongedTo: null }).ToList())
        {
            _campaign.Manhunts.OnCaptainBeaten(hunt, isPlayerWinner);
        }
    }

    private bool EndHuntersBattle(MapEvent battle)
    {
        var isWon = battle.HasWinner && battle.WinningSide == battle.PlayerSide;
        if (_isCaptainInBattle)
        {
            _isCaptainInBattle = false;
            TakeInfluenceBack(battle);
            if (isWon && _campaign.HuntOnPlayer.Bounty?.Captain is { } id && CampaignEventWorld.Find(id) is { IsAlive: true, PartyBelongedTo: null })
            {
                _campaign.HuntOnPlayer.OnCaptainBeaten();
            }

            return true;
        }

        if (battle.PartiesOnSide(battle.PlayerSide.GetOppositeSide()).Select(party => GrudgeWatch.FindLord(party.Party)).FirstOrDefault(lord => lord is not null && _campaign.IsEnemyWithoutWar(lord)) is not { } enemy)
        {
            return false;
        }

        TakeInfluenceBack(battle);
        if (isWon && _campaign.HuntOnPlayer.IsRider(enemy.StringId))
        {
            _campaign.HuntOnPlayer.OnRiderBeaten();
        }
        else if (isWon)
        {
            _campaign.HuntOnPlayer.OnCustomerBeaten();
        }

        return true;
    }

    private static void TakeInfluenceBack(MapEvent battle)
    {
        var gained = battle.PartiesOnSide(battle.PlayerSide).Where(party => party.Party == PartyBase.MainParty).Sum(party => party.GainedInfluence);
        if (gained > 0 && Clan.PlayerClan.Kingdom is not null)
        {
            ChangeClanInfluenceAction.Apply(Clan.PlayerClan, -gained);
        }
    }

    private void OnKilled(Hero victim, Hero? killer, KillCharacterAction.KillCharacterActionDetail detail)
    {
        GrudgeWatch.OnKilled(_campaign.Grudges, victim, killer, detail);
        if (_campaign.Hunt.IsHuntedByPlayer(victim.StringId))
        {
            _campaign.Hunt.OnTargetDied(killer == Hero.MainHero);
        }
        else if (_campaign.Hunt.IsCustomer(victim.StringId))
        {
            _campaign.Hunt.OnCustomerDied();
        }

        _campaign.HuntOnPlayer.OnDied(victim.StringId);
        _campaign.Manhunts.OnDied(victim.StringId);
        _campaign.Captains.OnDied(victim.StringId);
        _campaign.Hunt.Forget(victim.StringId);
    }
}
