using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Modifiers;

namespace LOA.Systems.Bands
{
    public sealed class BandBonus
    {
        public BandBonus(string stat, string icon, ModifierKind kind, float value, bool higherIsBetter, IReadOnlyList<Modifier> sources)
        {
            Stat = stat;
            Icon = icon;
            Kind = kind;
            Value = value;
            IsGood = (value > 0f) == higherIsBetter;
            Sources = sources;
        }

        public string Stat { get; }
        public string Icon { get; }
        public ModifierKind Kind { get; }
        public float Value { get; }
        public bool IsGood { get; }
        public IReadOnlyList<Modifier> Sources { get; }

        public string ValueText => Format(Kind, Value);

        internal static string Format(ModifierKind kind, float value) => kind == ModifierKind.Percent
            ? (value * 100f).ToString("+0.##;-0.##;0") + "%"
            : value.ToString("+0.##;-0.##;0");
    }

    /// <summary>The troop-class bonuses that apply to this band's troop, with the modifier stack's totals and sources.</summary>
    public static class BandBonuses
    {
        private static readonly (TroopStat Family, string Icon, bool HigherIsBetter)[] Families =
        {
            (TroopStat.Damage, @"General\Icons\Party@2x", true),
            (TroopStat.DamageTaken, @"General\Icons\Health@2x", false),
            (TroopStat.HitPoints, @"General\Icons\Health@2x", true),
            (TroopStat.BattleDeaths, @"General\Icons\Health_Sick@2x", false),
            (TroopStat.BattleXp, @"General\Icons\Party@2x", true),
        };

        /// <param name="swornBand">True for a sworn band (BandBond): its men also get the sworn bands' hit points.</param>
        public static IReadOnlyList<BandBonus> For(ModifierService modifiers, TroopInfo? troop, bool swornBand = false)
        {
            if (troop == null)
            {
                return Array.Empty<BandBonus>();
            }

            var list = new List<BandBonus>();
            foreach (var (family, icon, higherIsBetter) in Families)
            {
                var stats = StatKeys.TroopClassKeys(family, troop.IsMounted, troop.IsRanged, troop.Tier);
                if (swornBand && family == TroopStat.HitPoints)
                {
                    stats = stats.Concat(new[] { StatKeys.SwornBandHitPoints });
                }

                foreach (var stat in stats)
                {
                    var breakdown = modifiers.Calculate(stat);
                    foreach (var group in breakdown.Modifiers.Where(m => m.Value != 0f).GroupBy(m => m.Kind))
                    {
                        var value = group.Key == ModifierKind.Percent ? breakdown.PercentTotal : breakdown.FlatTotal;
                        if (Math.Abs(value) > 0.00001f)
                        {
                            list.Add(new BandBonus(stat, icon, group.Key, value, higherIsBetter, group.ToList()));
                        }
                    }
                }
            }

            return list;
        }
    }
}
