using System.Globalization;
using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Systems.Intrigue
{
    internal static class IntrigueArgsCheck
    {
        /// <summary>
        /// The favour's tier (batch 2 note 4): "minor" (called in once) or "major" (rests between uses and opens bigger
        /// asks). "weak" and "strong", the C21 names, still work.
        /// </summary>
        public static bool Strong(ScriptArgs args)
        {
            var strength = args.Optional("strength");
            if (strength != null && strength != "minor" && strength != "major" && strength != "weak" && strength != "strong")
            {
                args.Error($"strength=\"{strength}\" must be minor or major");
            }

            return strength == "major" || strength == "strong";
        }

        public static string Scope(string? scope) => "@scope:" + ScriptContext.NormalizeScopeName(scope);

        public static string Number(float value) => value.ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Adds crime with the faction the scoped hero belongs to, or lowers it when negative (C21).
    /// &lt;Effect type="add_crime" value="30" scope="target"/&gt;
    /// </summary>
    [LoaEffect("add_crime")]
    public sealed class AddCrimeEffect : IEffect, IDescribedScript
    {
        private readonly float _value;
        private readonly string? _scope;

        public AddCrimeEffect(ScriptArgs args)
        {
            _value = args.RequireFloat("value");
            _scope = args.Scope();
            if (_value == 0 && !args.HasErrors)
            {
                args.Error("value must not be 0");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Intrigue == null)
            {
                return EffectResult.Skipped("intrigue is not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            return context.Intrigue.AddCrime(hero, _value, out reason) ? EffectResult.Done($"crime {IntrigueArgsCheck.Number(_value)} with {hero}'s faction") : EffectResult.Skipped(reason);
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_crime}{VALUE} crime with {HERO}'s faction", _value < 0, ("VALUE", IntrigueArgsCheck.Number(_value)), ("HERO", IntrigueArgsCheck.Scope(_scope)));
    }

    /// <summary>
    /// Gives renown to the scoped hero's clan, or takes it away when negative, never below 0 (C21). The player's clan by default.
    /// &lt;Effect type="add_renown" value="-50" scope="target"/&gt;
    /// </summary>
    [LoaEffect("add_renown")]
    public sealed class AddRenownEffect : IEffect, IDescribedScript
    {
        private readonly float _value;
        private readonly string? _scope;

        public AddRenownEffect(ScriptArgs args)
        {
            _value = args.RequireFloat("value");
            _scope = args.Scope();
            if (_value == 0 && !args.HasErrors)
            {
                args.Error("value must not be 0");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Intrigue == null)
            {
                return EffectResult.Skipped("intrigue is not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            return context.Intrigue.AddRenown(hero, _value, out reason) ? EffectResult.Done($"renown {IntrigueArgsCheck.Number(_value)} for {hero}'s clan") : EffectResult.Skipped(reason);
        }

        public ScriptLine? Describe(ScriptContext context)
        {
            var isPlayer = ScriptContext.NormalizeScopeName(_scope) == ScriptContext.Root || _scope == null;
            return new ScriptLine("{=loa_fx_renown}{VALUE} renown for {HERO}'s clan", isPlayer ? _value > 0 : _value < 0,
                ("VALUE", IntrigueArgsCheck.Number(_value)), ("HERO", IntrigueArgsCheck.Scope(_scope)));
        }
    }

    /// <summary>
    /// The scoped hero owes the player a favour (C21): weak, spent when called in, or strong (leverage), which only rests.
    /// &lt;Effect type="add_favour" scope="target" [strength="weak|strong"]/&gt;
    /// </summary>
    [LoaEffect("add_favour")]
    public sealed class AddFavourEffect : IEffect, IDescribedScript
    {
        private readonly string? _scope;
        private readonly bool _strong;

        public AddFavourEffect(ScriptArgs args)
        {
            _scope = args.Scope();
            _strong = IntrigueArgsCheck.Strong(args);
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Intrigue == null)
            {
                return EffectResult.Skipped("intrigue is not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            if (hero == context.World.MainHeroId)
            {
                return EffectResult.Skipped("add_favour needs a scope other than the player");
            }

            context.Intrigue.AddFavour(hero, _strong);
            return EffectResult.Done($"{hero} owes a {(_strong ? "strong" : "weak")} favour");
        }

        public ScriptLine? Describe(ScriptContext context) => _strong
            ? new ScriptLine("{=loa_fx_favour_major}{HERO} owes you a major favour", true, ("HERO", IntrigueArgsCheck.Scope(_scope)))
            : new ScriptLine("{=loa_fx_favour_minor}{HERO} owes you a minor favour", true, ("HERO", IntrigueArgsCheck.Scope(_scope)));
    }

    /// <summary>
    /// Calls in the scoped hero's favour (C21): a weak favour is spent, leverage rests for 84 days.
    /// Dialogue options with favour="..." do this themselves. &lt;Effect type="use_favour" scope="target"/&gt;
    /// </summary>
    [LoaEffect("use_favour")]
    public sealed class UseFavourEffect : IEffect, IDescribedScript
    {
        private readonly string? _scope;

        public UseFavourEffect(ScriptArgs args)
        {
            _scope = args.Scope();
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Intrigue == null)
            {
                return EffectResult.Skipped("intrigue is not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            return context.Intrigue.UseFavour(hero, out reason) ? EffectResult.Done($"called in {hero}'s favour") : EffectResult.Skipped(reason);
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_use_favour}Calls in the favour {HERO} owes", false, ("HERO", IntrigueArgsCheck.Scope(_scope)));
    }

    /// <summary>Reveals the scoped hero's secret, if they have one (C21). &lt;Effect type="reveal_secret" scope="target"/&gt;</summary>
    [LoaEffect("reveal_secret")]
    public sealed class RevealSecretEffect : IEffect, IDescribedScript
    {
        private readonly string? _scope;

        public RevealSecretEffect(ScriptArgs args)
        {
            _scope = args.Scope();
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Intrigue == null)
            {
                return EffectResult.Skipped("intrigue is not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            return context.Intrigue.RevealSecret(hero, out reason) ? EffectResult.Done($"revealed {hero}'s secret") : EffectResult.Skipped(reason);
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_reveal_secret}Learn any secret {HERO} keeps", true, ("HERO", IntrigueArgsCheck.Scope(_scope)));
    }

    /// <summary>Makes the scoped hero's known secret public (C21): its OnExpose runs. &lt;Effect type="expose_secret" scope="target"/&gt;</summary>
    [LoaEffect("expose_secret")]
    public sealed class ExposeSecretEffect : IEffect, IDescribedScript
    {
        private readonly string? _scope;

        public ExposeSecretEffect(ScriptArgs args)
        {
            _scope = args.Scope();
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Intrigue == null)
            {
                return EffectResult.Skipped("intrigue is not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            return context.Intrigue.Expose(hero, out reason) ? EffectResult.Done($"exposed {hero}'s secret") : EffectResult.Skipped(reason);
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_expose_secret}Expose the secret {HERO} keeps", false, ("HERO", IntrigueArgsCheck.Scope(_scope)));
    }

    /// <summary>Holds the scoped hero's known secret over them: a favour of the secret's strength (C21). &lt;Effect type="secret_to_favour" scope="target"/&gt;</summary>
    [LoaEffect("secret_to_favour")]
    public sealed class SecretToFavourEffect : IEffect, IDescribedScript
    {
        private readonly string? _scope;

        public SecretToFavourEffect(ScriptArgs args)
        {
            _scope = args.Scope();
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Intrigue == null)
            {
                return EffectResult.Skipped("intrigue is not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            return context.Intrigue.MakeFavour(hero, out reason) ? EffectResult.Done($"held {hero}'s secret over them") : EffectResult.Skipped(reason);
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_secret_to_favour}Hold the secret over {HERO}: they owe you", true, ("HERO", IntrigueArgsCheck.Scope(_scope)));
    }

    /// <summary>The scoped hero owes the player a favour that can be called in now (C21). &lt;Condition type="has_favour" scope="target" [strength="strong"]/&gt;</summary>
    [LoaCondition("has_favour")]
    public sealed class HasFavourCondition : ICondition, IDescribedScript
    {
        private readonly string? _scope;
        private readonly bool _strong;

        public HasFavourCondition(ScriptArgs args)
        {
            _scope = args.Scope();
            _strong = IntrigueArgsCheck.Strong(args);
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Intrigue == null)
            {
                return ConditionResult.Fail("intrigue is not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            return ConditionResult.Of(context.Intrigue.HasFavour(hero, _strong), $"{hero} owes no usable {(_strong ? "strong " : string.Empty)}favour");
        }

        public ScriptLine? Describe(ScriptContext context) => _strong
            ? new ScriptLine("{=loa_cond_favour_major}Needs a major favour from {HERO}", false, ("HERO", IntrigueArgsCheck.Scope(_scope)))
            : new ScriptLine("{=loa_cond_favour}Needs a favour {HERO} owes you", false, ("HERO", IntrigueArgsCheck.Scope(_scope)));
    }

    /// <summary>
    /// The player knows a secret of the scoped hero that is not used up, any or this one (C21).
    /// &lt;Condition type="knows_secret" scope="target" [secret="loa:gambling_debts"]/&gt;
    /// </summary>
    [LoaCondition("knows_secret")]
    public sealed class KnowsSecretCondition : ICondition, IDescribedScript
    {
        private readonly string? _scope;
        private readonly string? _secret;

        public KnowsSecretCondition(ScriptArgs args)
        {
            _scope = args.Scope();
            _secret = args.Optional("secret");
            if (_secret != null && !ContentIds.IsValid(_secret))
            {
                args.Error($"secret=\"{_secret}\" must be a secret id, e.g. \"loa:gambling_debts\"");
            }
            else if (_secret != null)
            {
                args.Reference(ScriptReferenceKind.Secret, _secret);
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Intrigue == null)
            {
                return ConditionResult.Fail("intrigue is not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            return ConditionResult.Of(context.Intrigue.KnowsSecret(hero, _secret), $"no known secret of {hero}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_secret}Needs a secret of {HERO}", false, ("HERO", IntrigueArgsCheck.Scope(_scope)));
    }

    /// <summary>
    /// The player's crime rating with the scoped hero's faction is at least this much (C21), e.g. to offer "clear my name".
    /// &lt;Condition type="crime_at_least" value="10" scope="target"/&gt;
    /// </summary>
    [LoaCondition("crime_at_least")]
    public sealed class CrimeAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly float _value;
        private readonly string? _scope;

        public CrimeAtLeastCondition(ScriptArgs args)
        {
            _value = args.RequireFloat("value");
            _scope = args.Scope();
            if (_value < 0 && !args.HasErrors)
            {
                args.Error("value must be 0 or more");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Intrigue == null)
            {
                return ConditionResult.Fail("intrigue is not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            if (!context.Intrigue.TryGetCrime(hero, out var crime, out reason))
            {
                return ConditionResult.Fail(reason);
            }

            return ConditionResult.Of(crime >= _value, $"crime with {hero}'s faction is {crime:0.#}, below {_value:0.#}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_crime}Needs {VALUE} crime with {HERO}'s faction", false,
                ("VALUE", _value.ToString("0.#", CultureInfo.InvariantCulture)), ("HERO", IntrigueArgsCheck.Scope(_scope)));
    }
}
