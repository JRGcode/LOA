using System;
using System.Collections.Generic;
using LOA.Services.Content;
using LOA.Systems.Bands;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;

namespace LOA.Adapters
{
    /// <summary>
    /// The game behind the band logic. Checked against refs/1.5.7:
    /// CharacterObject.cs (Find through MBObjectManager, Tier, Culture, Name), BasicCharacterObject.IsHero,
    /// TaleWorlds.Core CharacterCode.CreateFrom and ImageIdentifiers/CharacterImageIdentifier,
    /// Roster/TroopRoster.cs (FindIndexOfTroop, GetElementNumber includes wounded, GetElementWoundedNumber,
    /// AddToCounts(character, count, insertAtFront, woundedCount): a negative count with a negative wounded
    /// count removes that many men, that many of them wounded), Party/MobileParty.cs (MainParty, MemberRoster)
    /// ComponentInterfaces/PartyWageModel.cs (GetTroopRecruitmentCost), CharacterObject.IsMounted, and
    /// TroopRoster.Count, TotalManCount and GetElementCopyAtIndex (TroopRosterElement.Character, Number).
    /// </summary>
    internal sealed class CampaignTroops : ITroopWorld, ITroopListing
    {
        /// <summary>
        /// Every regular troop for &lt;AutoBands&gt;: CharacterObject.All (Campaign.Current.Characters), leaving out
        /// heroes (IsHero), templates (IsTemplate) and obsolete troops (BasicCharacterObject.IsObsolete). Empty before
        /// the campaign has loaded its troops.
        /// </summary>
        public IEnumerable<ListedTroop> AllTroops()
        {
            if (Campaign.Current == null)
            {
                yield break;
            }

            foreach (var troop in CharacterObject.All)
            {
                if (troop == null || troop.IsHero || troop.IsTemplate || troop.IsObsolete || string.IsNullOrEmpty(troop.StringId))
                {
                    continue;
                }

                yield return new ListedTroop(troop.StringId, troop.Tier, troop.Culture?.StringId, troop.Occupation.ToString());
            }
        }

        // CharacterObject.EncyclopediaLink opens EncyclopediaUnitPageVM, which builds the troop tree.
        // EncyclopediaManager.GoToLink(string), refs/1.5.7.
        internal static void OpenTroopTree(string troopId)
        {
            var troop = Find(troopId);
            if (troop != null)
            {
                Campaign.Current?.EncyclopediaManager?.GoToLink(troop.EncyclopediaLink);
            }
        }

        public bool TroopExists(string troopId) => Find(troopId) != null;

        public TroopInfo? GetTroop(string troopId)
        {
            var troop = Find(troopId);
            return troop == null ? null : new TroopInfo(troop.StringId, troop.Name?.ToString() ?? troop.StringId, troop.Tier, troop.Culture?.StringId, troop.IsMounted, troop.IsRanged);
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

        public int GetPartyXp(string troopId)
        {
            var troop = Find(troopId);
            var roster = Roster;
            return troop == null || roster == null ? 0 : Math.Max(0, roster.GetElementXp(troop));
        }

        public void SetPartyXp(string troopId, int xp)
        {
            var troop = Find(troopId);
            var roster = Roster;
            var index = troop == null || roster == null ? -1 : roster.FindIndexOfTroop(troop);
            if (index >= 0)
            {
                roster!.SetElementXp(index, Math.Max(0, xp));
            }
        }

        public IReadOnlyList<string> UpgradeTargets(string troopId)
        {
            var list = new List<string>();
            var targets = Find(troopId)?.UpgradeTargets;
            if (targets != null)
            {
                foreach (var target in targets)
                {
                    if (target != null && !target.IsHero && !string.IsNullOrEmpty(target.StringId))
                    {
                        list.Add(target.StringId);
                    }
                }
            }

            return list;
        }

        public int GetUpgradeXpCost(string troopId, string targetId)
        {
            var troop = Find(troopId);
            var target = Find(targetId);
            var party = MobileParty.MainParty?.Party;
            var model = Campaign.Current?.Models?.PartyTroopUpgradeModel;
            return troop == null || target == null || party == null || model == null ? 0 : Math.Max(0, model.GetXpCostForUpgrade(party, troop, target));
        }

        public int PartyMenCount => Roster?.TotalManCount ?? 0;

        public IReadOnlyList<KeyValuePair<string, int>> PartyTroops()
        {
            var list = new List<KeyValuePair<string, int>>();
            var roster = Roster;
            if (roster == null)
            {
                return list;
            }

            for (var i = 0; i < roster.Count; i++)
            {
                var element = roster.GetElementCopyAtIndex(i);
                if (element.Character != null && !element.Character.IsHero && element.Number > 0)
                {
                    list.Add(new KeyValuePair<string, int>(element.Character.StringId, element.Number));
                }
            }

            return list;
        }

        /// <summary>The troop's portrait for an inquiry list (PrisonBreakCampaignBehavior builds the same), or null.</summary>
        public static ImageIdentifier? ImageOf(string troopId)
        {
            var troop = Find(troopId);
            return troop == null ? null : new CharacterImageIdentifier(CharacterCode.CreateFrom(troop));
        }

        /// <summary>The troop's character code for a CharacterImageIdentifierVM (the camp screen's portraits), or null.</summary>
        public static CharacterCode? CodeOf(string troopId)
        {
            var troop = Find(troopId);
            return troop == null ? null : CharacterCode.CreateFrom(troop);
        }

        private static TroopRoster? Roster => Campaign.Current == null ? null : MobileParty.MainParty?.MemberRoster;

        internal static bool IsBanditBand(string troopId) => Find(troopId)?.Occupation == Occupation.Bandit;

        internal static bool IsNobleBand(string troopId)
        {
            var troop = Find(troopId);
            if (troop?.Culture?.EliteBasicTroop is not CharacterObject root || root == troop.Culture.BasicTroop)
            {
                return false;
            }

            var visited = new HashSet<CharacterObject>();
            var remaining = new Stack<CharacterObject>();
            remaining.Push(root);
            while (remaining.Count > 0)
            {
                var candidate = remaining.Pop();
                if (candidate == troop)
                {
                    return true;
                }

                if (visited.Add(candidate))
                {
                    foreach (var target in candidate.UpgradeTargets)
                    {
                        remaining.Push(target);
                    }
                }
            }

            return false;
        }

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
