using System.Collections.Generic;
using System.Linq;
using LOA.Services.Modifiers;

namespace LOA.Systems.Bands
{
    /// <summary>One bonus that bears on a band: a modifier on a band stat, with the icon the camp screen shows for it.</summary>
    public sealed class BandBonus
    {
        public BandBonus(Modifier modifier, string icon, bool isGood)
        {
            Modifier = modifier;
            Icon = icon;
            IsGood = isGood;
        }

        public Modifier Modifier { get; }

        /// <summary>A vanilla sprite name, e.g. "General\\Icons\\Party@2x".</summary>
        public string Icon { get; }

        /// <summary>True if the bonus helps the player (a lower price, a higher cap).</summary>
        public bool IsGood { get; }

        /// <summary>The value as the screen shows it: "+1" or "-10%".</summary>
        public string ValueText => Modifier.Kind == ModifierKind.Percent
            ? (Modifier.Value * 100f).ToString("+0;-0;0") + "%"
            : Modifier.Value.ToString("+0.##;-0.##;0");
    }

    /// <summary>
    /// U01: the bonuses the camp screen lists under each band. Every modifier on a stat that bears on bands, from
    /// the modifier service, so the list and the tooltips always agree. There are no per-troop-type stats yet, so
    /// each band shows the same company-wide list (design doc comment, U01).
    /// </summary>
    public static class BandBonuses
    {
        /// <summary>The stats, in the order shown, their icons, and whether a higher value helps.</summary>
        public static readonly IReadOnlyList<(string Stat, string Icon, bool HigherIsBetter)> Stats = new[]
        {
            (StatKeys.BandUnitCap, "General\\Icons\\Party@2x", true),
            (StatKeys.BandRefillCost, "General\\Icons\\TroopCost@2x", false),
            (StatKeys.BandGrowCost, "General\\Icons\\PartyCost@2x", false),
            (StatKeys.PartyHealing, "General\\Icons\\Health@2x", true),
            (StatKeys.BattleDeaths, "General\\Icons\\Health_Sick@2x", false),
            // Batch 3: the combat stats that replace troop experience, every kind listed so each bonus has a tooltip.
            (StatKeys.TroopDamage, "General\\Icons\\Party@2x", true),
            (StatKeys.TroopDamageInfantry, "General\\Icons\\Party@2x", true),
            (StatKeys.TroopDamageArchers, "General\\Icons\\Party@2x", true),
            (StatKeys.TroopDamageCavalry, "General\\Icons\\Party@2x", true),
            (StatKeys.TroopDamageHorseArchers, "General\\Icons\\Party@2x", true),
            (StatKeys.TroopDamageVeterans, "General\\Icons\\Party@2x", true),
            (StatKeys.TroopDamageTaken, "General\\Icons\\Health@2x", false),
            (StatKeys.TroopDamageTakenInfantry, "General\\Icons\\Health@2x", false),
            (StatKeys.TroopDamageTakenArchers, "General\\Icons\\Health@2x", false),
            (StatKeys.TroopDamageTakenCavalry, "General\\Icons\\Health@2x", false),
            (StatKeys.TroopDamageTakenHorseArchers, "General\\Icons\\Health@2x", false),
            (StatKeys.TroopDamageTakenVeterans, "General\\Icons\\Health@2x", false),
        };

        public static IReadOnlyList<BandBonus> For(ModifierService modifiers)
        {
            var list = new List<BandBonus>();
            foreach (var (stat, icon, higherIsBetter) in Stats)
            {
                foreach (var modifier in modifiers.Calculate(stat).Modifiers.Where(m => m.Value != 0f))
                {
                    list.Add(new BandBonus(modifier, icon, modifier.Value > 0f == higherIsBetter));
                }
            }

            return list;
        }
    }
}
