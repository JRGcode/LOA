using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Scripting;
using TaleWorlds.Localization;

namespace LOA.Systems.Rewards
{
    /// <summary>The game's items, as gear rewards see them. Adapters/CampaignRewards is the game's version.</summary>
    public interface IGearWorld
    {
        /// <summary>Items of the slot and tier (1 to 6) a reward can give, in a fixed order.</summary>
        IReadOnlyList<string> GearIds(string slot, int tier);

        /// <summary>The item's name, or null if the game has no such item.</summary>
        string? ItemName(string itemId);

        /// <summary>Puts the item in the player's inventory and says so. False if it can't.</summary>
        bool GiveItem(string itemId, int count);

        /// <summary>Like <see cref="GiveItem(string, int)"/>, with one of the game's item modifiers such as "masterwork_sword".
        /// False if the game has no such item or modifier.</summary>
        bool GiveModifiedItem(string itemId, string modifierId, int count);
    }

    /// <summary>The gear slots content can name, and the roll for one piece.</summary>
    public static class GearSlots
    {
        public const int MaxTier = 6;

        public static readonly IReadOnlyList<string> All = new[]
        {
            "any", "armour", "weapon", "helm", "body", "gloves", "legs", "cape", "one_handed", "two_handed", "polearm",
            "bow", "crossbow", "thrown", "shield", "horse", "harness",
        };

        private static readonly string[] Armour = { "helm", "body", "gloves", "legs", "cape" };
        private static readonly string[] Weapons = { "one_handed", "two_handed", "polearm", "bow", "crossbow", "thrown" };

        /// <summary>Whether an item of the single slot <paramref name="item"/> fits what content asked for.</summary>
        public static bool Fits(string asked, string item) => asked == item || asked == "any"
            || (asked == "armour" && Armour.Contains(item)) || (asked == "weapon" && Weapons.Contains(item));

        /// <summary>One item of the slot between the tiers, skipping those already taken. Null if there is none.</summary>
        public static (string Item, int Tier)? Roll(IGearWorld world, IRandom random, string slot, int min, int max,
            Func<string, bool>? taken = null)
        {
            var found = new List<(string Item, int Tier)>();
            for (var tier = Math.Max(1, min); tier <= Math.Min(MaxTier, max); tier++)
            {
                var t = tier;
                found.AddRange(world.GearIds(slot, t).Where(id => taken == null || !taken(id)).Select(id => (id, t)));
            }

            return found.Count == 0 ? null : found[random.Next(found.Count)];
        }

        // How often each slot comes up, so the many helmets and tunics in the game don't crowd everything else out.
        private static readonly (string Slot, int Weight)[] Odds =
        {
            ("helm", 3), ("body", 3), ("gloves", 2), ("legs", 2), ("cape", 2), ("one_handed", 2), ("two_handed", 1),
            ("polearm", 2), ("bow", 1), ("crossbow", 1), ("shield", 2), ("horse", 2), ("harness", 1),
        };

        /// <summary>One item of the tier from a slot picked by weight, among the slots that have any. Null if none do.</summary>
        public static string? RollAny(IGearWorld world, IRandom random, int tier)
        {
            var stocked = Odds.Select(o => (o.Weight, Items: world.GearIds(o.Slot, tier))).Where(o => o.Items.Count > 0).ToList();
            if (stocked.Count == 0)
            {
                return null;
            }

            var roll = random.Next(stocked.Sum(o => o.Weight));
            var picked = stocked.First(o => (roll -= o.Weight) < 0).Items;
            return picked[random.Next(picked.Count)];
        }

