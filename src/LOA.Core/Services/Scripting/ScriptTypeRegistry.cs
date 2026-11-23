using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace LOA.Services.Scripting
{
    /// <summary>
    /// The condition and effect types, by XML name. Types register themselves with [LoaCondition] or
    /// [LoaEffect]; <see cref="RegisterAssembly"/> finds them, in LOA or in any mod that references LOA.
    /// The first type registered under a name keeps it.
    /// </summary>
    public sealed class ScriptTypeRegistry
    {
        private static readonly Regex NamePattern = new Regex("^[a-z][a-z0-9_]*$", RegexOptions.CultureInvariant);

        private readonly Dictionary<string, ConstructorInfo> _conditions = new Dictionary<string, ConstructorInfo>(StringComparer.Ordinal);
        private readonly Dictionary<string, ConstructorInfo> _effects = new Dictionary<string, ConstructorInfo>(StringComparer.Ordinal);
        private readonly HashSet<Assembly> _scanned = new HashSet<Assembly>();

        public IEnumerable<string> ConditionNames => _conditions.Keys.OrderBy(n => n, StringComparer.Ordinal);

        public IEnumerable<string> EffectNames => _effects.Keys.OrderBy(n => n, StringComparer.Ordinal);

        /// <summary>A registry holding LOA's own types.</summary>
        public static ScriptTypeRegistry CreateDefault()
        {
            var registry = new ScriptTypeRegistry();
            registry.RegisterAssembly(typeof(ScriptTypeRegistry).Assembly);
            return registry;
        }

        /// <summary>
        /// Registers every attributed type in an assembly. Scanning the same assembly twice does nothing.
        /// Returns a description of each type that could not be registered.
        /// </summary>
        public IReadOnlyList<string> RegisterAssembly(Assembly assembly)
        {
            var problems = new List<string>();
            if (assembly == null || !_scanned.Add(assembly))
            {
                return problems;
            }

            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).ToArray()!;
                problems.Add($"{assembly.GetName().Name}: some types could not be loaded, so their conditions and effects are missing");
            }

            foreach (var type in types.OrderBy(t => t.FullName, StringComparer.Ordinal))
            {
                var condition = type.GetCustomAttribute<LoaConditionAttribute>(false);
                if (condition != null)
                {
                    Register(_conditions, typeof(ICondition), "condition", condition.Name, type, problems);
                }

                var effect = type.GetCustomAttribute<LoaEffectAttribute>(false);
                if (effect != null)
                {
                    Register(_effects, typeof(IEffect), "effect", effect.Name, type, problems);
                }
            }

            return problems;
        }

        public bool HasCondition(string name) => _conditions.ContainsKey(name);

        public bool HasEffect(string name) => _effects.ContainsKey(name);

        internal ConstructorInfo? FindCondition(string name) => _conditions.TryGetValue(name, out var ctor) ? ctor : null;

        internal ConstructorInfo? FindEffect(string name) => _effects.TryGetValue(name, out var ctor) ? ctor : null;

        private static void Register(Dictionary<string, ConstructorInfo> target, Type contract, string kind, string name, Type type, List<string> problems)
        {
            if (name == null || !NamePattern.IsMatch(name))
            {
                problems.Add($"{type.FullName}: {kind} name \"{name}\" must be lower case letters, digits and underscores");
                return;
            }

            if (type.IsAbstract || !contract.IsAssignableFrom(type))
            {
                problems.Add($"{type.FullName}: a {kind} type must be a concrete class implementing {contract.Name}");
                return;
            }

            var ctor = type.GetConstructor(new[] { typeof(ScriptArgs) });
            if (ctor == null)
            {
                problems.Add($"{type.FullName}: a {kind} type needs a public constructor taking ScriptArgs");
                return;
            }

            if (target.TryGetValue(name, out var existing))
            {
                problems.Add($"{type.FullName}: {kind} \"{name}\" is already registered by {existing.DeclaringType?.FullName}, which keeps it");
                return;
            }

            target.Add(name, ctor);
        }
    }
}
