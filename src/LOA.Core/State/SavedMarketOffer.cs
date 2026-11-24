namespace LOA.State
{
    /// <summary>
    /// Retired in C03, with the town market. Save id base + 3 stays registered, with its field ids 1 to 5, so
    /// saves made with C02 still load. BandsBehavior no longer syncs the loa_market_offers key, so the old offers are never read.
    /// Never reuse the id or the fields (State/SaveIds.md).
    /// </summary>
    public sealed class SavedMarketOffer
    {
#pragma warning disable CS0169, CS0649, IDE0044, IDE0051 // Only the save system writes these fields.
        [TaleWorlds.SaveSystem.SaveableField(1)]
        private string? _townId;

        [TaleWorlds.SaveSystem.SaveableField(2)]
        private int _week;

        [TaleWorlds.SaveSystem.SaveableField(3)]
        private int _slot;

        [TaleWorlds.SaveSystem.SaveableField(4)]
        private string? _templateId;

        [TaleWorlds.SaveSystem.SaveableField(5)]
        private bool _sold;
#pragma warning restore CS0169, CS0649, IDE0044, IDE0051
    }
}
