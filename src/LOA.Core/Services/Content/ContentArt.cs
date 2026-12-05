using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace LOA.Services.Content
{
    /// <summary>Reads an art="" attribute: a PNG path under the Modules folder, without ".png" (U01, C09).</summary>
    internal static class ContentArt
    {
        /// <summary>The art path, or null when it is missing. A bad one is dropped with a warning.</summary>
        public static string? Read(XElement element, string label, string file, int line, List<ContentIssue> issues, string attributeName = "art")
        {
            var art = element.Attribute(attributeName)?.Value;
            if (art != null && (art.Length == 0 || art.Contains("..") || art.StartsWith("/", StringComparison.Ordinal) || art.Contains(":")
                || art.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || !art.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '/' || c == '.')))
            {
                issues.Add(new ContentIssue(file, line, $"{label}: {attributeName}=\"{art}\" must be a path under the Modules folder without .png, such as \"MyMod/GUI/Art/wagons\"", isWarning: true));
                return null;
            }

            return art;
        }
    }
}
