namespace LOA.Systems.Camp
{
    /// <summary>Why a company name was refused.</summary>
    public enum CompanyNameFailure
    {
        None,
        Empty,
        TooLong,
        BadCharacters,
    }

    /// <summary>
    /// U01: checks a company name the player types on the camp screen. The name becomes the main party's custom
    /// name (PartyBase.SetCustomName, which the game saves itself: refs/1.5.7 PartyBase.cs, SaveableProperty 216).
    /// Braces and angle brackets are refused, since the game reads them as text variables and markup.
    /// </summary>
    public static class CompanyName
    {
        public const int MaxLength = 40;

        /// <summary>The name trimmed, with runs of spaces closed up.</summary>
        public static string Clean(string? name)
        {
            var parts = (name ?? string.Empty).Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" ", parts);
        }

        public static CompanyNameFailure Check(string? name)
        {
            var clean = Clean(name);
            if (clean.Length == 0)
            {
                return CompanyNameFailure.Empty;
            }

            if (clean.Length > MaxLength)
            {
                return CompanyNameFailure.TooLong;
            }

            foreach (var c in clean)
            {
                if (c == '{' || c == '}' || c == '<' || c == '>' || char.IsControl(c))
                {
                    return CompanyNameFailure.BadCharacters;
                }
            }

            return CompanyNameFailure.None;
        }
    }
}
