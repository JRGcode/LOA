using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;
using LOA.Services.Content;

namespace LOA.Services.Scripting
{
    /// <summary>
    /// Turns XML into conditions and effects. Conditions are &lt;Condition type=".."/&gt;, combined with
    /// &lt;All&gt;, &lt;Any&gt; and &lt;Not&gt;; effects are &lt;Effect type=".."/&gt;. Problems go to the issue list
    /// with file and line, and anything with a problem comes back null so the caller can skip it.
    /// </summary>
    public sealed class ScriptParser
    {
        private readonly ScriptTypeRegistry _types;

        public ScriptParser(ScriptTypeRegistry types)
        {
            _types = types ?? throw new ArgumentNullException(nameof(types));
        }

        /// <summary>True for console input, where player-facing text needs no {=id}.</summary>
        public bool AllowPlainText { get; set; }

        /// <summary>Scripted references seen so far, for the content loader to check once all packs have loaded.</summary>
        public List<ScriptReference> References { get; } = new List<ScriptReference>();

        /// <summary>
        /// Parses the child elements of a block such as &lt;ShowIf&gt; as one condition that needs all of them.
        /// An empty block always passes. Null if any child has a problem.
        /// </summary>
        public ICondition? ParseConditionBlock(XElement container, string file, List<ContentIssue> issues)
        {
            var children = ParseConditionChildren(container, file, issues, out var ok);
            return ok ? new AllCondition(children) : null;
        }

        /// <summary>Parses one &lt;Condition&gt;, &lt;All&gt;, &lt;Any&gt; or &lt;Not&gt; element.</summary>
        public ICondition? ParseCondition(XElement element, string file, List<ContentIssue> issues)
        {
            switch (element.Name.LocalName)
            {
                case "Condition":
                    return Create<ICondition>(element, file, issues, "condition", _types.FindCondition(TypeOf(element)));
                case "All":
                case "Any":
                case "Not":
                    var children = ParseConditionChildren(element, file, issues, out var ok);
                    if (!ok)
                    {
                        return null;
                    }

                    if (element.Name.LocalName != "All" && children.Count == 0)
                    {
                        issues.Add(new ContentIssue(file, LineOf(element), $"<{element.Name.LocalName}> needs at least one condition inside it"));
                        return null;
                    }

                    return element.Name.LocalName switch
                    {
                        "All" => new AllCondition(children),
                        "Any" => new AnyCondition(children),
                        _ => new NotCondition(new AllCondition(children)),
                    };
                default:
                    issues.Add(new ContentIssue(file, LineOf(element), $"<{element.Name.LocalName}> is not a condition. Use <Condition>, <All>, <Any> or <Not>"));
                    return null;
            }
        }

        /// <summary>Parses the &lt;Effect&gt; children of a block such as &lt;Effects&gt;, in order. Null if any has a problem.</summary>
        public IReadOnlyList<IEffect>? ParseEffectBlock(XElement container, string file, List<ContentIssue> issues)
        {
            var effects = new List<IEffect>();
            var ok = true;
            foreach (var child in container.Elements())
            {
                var effect = ParseEffect(child, file, issues);
                if (effect == null)
                {
                    ok = false;
                }
                else
                {
                    effects.Add(effect);
                }
            }

            return ok ? effects : null;
        }

        /// <summary>Parses one &lt;Effect&gt; element.</summary>
        public IEffect? ParseEffect(XElement element, string file, List<ContentIssue> issues)
        {
            if (element.Name.LocalName != "Effect")
            {
                issues.Add(new ContentIssue(file, LineOf(element), $"<{element.Name.LocalName}> is not an effect. Use <Effect type=\"...\">"));
                return null;
            }

            return Create<IEffect>(element, file, issues, "effect", _types.FindEffect(TypeOf(element)));
        }

        internal static int LineOf(XElement element) => element is IXmlLineInfo info && info.HasLineInfo() ? info.LineNumber : 0;

        private static string TypeOf(XElement element) => ((string?)element.Attribute("type"))?.Trim() ?? string.Empty;

        private List<ICondition> ParseConditionChildren(XElement container, string file, List<ContentIssue> issues, out bool ok)
        {
            ok = true;
            var children = new List<ICondition>();
            foreach (var child in container.Elements())
            {
                var condition = ParseCondition(child, file, issues);
                if (condition == null)
                {
                    ok = false;
                }
                else
                {
                    children.Add(condition);
                }
            }

            return children;
        }

        private T? Create<T>(XElement element, string file, List<ContentIssue> issues, string kind, ConstructorInfo? ctor)
            where T : class
        {
            var typeName = TypeOf(element);
            if (typeName.Length == 0)
            {
                issues.Add(new ContentIssue(file, LineOf(element), $"<{element.Name.LocalName}> needs a type attribute"));
                return null;
            }

            if (element.HasElements)
            {
                issues.Add(new ContentIssue(file, LineOf(element), $"<{element.Name.LocalName} type=\"{typeName}\"> cannot contain other elements"));
                return null;
            }

            if (ctor == null)
            {
                issues.Add(new ContentIssue(file, LineOf(element), $"unknown {kind} type \"{typeName}\""));
                return null;
            }

            var args = new ScriptArgs(element, file, issues, AllowPlainText, References);
            T instance;
            try
            {
                instance = (T)ctor.Invoke(new object[] { args });
            }
            catch (TargetInvocationException ex)
            {
                args.Error($"could not be read: {ex.InnerException?.Message ?? ex.Message}");
                return null;
            }

            args.ReportUnread();
            return args.HasErrors ? null : instance;
        }
    }

    /// <summary>Passes when every child passes. Stops at the first failure and gives its reason.</summary>
    public sealed class AllCondition : ICondition
    {
        public AllCondition(IReadOnlyList<ICondition> children)
        {
            Children = children;
        }

        public IReadOnlyList<ICondition> Children { get; }

        public ConditionResult Evaluate(ScriptContext context)
        {
            foreach (var child in Children)
            {
                var result = child.Evaluate(context);
                if (!result.Passed)
                {
                    return result;
                }
            }

            return ConditionResult.Pass;
        }
    }

    /// <summary>Passes when any child passes. When none does, the reason lists every failure.</summary>
    public sealed class AnyCondition : ICondition
    {
        public AnyCondition(IReadOnlyList<ICondition> children)
        {
            Children = children;
        }

        public IReadOnlyList<ICondition> Children { get; }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var reasons = new List<string>();
            foreach (var child in Children)
            {
                var result = child.Evaluate(context);
                if (result.Passed)
                {
                    return ConditionResult.Pass;
                }

                reasons.Add(result.Reason);
            }

            return ConditionResult.Fail("none of these held: " + string.Join("; ", reasons));
        }
    }

    /// <summary>Passes when its child fails.</summary>
    public sealed class NotCondition : ICondition
    {
        public NotCondition(ICondition child)
        {
            Child = child;
        }

        public ICondition Child { get; }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(!Child.Evaluate(context).Passed, "a <Not> block's conditions all held");
    }
}