        public static TextObject Name(string slot)
        {
            switch (slot)
            {
                case "armour": return new TextObject("{=loa_gear_slot_armour}armour");
                case "weapon": return new TextObject("{=loa_gear_slot_weapon}weapon");
                case "helm": return new TextObject("{=loa_gear_slot_helm}helmet");
                case "body": return new TextObject("{=loa_gear_slot_body}body armour");
                case "gloves": return new TextObject("{=loa_gear_slot_gloves}gauntlets");
                case "legs": return new TextObject("{=loa_gear_slot_legs}leg armour");
                case "cape": return new TextObject("{=loa_gear_slot_cape}shoulder armour");
                case "one_handed": return new TextObject("{=loa_gear_slot_one_handed}one-handed weapon");
                case "two_handed": return new TextObject("{=loa_gear_slot_two_handed}two-handed weapon");
                case "polearm": return new TextObject("{=loa_gear_slot_polearm}polearm");
                case "bow": return new TextObject("{=loa_gear_slot_bow}bow");
                case "crossbow": return new TextObject("{=loa_gear_slot_crossbow}crossbow");
                case "thrown": return new TextObject("{=loa_gear_slot_thrown}throwing weapon");
                case "shield": return new TextObject("{=loa_gear_slot_shield}shield");
                case "horse": return new TextObject("{=loa_gear_slot_horse}horse");
                case "harness": return new TextObject("{=loa_gear_slot_harness}horse armour");
                default: return new TextObject("{=loa_gear_slot_any}equipment");
            }
        }
    }

    /// <summary>
    /// Puts a random piece of game equipment in the player's inventory.
    /// &lt;Effect type="give_gear" gear="weapon" tier="3"/&gt;
    /// </summary>
    [LoaEffect("give_gear")]
    public sealed class GiveGearEffect : IEffect, IDescribedScript
    {
        private readonly string _slot;
        private readonly int _tier;

        public GiveGearEffect(ScriptArgs args)
        {
            _slot = args.Require("gear");
            if (!GearSlots.All.Contains(_slot))
            {
                args.Error($"gear=\"{_slot}\" must be one of {string.Join(", ", GearSlots.All)}");
            }

            var tier = args.Require("tier");
            if (!int.TryParse(tier, out _tier) || _tier < 1 || _tier > GearSlots.MaxTier)
            {
                args.Error($"tier=\"{tier}\" must be 1 to {GearSlots.MaxTier}");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var world = context.Gear;
            if (world == null || context.Random == null || GearSlots.Roll(world, context.Random, _slot, _tier, _tier) is not { } rolled)
            {
                return EffectResult.Skipped($"there is no tier {_tier} {_slot} to give");
            }

            return world.GiveItem(rolled.Item, 1)
                ? EffectResult.Done($"gave {rolled.Item}")
                : EffectResult.Skipped($"could not give {rolled.Item}");
        }

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_fx_give_gear}Gain a tier {TIER} {GEAR}", true,
            ("TIER", _tier.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("GEAR", GearSlots.Name(_slot).ToString()));
    }

    /// <summary>
    /// Puts a chosen game item in the player's inventory, optionally with one of the game's item modifiers (the ones
    /// behind "Fine", "Legendary", "Rusty" and so on, which change damage, speed, armour and more).
    /// &lt;Effect type="give_item" item="vlandia_sword_1_t2" [modifier="masterwork_sword"] [count="1"]/&gt;
    /// </summary>
    [LoaEffect("give_item")]
    public sealed class GiveItemEffect : IEffect, IDescribedScript
    {
        private readonly string _item;
        private readonly string? _modifier;
        private readonly int _count = 1;

        public GiveItemEffect(ScriptArgs args)
        {
            _item = args.Require("item");
            var modifier = args.Optional("modifier");
            _modifier = string.IsNullOrEmpty(modifier) ? null : modifier;
            var count = args.Optional("count");
            if (!string.IsNullOrEmpty(count) && (!int.TryParse(count, out _count) || _count < 1 || _count > 100))
            {
                args.Error($"count=\"{count}\" must be 1 to 100");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var world = context.Gear;
            var given = world != null && (_modifier == null ? world.GiveItem(_item, _count) : world.GiveModifiedItem(_item, _modifier, _count));
            return given
                ? EffectResult.Done($"gave {_count} {_item} {_modifier}".TrimEnd())
                : EffectResult.Skipped($"could not give {_item} {_modifier}".TrimEnd());
        }

        public ScriptLine? Describe(ScriptContext context)
        {
            var name = context.Gear?.ItemName(_item);
            return name == null ? null : new ScriptLine("{=loa_fx_give_item}Gain {VALUE} {ITEM}", true,
                ("VALUE", _count.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("ITEM", name));
        }
    }
}
