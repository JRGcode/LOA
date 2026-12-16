using System.Collections.Generic;
using System.Text;
using LOA.Adapters;
using LOA.Services;
using LOA.Systems.Landing;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for landing (C24). Plain English, as console output is developer tooling. Pattern as in
    /// LoaEventCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaLandingCommands
    {
        private const string SystemName = LandingService.SystemName;

        /// <summary>loa.landing shows whether the player's clan is landed, where it stands, and whether it could found or abandon a realm.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("landing", "loa")]
        public static string Landing(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var landing = LoaServices.LandingOrNull;
            if (landing == null)
            {
                return "Landing is not set up. Load a campaign first.";
            }

            var realm = landing.Realm;
            var text = new StringBuilder($"Landing {(landing.Enabled ? "on" : "off")}. The player's clan is {(landing.IsAdventurer ? "an adventurer company" : "landed")}.");
            text.Append($"\n  Standing: {realm.Standing.ToString().ToLowerInvariant()}{(realm.RealmName != null ? $" in {realm.RealmName}" : string.Empty)}");
            text.Append($"\n  Towns and castles: {realm.FiefCount}. Clan tier: {realm.ClanTier}.");
            var found = landing.CanFound();
            var abandon = landing.CanAbandon();
            text.Append($"\n  Found a realm: {(found == LandingBlock.None ? "possible (the decision also asks for its costs and a fief)" : "no, " + LandingService.Explain(found))}");
            text.Append($"\n  Abandon the realm: {(abandon == LandingBlock.None ? "possible" : "no, " + LandingService.Explain(abandon))}");
            return text.ToString();
        });

        /// <summary>loa.found_realm [force] founds a realm now, without the decision's costs. It needs a town or castle unless forced.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("found_realm", "loa")]
        public static string FoundRealm(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var landing = LoaServices.LandingOrNull;
            if (landing == null)
            {
                return "Landing is not set up. Load a campaign first.";
            }

            var force = args != null && args.Count > 0 && args[0] == "force";
            if (!force && landing.Realm.FiefCount == 0)
            {
                return "The clan holds no town or castle. Use loa.give_fief <settlement id> first, or loa.found_realm force.";
            }

            var result = landing.Found();
            return result.Applied ? $"{result.Message}. Close the console to name the realm." : $"Not founded: {result.Message}.";
        });

        /// <summary>loa.abandon_realm gives up the player's realm now, skipping the decision's cooldown.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("abandon_realm", "loa")]
        public static string AbandonRealm(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var landing = LoaServices.LandingOrNull;
            if (landing == null)
            {
                return "Landing is not set up. Load a campaign first.";
            }

            var result = landing.Abandon();
            return result.Applied ? result.Message + "." : $"Not abandoned: {result.Message}.";
        });

        /// <summary>loa.give_fief &lt;settlement id&gt; hands a town or castle to the player, for testing landing without a siege.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("give_fief", "loa")]
        public static string GiveFief(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.give_fief <settlement id>, e.g. loa.give_fief town_S1 or castle_S1.";
            }

            if (!new CampaignRealm().GiveFief(args[0], out var reason))
            {
                return $"Not given: {reason}.";
            }

            var landing = LoaServices.LandingOrNull;
            return $"{args[0]} is the player's. The clan is {(landing?.IsAdventurer == true ? "still an adventurer company" : "landed")} and holds {landing?.Realm.FiefCount ?? 0} town(s) and castle(s).";
        });

        /// <summary>loa.realm_lost offers the realm_lost event as if the clan had lost its last fief.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("realm_lost", "loa")]
        public static string RealmLost(List<string> args) => ConsoleGuard.Run(SystemName, () =>
            LandingBehavior.OfferRealmLost(out var reason)
                ? $"{LandingService.RealmLostEventId} is queued. Close the console."
                : $"Could not queue {LandingService.RealmLostEventId}: {reason}.");

        /// <summary>
        /// loa.vassal_offer sends the vassal offer dilemma now, skipping the tier, contract and Prestige requirements, the
        /// daily roll and the cooldown. The kingdom is picked as in play: the employer first, else one at peace.
        /// </summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("vassal_offer", "loa")]
        public static string VassalOffer(List<string> args) => ConsoleGuard.Run(SystemName, () =>
            LandingBehavior.OfferVassalage(true, out var reason)
                ? $"{VassalOffers.EventId} is queued: {reason}. Close the console."
                : $"Could not queue {VassalOffers.EventId}: {reason}.");
    }
}
