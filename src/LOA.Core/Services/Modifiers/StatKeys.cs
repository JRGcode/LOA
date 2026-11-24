using System.Collections.Generic;

namespace LOA.Services.Modifiers
{
    /// <summary>The stat keys modifiers can target. New keys are added as their consumers are built.</summary>
    public static class StatKeys
    {
        /// <summary>The player party's map speed, read by LoaPartySpeedModel.</summary>
        public const string PartySpeed = "party_speed";

        /// <summary>Extra bands the party can hold, on top of the base 3. Flat; read by BandService.</summary>
        public const string RosterCapacity = "roster_capacity";

        /// <summary>The price of recruiting a band from the camp. Percent (-0.10 = 10% cheaper); read by CampRecruitment.</summary>
        public const string BandRecruitCost = "band_recruit_cost";

        /// <summary>The price of refilling a band's missing men. Percent; read by BandService.</summary>
        public const string BandRefillCost = "band_refill_cost";

        /// <summary>Provisions used on the march. Percent (-0.05 = 5% less); read by ProvisionService.</summary>
        public const string ProvisionsUse = "provisions_use";

        /// <summary>How many provisions the party can carry. Percent; flat adds provisions. Read by ProvisionService.</summary>
        public const string ProvisionsCapacity = "provisions_capacity";

        /// <summary>The extra cost of rough and hard ground. Percent (-0.25 = a quarter less); read by ProvisionService.</summary>
        public const string ProvisionsTerrainCost = "provisions_terrain_cost";
    }

    /// <summary>A stat's rules. For now only the cap on LOA's summed percent bonus.</summary>
    public sealed class StatDefinition
    {
        public StatDefinition(string key, float? percentCap)
        {
            Key = key;
            PercentCap = percentCap;
        }

        public string Key { get; }

        /// <summary>Most LOA's percent modifiers on this stat can add together (0.40 = +40%), or null for no cap.</summary>
        public float? PercentCap { get; }
    }

    /// <summary>
    /// The known stats and their caps. Lives in C# until the content-pack loader exists, then moves to XML.
    /// Caps are from the design doc, "Troops and rewards", The bonus stack.
    /// </summary>
    public static class StatCatalog
    {
        public static IReadOnlyList<StatDefinition> Defaults { get; } = new[]
        {
            new StatDefinition(StatKeys.PartySpeed, 0.40f),
            new StatDefinition(StatKeys.RosterCapacity, null),
            new StatDefinition(StatKeys.BandRecruitCost, null),
            new StatDefinition(StatKeys.BandRefillCost, null),
            new StatDefinition(StatKeys.ProvisionsUse, null),
            new StatDefinition(StatKeys.ProvisionsCapacity, null),
            new StatDefinition(StatKeys.ProvisionsTerrainCost, null),
        };
    }
}
