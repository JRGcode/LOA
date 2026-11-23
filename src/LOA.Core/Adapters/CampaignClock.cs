using LOA.Services;
using TaleWorlds.CampaignSystem;

namespace LOA.Adapters
{
    /// <summary>
    /// The campaign's clock. Checked against refs/1.5.7 TaleWorlds.CampaignSystem/CampaignTime.cs:
    /// CampaignTime.Now and the ToDays property.
    /// </summary>
    internal sealed class CampaignClock : IGameClock
    {
        public double Now => CampaignTime.Now.ToDays;
    }
}
