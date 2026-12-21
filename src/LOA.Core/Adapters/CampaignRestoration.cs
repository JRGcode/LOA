using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using LOA.Services;
using LOA.Systems.Restoration;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace LOA.Adapters
{
    /// <summary>
    /// The kingdoms, clans and towns behind the culture restorations (batch 6). Checked against refs/1.5.7:
    /// <list type="bullet">
    /// <item>Settlement.All, Culture (set from the map's XML and never changed by a capture), IsTown, IsCastle,
    /// OwnerClan and MapFaction; Kingdom.All, Culture and IsEliminated.</item>
    /// <item>Clan.All, Culture, IsEliminated, IsBanditFaction, IsMinorFaction, IsNoble, Leader, Tier, Renown, Kingdom
    /// and IsAtWarWith; Kingdom.RulingClan.</item>
    /// <item>DeclareWarAction.ApplyByDefault and MakePeaceAction.Apply.</item>
    /// <item>KingdomManager.CreateKingdom(name, informalName, culture, founderClan, initialPolicies), which takes the
    /// founder out of its old kingdom (ChangeKingdomAction.ApplyByCreateKingdom, keeping its fiefs) and carries its
    /// wars over, called as CampaignRealm does with the culture's DefaultPolicyList.</item>
    /// <item>ChangeOwnerOfSettlementAction.ApplyByGift and ChangeRelationAction.ApplyPlayerRelation.</item>
    /// <item>MBObjectManager.GetObject&lt;CultureObject&gt; and FactionHelper.GetAdjectiveForFactionCulture.</item>
    /// </list>
    /// Nothing here throws into the game.
    /// </summary>
    internal sealed class CampaignRestoration : IRestorationWorld
    {
        private const string SystemName = RestorationService.SystemName;

        public bool HasGame => Campaign.Current != null && Clan.PlayerClan != null;

        public bool CultureExists(string culture) => Culture(culture) != null;

        public int KingdomsOfCulture(string culture) =>
            HasGame ? Kingdom.All.Count(k => !k.IsEliminated && k.Culture?.StringId == culture) : 0;

        public int PlayerFiefsOfCulture(string culture) =>
            HasGame ? Fiefs(culture).Count(s => s.OwnerClan == Clan.PlayerClan) : 0;

        public IReadOnlyList<CultureHolder> Holders(string culture)
        {
            var list = new List<CultureHolder>();
            if (!HasGame)
            {
                return list;
            }

            var player = Clan.PlayerClan.MapFaction;
            foreach (var group in Fiefs(culture).Where(s => s.MapFaction != null && s.MapFaction != player).GroupBy(s => s.MapFaction))
            {
                var faction = group.Key;
                list.Add(new CultureHolder(faction.StringId, faction.Name?.ToString() ?? faction.StringId, group.Count(), faction.IsAtWarWith(player)));
            }

            return list;
        }

        public RestorerClan? Restorer(string culture)
        {
            var clan = HasGame ? FindRestorer(culture) : null;
            return clan == null ? null : new RestorerClan(clan.StringId, clan.Name?.ToString() ?? clan.StringId);
        }

        public bool DeclareWar(string factionId, out string reason)
        {
            try
            {
                var faction = Faction(factionId);
                var player = Clan.PlayerClan?.MapFaction;
                if (faction == null || player == null)
                {
                    reason = $"no faction {factionId}";
                    return false;
                }

                if (!faction.IsAtWarWith(player))
                {
                    DeclareWarAction.ApplyByDefault(player, faction);
                }

                reason = string.Empty;
                return faction.IsAtWarWith(player);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Could not declare war on {factionId}", ex);
                reason = ex.Message;
                return false;
            }
        }

        public bool Restore(string culture, string restorerId, string realmName, IReadOnlyCollection<string> enemies, int relation,
            out string kingdomName, out int fiefsGiven, out string reason)
        {
            kingdomName = string.Empty;
            fiefsGiven = 0;
            try
            {
                var cultureObject = Culture(culture);
                var clan = Clan.All.FirstOrDefault(c => c.StringId == restorerId);
                var manager = Campaign.Current?.KingdomManager;
                if (cultureObject == null || clan == null || manager == null || clan.Leader == null)
                {
                    reason = "the culture, the clan or the campaign is missing";
                    return false;
                }

                var name = new TextObject(realmName);
#if GAME_1_4
                manager.CreateKingdom(name, name, cultureObject, clan, cultureObject.DefaultPolicyList);
                var kingdom = clan.Kingdom;
#else
                var kingdom = manager.CreateKingdom(name, name, cultureObject, clan, cultureObject.DefaultPolicyList);
#endif
                if (kingdom == null)
                {
                    reason = "the game did not create the kingdom";
                    return false;
                }

                kingdomName = kingdom.Name?.ToString() ?? name.ToString();
                LoaLog.Info(SystemName, $"Created {kingdom.StringId} ({kingdomName}) for {clan.StringId}");

                foreach (var settlement in Fiefs(culture).Where(s => s.OwnerClan == Clan.PlayerClan).ToList())
                {
                    ChangeOwnerOfSettlementAction.ApplyByGift(settlement, clan.Leader);
                    fiefsGiven++;
                    LoaLog.Info(SystemName, $"Gave {settlement.StringId} to {clan.Leader.StringId}");
                }

                var player = Clan.PlayerClan.MapFaction;
                if (kingdom.IsAtWarWith(player))
                {
                    MakePeaceAction.Apply(kingdom, player);
                }

                foreach (var id in enemies)
                {
                    var enemy = Faction(id);
                    if (enemy != null && enemy != kingdom && !enemy.IsEliminated && !kingdom.IsAtWarWith(enemy))
                    {
                        DeclareWarAction.ApplyByDefault(kingdom, enemy);
                    }
                }

                if (relation != 0 && clan.Leader != Hero.MainHero)
                {
                    ChangeRelationAction.ApplyPlayerRelation(clan.Leader, relation);
                }

                reason = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Could not restore the {culture} realm", ex);
                reason = ex.Message;
                return false;
            }
        }

        /// <summary>The culture's adjective, such as "Battanian", for script lines; the id when there is none.</summary>
        public static string Adjective(string culture)
        {
            try
            {
                var cultureObject = Culture(culture);
                return cultureObject == null ? culture : FactionHelper.GetAdjectiveForFactionCulture(cultureObject).ToString();
            }
            catch (Exception)
            {
                return culture;
            }
        }

        private static CultureObject? Culture(string culture) =>
            MBObjectManager.Instance?.GetObject<CultureObject>(culture);

        private static IEnumerable<Settlement> Fiefs(string culture) =>
            Settlement.All.Where(s => (s.IsTown || s.IsCastle) && s.Culture?.StringId == culture);

        private static IFaction? Faction(string id) =>
            (IFaction?)Kingdom.All.FirstOrDefault(k => k.StringId == id) ?? Clan.All.FirstOrDefault(c => c.StringId == id);

        /// <summary>
        /// The worthiest noble clan of the culture: not the player's, not bandits or a minor faction, with a living free
        /// leader, and not ruling a kingdom of its own. Highest tier first, then renown.
        /// </summary>
        private static Clan? FindRestorer(string culture) =>
            Clan.All
                .Where(c => c != Clan.PlayerClan && !c.IsEliminated && !c.IsBanditFaction && !c.IsMinorFaction && c.IsNoble
                    && c.Culture?.StringId == culture
                    && c.Leader != null && c.Leader.IsAlive && !c.Leader.IsPrisoner
                    && !(c.Kingdom != null && c.Kingdom.RulingClan == c))
                .OrderByDescending(c => c.Tier)
                .ThenByDescending(c => c.Renown)
                .FirstOrDefault();
    }
}
