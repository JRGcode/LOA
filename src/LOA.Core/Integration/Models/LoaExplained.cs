using LOA.Services.Modifiers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Turns a stat's LOA modifiers into ExplainedNumber lines, one per source, so every bonus shows in the
    /// game's tooltip with its source name. Flat values go in with Add, percents with AddFactor, and the cap
    /// as its own line. Checked against refs/1.5.7: ExplainedNumber.Add, AddFactor.
    /// </summary>
    internal static class LoaExplained
    {
        public const string CapText = "{=loa_modifier_cap}LOA bonus cap";

        public static void AddTo(ref ExplainedNumber number, StatBreakdown breakdown)
        {
            if (breakdown.IsEmpty)
            {
                return;
            }

            foreach (var modifier in breakdown.Modifiers)
            {
                var description = new TextObject(modifier.SourceName);
                if (modifier.Kind == ModifierKind.Flat)
                {
                    number.Add(modifier.Value, description);
                }
                else
                {
                    number.AddFactor(modifier.Value, description);
                }
            }

            if (breakdown.CapReduction > 0f)
            {
                number.AddFactor(-breakdown.CapReduction, new TextObject(CapText));
            }
        }
    }
}
