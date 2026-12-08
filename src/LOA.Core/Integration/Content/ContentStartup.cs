using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Content;

namespace LOA.Integration.Content
{
    /// <summary>
    /// Loads every content pack from the game's modules into LoaServices.Content, and logs the result.
    /// Runs at campaign start and from loa.reload. Holds no state: the loaded set lives in LoaServices.
    /// </summary>
    internal static class ContentStartup
    {
        private const string SystemName = "Content";

        /// <param name="checkTroops">
        /// Check band troop ids against the game. False at campaign start (OnGameStart), where the game hasn't
        /// loaded its troops yet; <see cref="CheckBandTroops"/> runs at session launch instead.
        /// </param>
        public static ContentSet Reload(bool checkTroops = true)
        {
            // Other mods may add condition and effect types; register them before any XML names them.
            foreach (var assembly in GameModules.AssembliesReferencingLoa())
            {
                foreach (var problem in LoaServices.ScriptTypes.RegisterAssembly(assembly))
                {
                    LoaLog.Warn(SystemName, problem);
                }
            }

            var includeOthers = LoaServices.Settings.LoadContentPacks;
            var sources = PackSource.Select(GameModules.PackSources(), includeOthers);
            var disabled = LoaServices.Settings.CalradiaContent ? new string[0] : new[] { SettingFilter.Calradia };
            var set = new ContentLoader(LoaServices.ScriptTypes, checkTroops ? new CampaignTroops() : null).Load(sources, disabled);
            if (checkTroops)
            {
                // loa.reload in a campaign: the game has its troops, so the auto bands come back with the rest.
                AddAutoBands(set);
            }

            LoaServices.UseContent(set);
            Log(set, includeOthers);
            return set;
        }

        /// <summary>Drops loaded bands whose troop the game doesn't have, and logs each one. Runs at session launch.</summary>
        public static void CheckBandTroops()
        {
            var set = LoaServices.Content;
            if (set == null)
            {
                return;
            }

            var skipped = new List<string>();
            var issues = ContentLoader.DropMissingTroops(set, new CampaignTroops(), skipped);
            foreach (var issue in issues)
            {
                LoaLog.Error(SystemName, issue.ToString());
            }

            if (skipped.Count > 0)
            {
                LoaLog.Info(SystemName, $"Skipped {skipped.Count} optional band(s) whose troops this game doesn't have (a DLC or mod that isn't loaded): {string.Join(", ", skipped)}");
            }

            // Bandit bands the auto bands add join the bandit troop list, so the services take the set again.
            if (AddAutoBands(set) > 0)
            {
                LoaServices.UseContent(set);
            }

            LoaLog.Info(SystemName, $"Checked band troops: {set.Bands.Count} band(s) usable, {issues.Count} dropped or not checked");
        }

        /// <summary>
        /// Runs the &lt;AutoBands&gt; rules over the game's troops, so troops no &lt;Band&gt; names (an overhaul's) get one,
        /// and logs what they did. Needs the campaign's troops: before they load it adds nothing. Returns how many it added.
        /// </summary>
        private static int AddAutoBands(ContentSet set)
        {
            var before = set.Issues.Count;
            var added = AutoBands.Apply(set, new CampaignTroops());
            foreach (var issue in set.Issues.Skip(before))
            {
                LoaLog.Warn(SystemName, issue.ToString());
            }

            if (added > 0)
            {
                LoaLog.Info(SystemName, $"Auto bands: added {added} band(s) for troops no <Band> names");
            }

            return added;
        }

        /// <summary>One line for the console and the log.</summary>
        public static string Summary(ContentSet set) =>
            $"Loaded {set.Packs.Count} pack(s) ({string.Join(", ", set.Packs.Select(p => p.Id))}): "
            + $"{set.ScriptedConditions.Count} scripted condition(s), {set.ScriptedEffects.Count} scripted effect(s), "
            + $"{set.Bands.Count} band(s), {set.Overrides.Count} override(s), {set.ErrorCount} error(s), {set.WarningCount} warning(s).";

        private static void Log(ContentSet set, bool includeOthers)
        {
            if (!includeOthers)
            {
                LoaLog.Info(SystemName, "Content packs from other modules are switched off in the settings; loading LOA's own content only");
            }

            foreach (var pack in set.Packs)
            {
                LoaLog.Info(SystemName, $"Pack {pack.Id} (module {pack.Source.ModuleId}, API {pack.ApiVersion}): {pack.FileCount} file(s), {pack.DefinitionCount} definition(s)");
            }

            if (set.DisabledSettings.Count > 0)
            {
                var by = set.Packs.Where(p => p.DisabledSettings.Count > 0).Select(p => $"{p.Id} ({string.Join(", ", p.DisabledSettings)})").ToList();
                LoaLog.Info(SystemName, $"Settings switched off: {string.Join(", ", set.DisabledSettings)}"
                    + (by.Count > 0 ? $", by pack {string.Join("; ", by)}" : string.Empty)
                    + (LoaServices.Settings.CalradiaContent ? string.Empty : ", and Calradia content is off in the settings")
                    + $". Dropped {set.SettingDrops.Count} definition(s) written for them or needing them: {string.Join(", ", set.SettingDrops)}");
            }

            foreach (var line in set.Overrides)
            {
                LoaLog.Info(SystemName, "Override: " + line);
            }

            foreach (var issue in set.Issues)
            {
                if (issue.IsWarning)
                {
                    LoaLog.Warn(SystemName, issue.ToString());
                }
                else
                {
                    LoaLog.Error(SystemName, issue.ToString());
                }
            }

            LoaLog.Info(SystemName, Summary(set));
        }
    }
}
