using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;

namespace LOA.Systems.Artifacts
{
    /// <summary>
    /// What a smith charges to make an artifact to order: a base price for each rarity, with every bonus left to
    /// the smith, and an extra price for each bonus the player names. Content sets both on the artifact_craft effect.
    /// </summary>
    public sealed class ArtifactCraftPrices
    {
        public static readonly IReadOnlyList<int> DefaultBase = new[] { 2500, 45000, 110000, 180000 };
        public static readonly IReadOnlyList<int> DefaultBonus = new[] { 750, 6000, 15000, 25000 };

        public ArtifactCraftPrices(IReadOnlyList<int>? basePrices = null, IReadOnlyList<int>? bonusPrices = null)
        {
            Base = basePrices ?? DefaultBase;
            Bonus = bonusPrices ?? DefaultBonus;
            if (Base.Count != ArtifactRarities.All.Count || Bonus.Count != ArtifactRarities.All.Count)
            {
                throw new ArgumentException("craft prices need one value for each rarity");
            }
        }

        public static ArtifactCraftPrices Default { get; } = new ArtifactCraftPrices();

        /// <summary>The price with every bonus left to the smith, by rarity from common to illustrious.</summary>
        public IReadOnlyList<int> Base { get; }

        /// <summary>The extra price for each named bonus, by rarity from common to illustrious.</summary>
        public IReadOnlyList<int> Bonus { get; }

        public int BasePrice(ArtifactRarity rarity) => Base[(int)rarity];

        public int BonusPrice(ArtifactRarity rarity) => Bonus[(int)rarity];

        public int Price(ArtifactRarity rarity, int named) => BasePrice(rarity) + (Math.Max(0, named) * BonusPrice(rarity));

        /// <summary>Reads four whole numbers from 0 up, separated by spaces, one for each rarity.</summary>
        public static IReadOnlyList<int>? Parse(string? text, out string? error)
        {
            error = null;
            if (text == null)
            {
                return null;
            }

            var parts = text.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var values = new List<int>();
            foreach (var part in parts)
            {
                if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
                {
                    error = $"\"{part}\" is not a whole number of denars";
                    return null;
                }

                values.Add(value);
            }

            if (values.Count != ArtifactRarities.All.Count)
            {
                error = $"needs {ArtifactRarities.All.Count} prices, one for each rarity from common to illustrious";
                return null;
            }

            return values;
        }
    }

    /// <summary>How the crafting pages group the artifact types: weapons, armour, things worn or carried, and camp pieces.</summary>
    public static class ArtifactCraftGroups
    {
        public const string Weapons = "weapons";
        public const string Armour = "armour";
        public const string Regalia = "regalia";
        public const string Camp = "camp";

        public static IReadOnlyList<string> All { get; } = new[] { Weapons, Armour, Regalia, Camp };

        public static string Of(string slot)
        {
            switch (slot)
            {
                case ArtifactSlots.Weapon:
                    return Weapons;
                case ArtifactSlots.Helmet:
                case ArtifactSlots.Armour:
                case ArtifactSlots.Shoulders:
                case ArtifactSlots.Arms:
                case ArtifactSlots.Legs:
                    return Armour;
                default:
                    return ArtifactSlots.IsCamp(slot) ? Camp : Regalia;
            }
        }
    }

    public sealed partial class ArtifactService
    {
        /// <summary>The artifact types a smith can make to order: the same ones that turn up as random finds.</summary>
        public IReadOnlyList<ArtifactTypeTemplate> CraftableTypes() =>
            !_enabled || _types == null ? Array.Empty<ArtifactTypeTemplate>()
                : _types.Entries.Select(entry => entry.Value).Where(Findable).OrderBy(type => type.Id, StringComparer.Ordinal).ToList();

        /// <summary>The bonuses an artifact of this type and rarity can carry. A common one can't carry an extra band.</summary>
        public static IReadOnlyList<ArtifactRoll> CraftPool(ArtifactTypeTemplate type, ArtifactRarity rarity) =>
            type.Rolls.Where(r => rarity != ArtifactRarity.Common || r.Stat != StatKeys.RosterCapacity).ToList();

        /// <summary>How many bonuses an artifact of this type and rarity gets: one for each rarity step, as many as its type has.</summary>
        public static int CraftSlots(ArtifactTypeTemplate type, ArtifactRarity rarity) =>
            Math.Min(ArtifactRarities.Rolls(rarity), CraftPool(type, rarity).Count);

        /// <summary>
        /// Makes an artifact to order and gives it to the player, stored. <paramref name="picks"/> holds a stat for
        /// each bonus the player named, or null for one left to the smith, in slot order; named bonuses roll their
        /// size like any other. It charges <see cref="ArtifactCraftPrices.Price"/> and fails, charging nothing, if
        /// the player can't pay, the type can't be made, or a pick isn't one the type can carry.
        /// </summary>
        public ArtifactResult Craft(string typeId, ArtifactRarity rarity, IReadOnlyList<string?> picks, ArtifactCraftPrices prices, string source)
        {
            if (!_enabled)
            {
                return ArtifactResult.Fail(ArtifactFailure.Disabled);
            }

            var type = FindType(typeId);
            if (type == null || !Findable(type))
            {
                return ArtifactResult.Fail(ArtifactFailure.NotFound);
            }

            var pool = CraftPool(type, rarity).ToList();
            var slots = CraftSlots(type, rarity);
            var named = picks.Where(pick => pick != null).ToList();
            if (picks.Count != slots || named.Distinct(StringComparer.Ordinal).Count() != named.Count
                || named.Any(stat => pool.All(roll => roll.Stat != stat)))
            {
                return ArtifactResult.Fail(ArtifactFailure.BrokenContent);
            }

            var price = prices.Price(rarity, named.Count);
            if (_world.MainHeroId is not string hero || _world.GetGold(hero) < price)
            {
                return ArtifactResult.Fail(ArtifactFailure.NotEnoughGold);
            }

            var size = ArtifactRarities.Size(rarity);
            var open = pool.Where(roll => !named.Contains(roll.Stat)).ToList();
            var bonuses = new List<CampModifier>();
            for (var i = 0; i < slots; i++)
            {
                ArtifactRoll roll;
                if (picks[i] is string stat)
                {
                    roll = pool.First(candidate => candidate.Stat == stat);
                }
                else
                {
                    // A weapon's first bonus suits the weapon, as on a random find.
                    var matching = i == 0 && type.WeaponFamily is string family
                        ? open.Where(candidate => ArtifactWeapons.Matches(family, candidate.Stat)).ToList()
                        : open;
                    var choices = matching.Count > 0 ? matching : open;
                    roll = choices[_random.Next(choices.Count)];
                    open.Remove(roll);
                }

                bonuses.Add(new CampModifier(roll.Stat, RollValue(roll, size, _random.NextFloat()), roll.Kind));
            }

            var template = new ArtifactTemplate(type.Id, type.Id, rarity, null, null, null, null, null, bonuses, null, string.Empty, 0);
            var made = RollArtifact(template, source);
            if (made.Artifact == null)
            {
                return made;
            }

            _world.ChangeGold(hero, -price);
            _state.Add(made.Artifact);
            Refresh();
            return ArtifactResult.Success(made.Artifact, gold: price);
        }
    }
}
