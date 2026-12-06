namespace LOA.Services.Content
{
    /// <summary>A localized company nickname. A missing culture supplies a fallback for any culture.</summary>
    public sealed class AdventurerNickname : ISettingTagged
    {
        public AdventurerNickname(string name, string? culture, string? setting)
        {
            Name = name;
            Culture = culture;
            Setting = setting;
        }

        public string Name { get; }
        public string? Culture { get; }
        public string? Setting { get; }
    }
}
