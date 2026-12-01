using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LOA.Services.Scripting
{
    /// <summary>
    /// One player-facing line that says what an effect will do or what a condition needs (C15), for option
    /// tooltips in events and decisions. <see cref="Template"/> is a localization string such as
    /// "{=loa_fx_gold}{VALUE} gold"; the UI makes it a TextObject and sets the variables. Kept as plain strings
    /// so the logic and its tests never touch the game's text system.
    /// </summary>
    public sealed class ScriptLine
    {
        private static readonly Regex IdPrefix = new Regex(@"^\{=[^}]*\}", RegexOptions.CultureInvariant);
        private static readonly Regex Variable = new Regex(@"\{([A-Z0-9_]+)\}", RegexOptions.CultureInvariant);

        public ScriptLine(string template, bool isGood, params (string Name, string Value)[] variables)
        {
            Template = template;
            IsGood = isGood;
            Variables = variables.ToDictionary(v => v.Name, v => v.Value);
        }

        public string Template { get; }

        /// <summary>Whether the line is good for the player, so the UI can colour it.</summary>
        public bool IsGood { get; }

        /// <summary>
        /// The values to fill in. A value that starts with "{=" is itself a localization string, and the UI translates
        /// it. A value "@kind:id" names a game thing the UI looks up: @stat: a stat key, @skill: a skill id, @trait: a
        /// trait, @scope: the hero a scope points at, @artifact: an artifact template, @band: a band template.
        /// </summary>
        public IReadOnlyDictionary<string, string> Variables { get; }

        /// <summary>The line in the template's own language with the variables filled in. For tests and logs.</summary>
        public string Plain()
        {
            var text = IdPrefix.Replace(Template, string.Empty);
            return Variable.Replace(text, m => Variables.TryGetValue(m.Groups[1].Value, out var v) ? PlainValue(v) : m.Value);
        }

        public override string ToString() => Plain();

        private static string PlainValue(string value)
        {
            if (value.StartsWith("@", System.StringComparison.Ordinal))
            {
                var colon = value.IndexOf(':');
                return colon < 0 ? value : value.Substring(colon + 1);
            }

            return IdPrefix.Replace(value, string.Empty);
        }

        /// <summary>"+5" or "-5".</summary>
        public static string Signed(int value) => value.ToString("+0;-0;0", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// An effect or condition that can say what it does for the player. Those that don't (or return null) are
    /// left out of tooltips, e.g. set_flag. A condition's line describes what it needs, e.g. "Needs 500 gold".
    /// </summary>
    public interface IDescribedScript
    {
        ScriptLine? Describe(ScriptContext context);
    }

    /// <summary>Collects the lines of a list of effects or a condition tree.</summary>
    public static class ScriptDescriber
    {
        public static List<ScriptLine> Effects(IEnumerable<IEffect>? effects, ScriptContext context)
        {
            var lines = new List<ScriptLine>();
            foreach (var effect in effects ?? Enumerable.Empty<IEffect>())
            {
                Add(effect, context, lines);
            }

            return lines;
        }

        /// <summary>The lines of the conditions that fail, so a disabled option can say why.</summary>
        public static List<ScriptLine> FailingConditions(ICondition? condition, ScriptContext context)
        {
            var lines = new List<ScriptLine>();
            if (condition != null)
            {
                AddFailing(condition, context, lines);
            }

            return lines;
        }

        private static void Add(object script, ScriptContext context, List<ScriptLine> lines)
        {
            try
            {
                if (script is IDescribedScript described)
                {
                    var line = described.Describe(context);
                    if (line != null)
                    {
                        lines.Add(line);
                    }
                }
                else if (script is Builtins.ScriptedEffectReference scripted && context.Depth < ScriptContext.MaxDepth)
                {
                    context.Depth++;
                    try
                    {
                        foreach (var inner in context.Library?.FindEffect(scripted.Id) ?? (IReadOnlyList<IEffect>)new IEffect[0])
                        {
                            Add(inner, context, lines);
                        }
                    }
                    finally
                    {
                        context.Depth--;
                    }
                }
            }
            catch (System.Exception ex)
            {
                LoaLog.Warn("Scripts", $"Could not describe {script.GetType().Name}: {ex.Message}");
            }
        }

        private static void AddFailing(ICondition condition, ScriptContext context, List<ScriptLine> lines)
        {
            if (EffectRunner.Check(condition, context, "Scripts").Passed)
            {
                return;
            }

            switch (condition)
            {
                case AllCondition all:
                    foreach (var child in all.Children)
                    {
                        AddFailing(child, context, lines);
                    }

                    return;
                case IDescribedScript described:
                    var line = described.Describe(context);
                    lines.Add(line ?? Generic());
                    return;
                default:
                    lines.Add(Generic());
                    return;
            }
        }

        private static ScriptLine Generic() => new ScriptLine("{=loa_cond_generic}Requirements are not met", false);
    }
}
