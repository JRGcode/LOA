namespace LOA.Systems.Succession
{
    /// <summary>
    /// The hero the player has named as heir (batch 6), or null for none. Saved by SuccessionBehavior under
    /// loa_named_heir as the hero's string id (State/SaveIds.md).
    /// </summary>
    public sealed class SuccessionState
    {
        public string? NamedHeirId { get; set; }

        public string Save() => NamedHeirId ?? string.Empty;

        public void Load(string? saved) => NamedHeirId = string.IsNullOrWhiteSpace(saved) ? null : saved!.Trim();
    }
}
