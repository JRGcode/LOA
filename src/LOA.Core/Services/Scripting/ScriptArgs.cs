using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using LOA.Services.Content;

namespace LOA.Services.Scripting
{
    /// <summary>What a scripted reference points at, checked once all content has loaded.</summary>
    public enum ScriptReferenceKind
    {
        Condition,
        Effect,

        /// <summary>An event, from start_event (C15).</summary>
        Event,

        /// <summary>A chain, from start_chain (C17).</summary>
        Chain,

        /// <summary>A secret, from knows_secret (C21).</summary>
        Secret,
        LeveledTrait,
        Artifact,
    }

    /// <summary>A reference to a scripted block by id, with where it was written.</summary>
    public sealed class ScriptReference
    {
        public ScriptReference(ScriptReferenceKind kind, string id, string file, int line)
        {
            Kind = kind;
            Id = id;
            File = file;
            Line = line;
        }

        public ScriptReferenceKind Kind { get; }

        public string Id { get; }

        public string File { get; }

        public int Line { get; }
    }

    /// <summary>
    /// The XML attributes of one &lt;Condition&gt; or &lt;Effect&gt;, handed to the type's constructor. Each read
    /// marks the attribute as used and records any problem with file and line. Attributes nobody reads are
    /// reported afterwards, so a typo such as valeu="5" is caught at load.
    /// </summary>
    public sealed class ScriptArgs
    {
        private static readonly Regex TextIdPattern = new Regex(@"^\{=[A-Za-z0-9_.]+\}", RegexOptions.CultureInvariant);

        private readonly XElement _element;
        private readonly List<ContentIssue> _issues;
        private readonly List<ScriptReference>? _references;
        private readonly HashSet<string> _read = new HashSet<string>(StringComparer.Ordinal) { "type" };
        private int _errors;

        public ScriptArgs(XElement element, string file, List<ContentIssue> issues, bool allowPlainText = false, List<ScriptReference>? references = null)
        {
            _element = element ?? throw new ArgumentNullException(nameof(element));
            File = file;
            _issues = issues ?? throw new ArgumentNullException(nameof(issues));
            AllowPlainText = allowPlainText;
            _references = references;
            Line = element is IXmlLineInfo info && info.HasLineInfo() ? info.LineNumber : 0;
        }

        /// <summary>The type name, from the type attribute.</summary>
        public string TypeName => (string?)_element.Attribute("type") ?? string.Empty;

        public string File { get; }

        public int Line { get; }

        /// <summary>True for console input, where player-facing text needs no {=id}.</summary>
        public bool AllowPlainText { get; }

        /// <summary>True once any read has reported a problem. The parser then drops the condition or effect.</summary>
        public bool HasErrors => _errors > 0;

        /// <summary>Records a problem with this element, at its line.</summary>
        public void Error(string message)
        {
            _errors++;
            _issues.Add(new ContentIssue(File, Line, $"<{_element.Name.LocalName} type=\"{TypeName}\">: {message}"));
        }

        /// <summary>An attribute's trimmed value, or null when it is missing or blank.</summary>
        public string? Optional(string name)
        {
            _read.Add(name);
            var value = ((string?)_element.Attribute(name))?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        public string Require(string name)
        {
            var value = Optional(name);
            if (value == null)
            {
                Error($"needs a {name} attribute");
                return string.Empty;
            }

            return value;
        }

        public int RequireInt(string name) => ParseInt(name, Require(name)) ?? 0;

        public int? OptionalInt(string name) => ParseInt(name, Optional(name));

        public float RequireFloat(string name) => ParseFloat(name, Require(name)) ?? 0f;

        public float? OptionalFloat(string name) => ParseFloat(name, Optional(name));

        /// <summary>Player-facing text. It must start with a {=id} so it can be translated, except from the console.</summary>
        public string RequireText(string name)
        {
            var value = Require(name);
            if (value.Length > 0 && !AllowPlainText && !TextIdPattern.IsMatch(value))
            {
                Error($"{name}=\"{value}\" needs a text id, e.g. \"{{=mypack_{name}_id}}{value}\"");
            }

            return value;
        }

        /// <summary>The scope attribute, normalized, or null for the player.</summary>
        public string? Scope()
        {
            var value = Optional("scope");
            return value == null ? null : ScriptContext.NormalizeScopeName(value);
        }

        /// <summary>The settlement attribute, normalized: a settlement scope, "town" when missing.</summary>
        public string SettlementScope()
        {
            var value = Optional("settlement");
            return value == null ? ScriptContext.DefaultSettlementScope : ScriptContext.NormalizeScopeName(value);
        }

        /// <summary>Records a reference to a scripted block, checked once everything has loaded.</summary>
        public void Reference(ScriptReferenceKind kind, string id)
        {
            _references?.Add(new ScriptReference(kind, id, File, Line));
        }

        /// <summary>Reports every attribute the type never read.</summary>
        internal void ReportUnread()
        {
            foreach (var attribute in _element.Attributes().Where(a => !a.IsNamespaceDeclaration && !_read.Contains(a.Name.LocalName)))
            {
                Error($"unknown attribute {attribute.Name.LocalName}");
            }
        }

        private int? ParseInt(string name, string? text)
        {
            if (text == null || text.Length == 0)
            {
                return null;
            }

            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                return value;
            }

            Error($"{name}=\"{text}\" is not a whole number");
            return null;
        }

        private float? ParseFloat(string name, string? text)
        {
            if (text == null || text.Length == 0)
            {
                return null;
            }

            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && !float.IsNaN(value) && !float.IsInfinity(value))
            {
                return value;
            }

            Error($"{name}=\"{text}\" is not a number");
            return null;
        }
    }
}
