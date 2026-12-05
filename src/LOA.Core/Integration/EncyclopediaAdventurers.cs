using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encyclopedia;
using TaleWorlds.Localization;

namespace LOA.Integration
{
    /// <summary>
    /// Adds an "Adventurers" filter group to the encyclopedia's clan list, so the player can list only adventurer
    /// companies (their own and the NPC ones). The Adventurers concept itself is data: ModuleData/loa_concepts.xml,
    /// loaded by the game through the Concepts XmlNode in SubModule.xml.
    /// Checked against refs/1.5.7: EncyclopediaManager.GetPageOf(Type) (pages are made in
    /// SandBoxSubModule.OnGameInitializationFinished, before OnSessionLaunched), EncyclopediaPage.GetFilterItems (returns
    /// the List that DefaultEncyclopediaClanPage.InitializeFilterItems built), EncyclopediaFilterGroup(List, TextObject),
    /// EncyclopediaFilterItem(TextObject, Predicate&lt;object&gt;) and IsFiltered, which needs every group's predicate to
    /// pass (a group with no active filter passes everything). No Harmony patch and no page override, so another mod's
    /// clan page still works: if its filters are not a list, the filter is skipped with a log line.
    /// </summary>
    internal static class EncyclopediaAdventurers
    {
        private const string SystemName = "NpcAdventurers";

        private static readonly TextObject GroupName = new TextObject("{=loa_encyclopedia_adventurers_group}Adventurers");

        /// <summary>Adds the filter group once per campaign. Safe to call again on every load.</summary>
        public static void AddClanFilter()
        {
            try
            {
                var page = Campaign.Current?.EncyclopediaManager?.GetPageOf(typeof(Clan));
                if (!(page?.GetFilterItems() is List<EncyclopediaFilterGroup> groups))
                {
                    LoaLog.Warn(SystemName, "The encyclopedia's clan page has no filter list LOA can add to; no Adventurers filter");
                    return;
                }

                if (groups.Any(g => g.Name?.ToString() == GroupName.ToString()))
                {
                    return;
                }

                groups.Add(new EncyclopediaFilterGroup(
                    new List<EncyclopediaFilterItem>
                    {
                        new EncyclopediaFilterItem(new TextObject("{=loa_encyclopedia_adventurers_filter}Adventurer companies"), o => o is Clan clan && IsAdventurer(clan)),
                    },
                    GroupName));
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to add the Adventurers filter to the encyclopedia", ex);
            }
        }

        private static bool IsAdventurer(Clan clan)
        {
            try
            {
                return LoaServices.IsReady
                    && (GameClans.IsAdventurer(clan) || LoaServices.NpcAdventurerState.Companies.Any(c => c.ClanId == clan.StringId));
            }
            catch
            {
                return false;
            }
        }
    }
}
