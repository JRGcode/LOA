using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Adapters;
using LOA.Services;
using LOA.Systems.Intrigue;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for secrets, favours and dialogues (C21, C22). Plain English, as console output is developer
    /// tooling. Heroes are given by string id (as loa.intrigue prints them) or by name. Pattern as in
    /// LoaEventCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaIntrigueCommands
    {
        private const string SystemName = IntrigueService.SystemName;

        /// <summary>loa.intrigue lists the known secrets and the favours owed, with how long leverage still rests.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("intrigue", "loa")]
        public static string Intrigue(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var intrigue = LoaServices.Intrigue;
            var state = intrigue.State;
            var secrets = state.Secrets.Values.Where(s => s.SecretId != null && s.Known).ToList();
            var text = new StringBuilder($"Intrigue {(intrigue.IsEnabled ? "on" : "off")}.");
            text.Append($"\nKnown secrets: {secrets.Count} (of {state.Secrets.Count} heroes seeded)");
            foreach (var secret in secrets)
            {
                text.Append($"\n  {Name(secret.HeroId)} ({secret.HeroId}): {secret.SecretId}{(secret.Used ? ", used" : string.Empty)}");
            }

            var favours = state.Favours.Values.Where(f => !intrigue.IsExpired(f)).ToList();
            text.Append($"\nFavours owed: {favours.Count}");
            foreach (var favour in favours)
            {
                var rest = intrigue.RestDays(favour);
                var timing = favour.Strong ? (rest > 0 ? $", resting {rest}d" : string.Empty) : $", expires in {intrigue.DaysUntilExpiry(favour)}d";
                text.Append($"\n  {Name(favour.HeroId)} ({favour.HeroId}): {(favour.Strong ? "strong (leverage)" : "weak")}{timing}");
            }

            return text.ToString();
        });

        /// <summary>loa.give_favour &lt;hero&gt; [strong] has the hero owe the player a favour.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("give_favour", "loa")]
        public static string GiveFavour(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.give_favour <hero id or name> [major]. A favour is minor unless major (or the older word strong) is given.";
            }

            var strong = args.Count > 1 && (string.Equals(args[args.Count - 1], "major", StringComparison.OrdinalIgnoreCase)
                || string.Equals(args[args.Count - 1], "strong", StringComparison.OrdinalIgnoreCase));
            var hero = FindHero(strong ? args.Take(args.Count - 1) : args);
            if (hero == null || hero == Hero.MainHero)
            {
                return "No such living hero.";
            }

            LoaServices.Intrigue.AddFavour(hero.StringId, strong);
            return $"{hero.Name} owes you a {(strong ? "major" : "minor")} favour.";
        });

        /// <summary>loa.quest_favour &lt;hero&gt; runs the rule for a quest done for the hero, as if one had just succeeded.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("quest_favour", "loa")]
        public static string QuestFavour(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var hero = args == null || args.Count < 1 ? null : FindHero(args);
            if (hero == null)
            {
                return "Usage: loa.quest_favour <hero id or name>, a living lord or notable.";
            }

            return LoaServices.Intrigue.QuestDone(hero.StringId)
                ? $"{hero.Name} owes you a favour for the quest."
                : $"No favour: intrigue is off, {hero.Name} is not a lord or notable, or already owes you one.";
        });

        /// <summary>loa.reveal_secret &lt;hero&gt; seeds the hero's secret if needed and reveals it.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("reveal_secret", "loa")]
        public static string RevealSecret(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.reveal_secret <hero id or name>.";
            }

            var hero = FindHero(args);
            if (hero == null)
            {
                return "No such living hero.";
            }

            var intrigue = LoaServices.Intrigue;
            if (intrigue.RevealSecret(hero.StringId, out var reason))
            {
                return $"{hero.Name}'s secret: {intrigue.State.SecretOf(hero.StringId)?.SecretId}.";
            }

            return $"Not revealed: {reason}.";
        });

        /// <summary>loa.play_dialogue &lt;dialogue&gt; &lt;hero&gt; plays a dialogue in the event window once the console closes.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("play_dialogue", "loa")]
        public static string PlayDialogue(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var dialogues = LoaServices.Content?.Dialogues;
            if (args == null || args.Count < 2)
            {
                return "Usage: loa.play_dialogue <dialogue id> <hero id or name>. Dialogues: "
                    + string.Join(", ", dialogues?.Entries.Select(e => e.Value.Id) ?? Enumerable.Empty<string>());
            }

            var dialogue = dialogues?.Find(args[0]);
            if (dialogue == null)
            {
                return $"No dialogue {args[0]}.";
            }

            var hero = FindHero(args.Skip(1));
            if (hero == null || hero == Hero.MainHero)
            {
                return "No such living hero.";
            }

            var behavior = IntrigueBehavior.Current;
            if (behavior == null)
            {
                return "The intrigue behaviour is not running.";
            }

            behavior.Queue(dialogue, hero.StringId);
            return $"{dialogue.Id} with {hero.Name} will play once the map is free. Close the console.";
        });

        private static Hero? FindHero(IEnumerable<string> words)
        {
            var name = string.Join(" ", words).Trim();
            if (name.Length == 0 || Campaign.Current == null)
            {
                return null;
            }

            var byId = CampaignContracts.FindHero(name);
            if (byId != null && byId.IsAlive)
            {
                return byId;
            }

            return Hero.AllAliveHeroes.FirstOrDefault(h => string.Equals(h.Name?.ToString(), name, StringComparison.OrdinalIgnoreCase))
                ?? Hero.AllAliveHeroes.FirstOrDefault(h => h.Name?.ToString().StartsWith(name, StringComparison.OrdinalIgnoreCase) == true);
        }

        private static string Name(string heroId) => CampaignContracts.FindHero(heroId)?.Name?.ToString() ?? heroId;
    }
}
