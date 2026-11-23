using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace LOA.Services.Scripting
{
    /// <summary>
    /// Turns console arguments into the same XML a content file would hold, so the console tests the real
    /// parser. "gold_at_least value=500" becomes &lt;Condition type="gold_at_least" value="500"/&gt;.
    /// </summary>
    public static class ScriptCommand
    {
        /// <summary>The source id for anything the console runs. loa.remove_modifiers clears its modifiers.</summary>
        public const string ConsoleSourceId = "loa:console_script";

        public static bool TryBuildElement(string elementName, IReadOnlyList<string> args, out XElement? element, out string error)
        {
            element = null;
            if (args.Count == 0 || args[0].Contains("="))
            {
                error = $"Give the {elementName.ToLowerInvariant()} type first, then name=value pairs, e.g. \"gold_at_least value=500\".";
                return false;
            }

            var result = new XElement(elementName, new XAttribute("type", args[0].Trim()));
            for (var i = 1; i < args.Count; i++)
            {
                var pair = args[i];
                var split = pair.IndexOf('=');
                if (split <= 0)
                {
                    error = $"\"{pair}\" is not name=value.";
                    return false;
                }

                var name = pair.Substring(0, split).Trim();
                if (result.Attribute(name) != null)
                {
                    error = $"{name} is given twice.";
                    return false;
                }

                try
                {
                    result.SetAttributeValue(name, pair.Substring(split + 1));
                }
                catch (Exception ex) when (ex is ArgumentException || ex is System.Xml.XmlException)
                {
                    error = $"\"{name}\" is not a valid attribute name.";
                    return false;
                }
            }

            element = result;
            error = string.Empty;
            return true;
        }
    }
}
