using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Scripting;
using LOA.Systems.Traits;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for trait bonuses (C23). Plain English, as console output is developer tooling. Pattern as in
    /// LoaEventCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaTraitCommands
    {
        private const string SystemName = TraitsBehavior.SystemName;

        /// <summary>loa.traits lists the player's trait levels and the trait bonuses in effect, re-applying them first.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("traits", "loa")]
        public static string Traits(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var count = TraitsBehavior.Reapply();
            var service = LoaServices.TraitBonusesOrNull;
            if (count < 0 || service == null)
            {
                return "No content is loaded. Run loa.reload.";
            }

            var enabled = LoaServices.Settings.TraitBonusesEnabled;
            var text = new StringBuilder($"Trait bonuses {(enabled ? "on" : "off")}, {count} modifier(s) in effect.");
            foreach (var trait in TraitNames.All)
            {
                var level = CampaignHeroes.PlayerTraitLevel(trait);
                var name = CampaignHeroes.TraitLevelName(trait, level);
                text.Append($"\n  {trait}: {ScriptLine.Signed(level)}{(name.Length > 0 ? $" ({name})" : string.Empty)}");
            }

            if (enabled)
            {
                foreach (var bonus in service.Active())
                {
                    text.Append($"\n  {bonus.SourceName} ({bonus.TemplateId}):");
                    foreach (var m in bonus.Modifiers)
                    {
                        text.Append($" {m.Stat} {m.Value.ToString("0.###", CultureInfo.InvariantCulture)} {m.Kind.ToString().ToLowerInvariant()};");
                    }
                }
            }

            var leveled = LoaServices.LeveledTraitsOrNull;
            if (leveled != null)
            {
                foreach (var progress in leveled.Progress)
                {
                    if (!leveled.Owns(progress.Template.Id))
                    {
                        text.Append($"\n  {progress.Template.Id}: not owned (loa.trait_xp gives it).");
                        continue;
                    }

                    var target = progress.Next == null ? "maximum rank" : $"{progress.Xp}/{progress.Next.Xp} XP";
                    text.Append($"\n  {progress.Template.Id}: rank {progress.Level}, {target}, {progress.Contracts}/{progress.Template.ContractsPerAward} qualifying contracts.");
                }
            }

            return text.ToString();
        });

        [CommandLineFunctionality.CommandLineArgumentFunction("trait_xp", "loa")]
        public static string LeveledTraitXp(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count != 2 || !int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var xp) || xp <= 0)
            {
                return "Usage: loa.trait_xp <leveled trait id> <positive XP>.";
            }

            var service = LoaServices.LeveledTraitsOrNull;
            if (service?.Find(args[0]) == null)
            {
                return $"Unknown leveled trait {args[0]}.";
            }

            var gained = service.AwardXp(args[0], xp);
            return gained > 0 ? $"{args[0]} +{gained} XP, rank {service.LevelOf(args[0])}."
                : "No XP awarded. Check the Trait bonuses setting.";
        });

        /// <summary>loa.set_trait &lt;trait&gt; &lt;level&gt; sets the player's level in a trait and re-applies the bonuses.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("set_trait", "loa")]
        public static string SetTrait(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 2 || !TraitNames.IsKnown(args[0].ToLowerInvariant())
                || !int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var level))
            {
                return $"Usage: loa.set_trait <{string.Join("|", TraitNames.All)}> <-2 to 2>.";
            }

            var trait = args[0].ToLowerInvariant();
            if (!CampaignHeroes.SetPlayerTraitLevel(trait, level))
            {
                return "Could not set the trait.";
            }

            var now = CampaignHeroes.PlayerTraitLevel(trait);
            var count = TraitsBehavior.Reapply();
            return $"{trait} is now {ScriptLine.Signed(now)}. {count} trait modifier(s) in effect.";
        });
    }
}
