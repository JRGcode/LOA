using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>How a secret's weight moves with one of the hero's traits: weight + perLevel × the trait's level.</summary>
    public sealed class SecretTraitWeight
    {
        public SecretTraitWeight(string trait, int perLevel)
        {
            Trait = trait;
            PerLevel = perLevel;
        }

        public string Trait { get; }

        public int PerLevel { get; }
    }

    /// <summary>
    /// A &lt;Secret&gt; (C21): something a hero hides, seeded by weight and their traits. Once known it can be exposed
    /// (its OnExpose effects, with the hero in scope "target") or held over them as a favour of its strength.
    /// </summary>
    public sealed class SecretTemplate : ISettingTagged
    {
        public SecretTemplate(string id, string name, string text, int weight, bool strongFavour, IReadOnlyList<SecretTraitWeight> traits,
            string? setting, ICondition? validIf, IReadOnlyList<IEffect> onExpose, IReadOnlyList<ScriptReference> references)
        {
            Id = id;
            Name = name;
            Text = text;
            Weight = weight;
            StrongFavour = strongFavour;
            Traits = traits;
            Setting = setting;
            ValidIf = validIf;
            OnExpose = onExpose;
            References = references;
        }

        public string Id { get; }

        public string Name { get; }

        public string Text { get; }

        public int Weight { get; }

        /// <summary>Whether holding it over the hero gives a strong favour (leverage) rather than a weak one.</summary>
        public bool StrongFavour { get; }

        public IReadOnlyList<SecretTraitWeight> Traits { get; }

        public string? Setting { get; }

        /// <summary>Which heroes can have it, checked with the hero in scope "target".</summary>
        public ICondition? ValidIf { get; }

        public IReadOnlyList<IEffect> OnExpose { get; }

        public IReadOnlyList<ScriptReference> References { get; }
    }

    /// <summary>
    /// Reads a &lt;Secrets&gt; file (C21).
    /// <code>
    /// &lt;Secrets&gt;
    ///   &lt;Secret id="mypack:gambling_debts" name="{=..}Gambling debts" text="{=..}{TARGET} owes..." [weight="10"] [favour="weak|strong"]
    ///           [setting="calradia"] [mode="replace|remove"]&gt;
    ///     &lt;Trait trait="generosity" perLevel="-4"/&gt;   weight moves by perLevel for each level of the trait
    ///     &lt;ValidIf&gt; with the hero in scope "target" &lt;/ValidIf&gt;
    ///     &lt;OnExpose&gt; effects, the hero in scope "target" &lt;/OnExpose&gt;
    ///   &lt;/Secret&gt;
    /// &lt;/Secrets&gt;
    /// </code>
    /// </summary>
    internal static class SecretDefinitions
    {
        public const string RootElement = "Secrets";
        public const string SecretElement = "Secret";
        public const string TraitElement = "Trait";
        public const string ExposeElement = "OnExpose";

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "name", "text", "weight", "favour", "setting",
        };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set, ScriptParser parser)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                if (element.Name.LocalName != SecretElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{element.Name.LocalName}> can't go in <{RootElement}>. Use <{SecretElement}>"));
                    continue;
                }

                var issues = new List<ContentIssue>();
                var firstReference = parser.References.Count;
                var template = Read(element, file, line, issues, parser, firstReference, out var id, out var mode);
                set.AddIssues(issues);
                if (id.Length == 0 || (template == null && mode != ContentMode.Remove) || issues.Any(i => !i.IsWarning))
                {
                    continue;
                }

                if (set.Secrets.Apply(set, pack, id, mode, template, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }

        private static SecretTemplate? Read(XElement element, string file, int line, List<ContentIssue> issues, ScriptParser parser, int firstReference, out string id, out ContentMode mode)
        {
            mode = ContentMode.Replace;
            id = EventDefinitions.Attr(element, "id") ?? string.Empty;
            if (!EventDefinitions.CheckId(id, "<Secret>", "mypack:gambling_debts", file, line, issues))
            {
                id = string.Empty;
                return null;
            }

            var where = $"<Secret id=\"{id}\">";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!KnownAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {attribute.Name.LocalName}"));
                }
            }

            if (!EventDefinitions.ReadMode(element, file, line, issues, ref mode) || mode == ContentMode.Remove)
            {
                return null;
            }

            var name = EventDefinitions.Text(element, "name", where, file, line, issues) ?? string.Empty;
            var text = EventDefinitions.Text(element, "text", where, file, line, issues) ?? string.Empty;
            var weight = EventDefinitions.Int(element, "weight", 10, 0, 1000, where, file, line, issues);
            var favour = EventDefinitions.Attr(element, "favour") ?? "weak";
            if (favour != "weak" && favour != "strong")
            {
                issues.Add(new ContentIssue(file, line, $"{where}: favour=\"{favour}\" must be weak or strong"));
            }

            var traits = new List<SecretTraitWeight>();
            ICondition? validIf = null;
            IReadOnlyList<IEffect>? onExpose = null;
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                var childName = child.Name.LocalName;
                switch (childName)
                {
                    case TraitElement:
                        var trait = EventDefinitions.Attr(child, "trait");
                        if (!TraitNames.IsKnown(trait))
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where} <Trait>: trait must be one of {string.Join(", ", TraitNames.All)}"));
                            break;
                        }

                        if (traits.Any(t => t.Trait == trait))
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where}: trait {trait} is named twice"));
                            break;
                        }

                        traits.Add(new SecretTraitWeight(trait!, EventDefinitions.Int(child, "perLevel", 0, -1000, 1000, where, file, childLine, issues)));
                        break;
                    case EventDefinitions.ValidIfElement when validIf == null:
                        validIf = parser.ParseConditionBlock(child, file, issues);
                        break;
                    case ExposeElement when onExpose == null:
                        onExpose = parser.ParseEffectBlock(child, file, issues);
                        break;
                    case EventDefinitions.ValidIfElement:
                    case ExposeElement:
                        issues.Add(new ContentIssue(file, childLine, $"{where} has more than one <{childName}>"));
                        break;
                    default:
                        issues.Add(new ContentIssue(file, childLine, $"<{childName}> can't go in <{SecretElement}>. Use <Trait>, <ValidIf> or <OnExpose>"));
                        break;
                }
            }

            var references = parser.References.Skip(firstReference).ToList();
            return new SecretTemplate(id, name, text, weight, favour == "strong", traits, EventDefinitions.Attr(element, "setting"), validIf,
                onExpose ?? Array.Empty<IEffect>(), references);
        }
    }
}
