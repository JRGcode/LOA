using System.Collections.Generic;

namespace LOA.Services.Modifiers
{
    /// <summary>The stat keys modifiers can target. New keys are added as their consumers are built.</summary>
    public static class StatKeys
    {
        /// <summary>The player party's map speed, read by LoaPartySpeedModel.</summary>
        public const string PartySpeed = "party_speed";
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
        };
    }
}
