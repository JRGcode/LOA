using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// A pack's ModuleData/LOA/pack.xml: &lt;LoaPack id="mypack" apiVersion="1"/&gt;. The id is the namespace
    /// of every id the pack adds. An apiVersion above what this LOA supports loads with a warning.
    /// </summary>
    public sealed class PackManifest
    {
        public const string FileName = "pack.xml";
        public const string RootElement = "LoaPack";

        /// <summary>The content API version this build of LOA reads.</summary>
        public const int SupportedApiVersion = 1;

        private static readonly Regex IdPattern = new Regex("^[a-z][a-z0-9_]*$", RegexOptions.CultureInvariant);

        private PackManifest(string id, int apiVersion)
        {
            Id = id;
            ApiVersion = apiVersion;
        }

        public string Id { get; }

        public int ApiVersion { get; }

        /// <summary>True for a valid pack id: lower case letters, digits and underscores, starting with a letter.</summary>
        public static bool IsValidId(string id) => IdPattern.IsMatch(id);

        /// <summary>Reads a manifest. Null, with an error in the list, if the pack can't be loaded.</summary>
        public static PackManifest? Read(string path, List<ContentIssue> issues)
        {
            XElement root;
            try
            {
                root = ContentLoader.LoadXml(path).Root!;
            }
            catch (XmlException ex)
            {
                issues.Add(new ContentIssue(path, ex.LineNumber, ex.Message + " The pack was skipped."));
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                issues.Add(new ContentIssue(path, 0, $"could not be read: {ex.Message}. The pack was skipped."));
                return null;
            }

            var line = ScriptParser.LineOf(root);
            if (root.Name.LocalName != RootElement)
            {
                issues.Add(new ContentIssue(path, line, $"the manifest's root must be <{RootElement}>, not <{root.Name.LocalName}>. The pack was skipped."));
                return null;
            }

            var id = ((string?)root.Attribute("id"))?.Trim() ?? string.Empty;
            if (!IsValidId(id))
            {
                issues.Add(new ContentIssue(path, line, id.Length == 0
                    ? "the manifest needs an id, e.g. id=\"mypack\". The pack was skipped."
                    : $"pack id \"{id}\" must be lower case letters, digits and underscores, starting with a letter. The pack was skipped."));
                return null;
            }

            var versionText = ((string?)root.Attribute("apiVersion"))?.Trim();
            if (!int.TryParse(versionText, NumberStyles.None, CultureInfo.InvariantCulture, out var apiVersion) || apiVersion < 1)
            {
                issues.Add(new ContentIssue(path, line, versionText == null
                    ? $"the manifest needs apiVersion=\"{SupportedApiVersion}\". The pack was skipped."
                    : $"apiVersion=\"{versionText}\" is not a version number. The pack was skipped."));
                return null;
            }

            if (apiVersion > SupportedApiVersion)
            {
                issues.Add(new ContentIssue(path, line, $"pack \"{id}\" is written for content API {apiVersion}, but this LOA reads {SupportedApiVersion}. It may not load fully; update LOA.", isWarning: true));
            }

            foreach (var attribute in root.Attributes())
            {
                var name = attribute.Name.LocalName;
                if (!attribute.IsNamespaceDeclaration && name != "id" && name != "apiVersion")
                {
                    issues.Add(new ContentIssue(path, line, $"unknown manifest attribute {name}", isWarning: true));
                }
            }

            return new PackManifest(id, apiVersion);
        }
    }
}
