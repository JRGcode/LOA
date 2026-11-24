using System;
using LOA.Systems.Bands;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;

namespace LOA.Adapters
{
    /// <summary>
    /// The game behind the band and market logic. Checked against refs/1.5.7:
    /// CharacterObject.cs (Find through MBObjectManager, Tier, Culture, Name), BasicCharacterObject.IsHero,
    /// Roster/TroopRoster.cs (FindIndexOfTroop, GetElementNumber includes wounded, GetElementWoundedNumber,
    /// AddToCounts(character, count, insertAtFront, woundedCount): a negative count with a negative wounded
    /// count removes that many men, that many of them wounded), Party/MobileParty.cs (MainParty, MemberRoster,
    /// CurrentSettlement), ComponentInterfaces/PartyWageModel.cs (GetTroopRecruitmentCost), Settlements/
    /// Settlement.cs (Find, IsTown, Town, Name), Settlements/Town.cs (Prosperity, Culture, OwnerClan) and
    /// Hero.GetRelation.
    /// </summary>
    internal sealed class CampaignTroops : ITroopWorld
    {
        public bool TroopExists(string troopId) => Find(troopId) != null;

        public TroopInfo? GetTroop(string troopId)
        {
            var troop = Find(troopId);
            return troop == null ? null : new TroopInfo(troop.StringId, troop.Name?.ToString() ?? troop.StringId, troop.Tier, troop.Culture?.StringId);
        }

        public int GetPartyCount(string troopId)
        {
            var troop = Find(troopId);
            var roster = Roster;
            return troop == null || roster == null ? 0 : roster.GetElementNumber(troop);
        }

        public int AddToParty(string troopId, int count)
        {
            var troop = Find(troopId);
            var roster = Roster;
            if (troop == null || roster == null || count <= 0)
            {
                return 0;
            }

            roster.AddToCounts(troop, count);
            return count;
        }

        public int RemoveFromParty(string troopId, int count)
        {
            var troop = Find(troopId);
            var roster = Roster;
            if (troop == null || roster == null || count <= 0)
            {
                return 0;
            }

            var index = roster.FindIndexOfTroop(troop);
            if (index < 0)
            {
                return 0;
            }

            var number = roster.GetElementNumber(index);
            var wounded = roster.GetElementWoundedNumber(index);
            var remove = Math.Min(count, number);
            var fromWounded = Math.Max(0, remove - Math.Max(0, number - wounded));
            roster.AddToCounts(troop, -remove, false, -fromWounded);
            return remove;
        }

        public int GetRecruitCost(string troopId)
        {
            var troop = Find(troopId);
            var model = Campaign.Current?.Models?.PartyWageModel;
            if (troop == null || model == null || Hero.MainHero == null)
            {
                return 0;
            }

            return Math.Max(0, model.GetTroopRecruitmentCost(troop, Hero.MainHero, false).RoundedResultNumber);
        }

        public string? CurrentTownId
        {
            get
            {
                var settlement = Campaign.Current == null ? null : MobileParty.MainParty?.CurrentSettlement;
                return settlement != null && settlement.IsTown ? settlement.StringId : null;
            }
        }

        public TownInfo? GetTown(string townId)
        {
            if (Campaign.Current == null || string.IsNullOrEmpty(townId))
            {
                return null;
            }

            var settlement = Settlement.Find(townId);
            var town = settlement?.IsTown == true ? settlement.Town : null;
            if (town == null)
            {
                return null;
            }

            var leader = town.OwnerClan?.Leader;
            var relation = leader == null || Hero.MainHero == null ? 0 : Hero.MainHero.GetRelation(leader);
            return new TownInfo(settlement!.StringId, settlement.Name?.ToString() ?? settlement.StringId, town.Culture?.StringId, town.Prosperity, relation, leader?.Name?.ToString());
        }

        private static TroopRoster? Roster => Campaign.Current == null ? null : MobileParty.MainParty?.MemberRoster;

        private static CharacterObject? Find(string troopId)
        {
            if (Campaign.Current == null || string.IsNullOrEmpty(troopId))
            {
                return null;
            }

            var troop = CharacterObject.Find(troopId);
            return troop == null || troop.IsHero ? null : troop;
        }
    }
}
