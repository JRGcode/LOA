using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Systems.Camp;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for the camp's upgrades and purpose (C05), attachments and officers (U01). Plain English, as console output is developer
    /// tooling. Pattern as in LoaProvisionCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaCampCommands
    {
        private const string SystemName = "Camp";

        /// <summary>loa.camp_state prints every upgrade's tier, the build under way, the purpose and the camp's bonuses.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("camp_state", "loa")]
        public static string CampState(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var camp = LoaServices.Camp;
            var text = new StringBuilder($"Camp applies: {CampUpgradeMenu.Applies()} (switch {LoaServices.Settings.CampEnabled})");
            foreach (var upgrade in camp.Upgrades)
            {
                text.Append('\n').Append($"  {upgrade.Id}: tier {camp.TierOf(upgrade.Id)} of {upgrade.Tiers.Count}");
            }

            var build = camp.State.Build;
            text.Append('\n').Append(build == null
                ? "Building: nothing"
                : build.IsAttachment
                    ? $"Building: attachment {build.AttachmentId} at {build.UpgradeId}, {build.DaysLeft} day(s) left, {build.GoldPaid} gold paid"
                    : $"Building: {build.UpgradeId} tier {build.Tier}, {build.DaysLeft} day(s) left, {build.GoldPaid} gold paid");
            var built = camp.Attachments.Where(a => camp.IsAttachmentBuilt(a.Id)).ToList();
            text.Append('\n').Append($"Attachments built: {built.Count}");
            foreach (var a in built)
            {
                text.Append('\n').Append($"  {a.Id} at {a.UpgradeId}{(camp.IsAttachmentActive(a) ? string.Empty : " (idle: wrong purpose)")}");
            }

            text.Append('\n').Append($"Officers: {camp.State.Officers.Count} (switch {LoaServices.Settings.OfficersEnabled}, applies {camp.OfficersApply})");
            foreach (var o in camp.State.Officers)
            {
                text.Append('\n').Append($"  {o.Key}: {o.Value}");
            }

            text.Append('\n').Append($"Purpose: {camp.State.PurposeId ?? "none"}"
                + $", next change costs {camp.PurposeCost} gold"
                + $", cooldown {camp.PurposeCooldownLeft.ToString("0.#", CultureInfo.InvariantCulture)} of {camp.PurposeCooldownDays.ToString("0.#", CultureInfo.InvariantCulture)} day(s)");

            var bonuses = LoaServices.Modifiers.GetActive().Where(m => m.SourceId.StartsWith(CampService.SourcePrefix, System.StringComparison.Ordinal)).ToList();
            text.Append('\n').Append($"Camp bonuses: {bonuses.Count}");
            foreach (var m in bonuses)
            {
                text.Append('\n').Append($"  {m.Stat}: {m.SourceName} {m.Value:+0.##;-0.##;0} {m.Kind}");
            }

            return text.ToString();
        });

        /// <summary>loa.finish_build finishes the build under way now.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("finish_build", "loa")]
        public static string FinishBuild(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var result = LoaServices.Camp.FinishNow();
            return result == null ? "Nothing is being built." : $"Finished {result.Id} tier {result.Tier}.";
        });

        /// <summary>loa.set_upgrade &lt;id&gt; &lt;tier&gt; sets an upgrade's tier, 0 to take it down.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("set_upgrade", "loa")]
        public static string SetUpgrade(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 2 || !int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var tier) || tier < 0)
            {
                return "Usage: loa.set_upgrade <upgrade id> <tier>, for example loa.set_upgrade loa:war_chest 2. Tier 0 takes it down.";
            }

            var result = LoaServices.Camp.SetTier(args[0], tier);
            return result.Ok
                ? $"{result.Id} is now tier {result.Tier}."
                : $"No camp upgrade {args[0]}. Known: {string.Join(", ", LoaServices.Camp.Upgrades.Select(u => u.Id))}.";
        });

        /// <summary>loa.officers lists every post: open or closed, its holder and their aptitude, and who could hold it.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("officers", "loa")]
        public static string Officers(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var camp = LoaServices.Camp;
            var heroes = camp.Heroes;
            var text = new StringBuilder($"Officers switch {LoaServices.Settings.OfficersEnabled}, applies {camp.OfficersApply}. Posts: {camp.Officers.Count}");
            foreach (var post in camp.Officers)
            {
                var holder = camp.OfficerOf(post.Id);
                var state = camp.IsPostOpen(post) ? "open" : camp.IsPostAvailable(post) ? "closed (opener idle)" : "closed";
                text.Append('\n').Append($"{post.Id} [{state}]: ");
                text.Append(holder == null ? "empty" : $"{heroes?.NameOf(holder) ?? holder} ({holder}), aptitude {camp.Aptitude(post, holder).Total}");
                var candidates = camp.Candidates(post);
                if (candidates.Count > 0)
                {
                    text.Append('\n').Append("  could serve: ").Append(string.Join(", ",
                        candidates.Select(c => $"{heroes?.NameOf(c.HeroId) ?? c.HeroId} ({c.HeroId}) {c.Aptitude.Total} {c.Aptitude.Step}")));
                }
            }

            return text.ToString();
        });

        /// <summary>loa.officer_train [days] gives the officers their XP for that many days now.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("officer_train", "loa")]
        public static string OfficerTrain(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var days = 1;
            if (args != null && args.Count > 0 && (!int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out days) || days < 1 || days > 365))
            {
                return "Usage: loa.officer_train [days], 1 to 365.";
            }

            var camp = LoaServices.Camp;
            var heroes = camp.Heroes;
            if (!CampUpgradeMenu.Applies() || heroes == null || !camp.OfficersApply)
            {
                return "Officers don't learn now: the camp or the Camp officers switch is off, or the company has landed.";
            }

            var before = camp.State.Officers.ToDictionary(o => o.Value, o => camp.FindOfficer(o.Key) is LOA.Services.Content.CampOfficerTemplate post
                ? camp.Lessons(post).ToDictionary(l => l.Key, l => heroes.SkillOf(o.Value, l.Key))
                : new Dictionary<string, int>());
            var given = camp.TrainOfficers(days);
            camp.ApplyModifiers();
            var text = new StringBuilder($"{days} day(s) of officer training: {given.Count} lesson(s)");
            foreach (var t in given)
            {
                text.Append('\n').Append($"  {t.PostId}: {heroes.NameOf(t.HeroId)} {t.SkillId} +{t.Xp} XP before focus, level {before[t.HeroId][t.SkillId]} -> {heroes.SkillOf(t.HeroId, t.SkillId)}");
            }

            return text.ToString();
        });

        /// <summary>loa.assign_officer &lt;post&gt; &lt;hero id or name&gt; puts a hero in a post.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("assign_officer", "loa")]
        public static string AssignOfficer(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 2)
            {
                return "Usage: loa.assign_officer <post id> <hero id or name>, for example loa.assign_officer loa:physician Ira. loa.officers lists both.";
            }

            var camp = LoaServices.Camp;
            var hero = FindHero(camp, string.Join(" ", args.Skip(1)));
            if (hero == null)
            {
                return $"No hero in your party matches {string.Join(" ", args.Skip(1))}.";
            }

            var result = camp.AssignOfficer(args[0], hero);
            return result.Ok ? $"{camp.Heroes?.NameOf(hero) ?? hero} now holds {args[0]}." : $"Can't: {result.Failure}.";
        });

        /// <summary>loa.remove_officer &lt;post&gt; empties a post.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("remove_officer", "loa")]
        public static string RemoveOfficer(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.remove_officer <post id>";
            }

            var result = LoaServices.Camp.RemoveOfficer(args[0]);
            return result.Ok ? $"{args[0]} is empty." : $"Can't: {result.Failure}.";
        });

        /// <summary>loa.build_attachment &lt;id&gt; starts building an attachment, paying as the camp screen does.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("build_attachment", "loa")]
        public static string BuildAttachment(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.build_attachment <attachment id>. " + KnownAttachments();
            }

            var result = LoaServices.Camp.StartAttachment(args[0]);
            return result.Ok
                ? $"Building {args[0]} for {result.Gold} gold. loa.finish_build finishes it now."
                : $"Can't: {result.Failure}. " + (result.Failure == CampFailure.NotFound ? KnownAttachments() : string.Empty);
        });

        /// <summary>loa.take_down_attachment &lt;id&gt; takes down a built attachment for half its price back.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("take_down_attachment", "loa")]
        public static string TakeDownAttachment(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.take_down_attachment <attachment id>";
            }

            var result = LoaServices.Camp.TakeDownAttachment(args[0]);
            return result.Ok ? $"Took down {args[0]}; {result.Gold} gold back." : $"Can't: {result.Failure}.";
        });

        /// <summary>loa.set_attachment &lt;id&gt; [0|1] builds or removes an attachment at no cost.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("set_attachment", "loa")]
        public static string SetAttachment(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1 || (args.Count > 1 && args[1] != "0" && args[1] != "1"))
            {
                return "Usage: loa.set_attachment <attachment id> [0|1]. 1, the default, builds it free; 0 removes it. " + KnownAttachments();
            }

            var built = args.Count < 2 || args[1] == "1";
            var result = LoaServices.Camp.SetAttachment(args[0], built);
            return result.Ok ? $"{args[0]} is {(built ? "built" : "gone")}." : $"Can't: {result.Failure}. " + KnownAttachments();
        });

        private static string KnownAttachments() =>
            $"Known: {string.Join(", ", LoaServices.Camp.Attachments.Select(a => a.Id))}.";

        /// <summary>A hero in the party by id, or by name ignoring case.</summary>
        private static string? FindHero(CampService camp, string key)
        {
            var heroes = camp.Heroes;
            if (heroes == null)
            {
                return null;
            }

            var ids = heroes.HeroIds();
            return ids.FirstOrDefault(id => id == key)
                ?? ids.FirstOrDefault(id => string.Equals(heroes.NameOf(id), key, System.StringComparison.CurrentCultureIgnoreCase));
        }

        /// <summary>loa.reset_purpose_cooldown lets the purpose change at once.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("reset_purpose_cooldown", "loa")]
        public static string ResetPurposeCooldown(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            LoaServices.Camp.ResetPurposeCooldown();
            return "The purpose can change now.";
        });
    }
}
