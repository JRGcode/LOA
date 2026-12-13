using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.State;

namespace LOA.Systems.Events
{
    /// <summary>Which places a hero has seen, kept as story flags so no new save data is needed.</summary>
    public static class LocationVisits
    {
        public static string Flag(string locationId, string heroId)
        {
            var key = new string($"seen_{locationId.Split(':').Last()}_{heroId}".ToLowerInvariant()
                .Select(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ? c : '_').ToArray());
            return "loa:" + (key.Length > 70 ? key.Substring(key.Length - 70) : key);
        }

        /// <summary>The first location in this settlement the hero hasn't seen and can learn from now, or null.</summary>
        public static LocationTemplate? Next(IEnumerable<LocationTemplate> locations, string settlementId, string heroId,
            FlagStore flags, double now, bool leveledTraits) =>
            locations.FirstOrDefault(l => l.SettlementId == settlementId && (leveledTraits || !l.IsLeveledTrait)
                && !flags.Has(Flag(l.Id, heroId), now));
    }

    /// <summary>
    /// In a location's acknowledgement event: gives the trait XP and marks the place seen for this hero.
    /// &lt;Effect type="claim_location"/&gt;
    /// </summary>
    [LoaEffect("claim_location")]
    public sealed class ClaimLocationEffect : IEffect, IDescribedScript
    {
        public ClaimLocationEffect(ScriptArgs args)
        {
        }

        public EffectResult Apply(ScriptContext context)
        {
            var location = context.Location;
            if (location == null || context.Flags == null || context.World.MainHeroId is not string hero)
            {
                return EffectResult.Skipped("no location is being visited");
            }

            var flag = LocationVisits.Flag(location.Id, hero);
            if (context.Flags.Has(flag, context.Clock.Now))
            {
                return EffectResult.Skipped("already visited");
            }

            if (location.IsLeveledTrait)
            {
                context.LeveledTraits?.AwardXp(location.Trait, location.Xp);
            }
            else
            {
                context.Heroes?.AddPlayerTraitXp(location.Trait, location.Xp);
            }

            context.Flags.Set(flag, context.Clock.Now);
            return EffectResult.Done($"visited {location.Id}");
        }

        public ScriptLine? Describe(ScriptContext context)
        {
            if (context.Location is not { } location)
            {
                return null;
            }

            var trait = location.IsLeveledTrait ? context.LeveledTraits?.Find(location.Trait)?.Name ?? location.Trait : "@trait:" + location.Trait;
            return new ScriptLine("{=loa_fx_leveled_trait_xp}{TRAIT} XP {VALUE}", true, ("TRAIT", trait),
                ("VALUE", "+" + location.Xp.ToString(CultureInfo.InvariantCulture)));
        }
    }
}
