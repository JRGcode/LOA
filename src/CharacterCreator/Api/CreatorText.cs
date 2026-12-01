using System.Globalization;

namespace CharacterCreator.Api
{
    /// <summary>
    /// Rich-text helpers for panel text. The colour styles are in the creator's text brushes
    /// (GUI/Brushes/CharacterCreator.xml), so they only work in text the creator draws.
    /// </summary>
    public static class CreatorText
    {
        public const string GoldStyle = "CC.Gold";
        public const string GoodStyle = "CC.Good";
        public const string BadStyle = "CC.Bad";

        public static string Gold(string text) => Style(GoldStyle, text);

        public static string Good(string text) => Style(GoodStyle, text);

        public static string Bad(string text) => Style(BadStyle, text);

        public static string Style(string style, string text) => "<a style=\"" + style + "\">" + text + "</a>";

        /// <summary>An inline sprite, a little taller than the text, such as General\Icons\Coin@2x.</summary>
        public static string Icon(string sprite, int extend = 6) =>
            "<img src=\"" + sprite + "\" extend=\"" + extend.ToString(CultureInfo.InvariantCulture) + "\">";
    }
}
