namespace CharacterCreator.Api
{
    /// <summary>What the creator has chosen so far, in plain values so panels need no game types.</summary>
    public sealed class CreatorHero
    {
        public CreatorHero(string cultureId, bool isFemale, int age, string startSettlementId = "")
        {
            CultureId = cultureId ?? string.Empty;
            IsFemale = isFemale;
            Age = age;
            StartSettlementId = startSettlementId ?? string.Empty;
        }

        /// <summary>The culture's string id, such as "sturgia".</summary>
        public string CultureId { get; }

        public bool IsFemale { get; }

        public int Age { get; }

        /// <summary>
        /// The settlement's string id the hero starts at, such as "town_S5", or empty for the culture's own starting
        /// point. The creator moves the party there when creation ends.
        /// </summary>
        public string StartSettlementId { get; }

        public bool HasStartSettlement => StartSettlementId.Length > 0;
    }
}
