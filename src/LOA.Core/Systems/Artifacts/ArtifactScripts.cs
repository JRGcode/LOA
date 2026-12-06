using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Systems.Artifacts
{
    /// <summary>
    /// Gives the player an artifact (C12). A unique one the player already holds is skipped; any other makes a
    /// new artifact with a generated name and rolled bonuses. It goes to storage, not a slot.
    /// &lt;Effect type="give_artifact" artifact="loa:wolf_helm"/&gt;
    /// </summary>
    [LoaEffect("give_artifact")]
    public sealed class GiveArtifactEffect : IEffect, IDescribedScript
    {
        private readonly string _artifact;

        public GiveArtifactEffect(ScriptArgs args)
        {
            _artifact = args.Require("artifact");
            if (_artifact.Length > 0 && !ContentIds.IsValid(_artifact))
            {
                args.Error($"artifact=\"{_artifact}\" must be an artifact id, e.g. \"loa:wolf_helm\"");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Artifacts == null)
            {
                return EffectResult.Skipped("artifacts are not set up in this context");
            }

            var result = context.Artifacts.Grant(_artifact, context.SourceId);
            return result.Ok
                ? EffectResult.Done($"gave {result.Artifact!.Id} ({context.Artifacts.NameOf(result.Artifact)}) from {_artifact}")
                : EffectResult.Skipped($"could not give {_artifact}: {result.Failure}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_artifact}Gain {ARTIFACT}", true, ("ARTIFACT", "@artifact:" + _artifact));
    }

    /// <summary>
    /// Gives the player a new artifact of a random type with rolled bonuses: common, or famed or masterwork by the
    /// given chances. It goes to storage, not a slot.
    /// &lt;Effect type="give_random_artifact" [famedChance="0.2"] [masterworkChance="0.05"]/&gt;
    /// </summary>
    [LoaEffect("give_random_artifact")]
    public sealed class GiveRandomArtifactEffect : IEffect, IDescribedScript
    {
        private readonly float _famedChance;
        private readonly float _masterworkChance;

        public GiveRandomArtifactEffect(ScriptArgs args)
        {
            _famedChance = args.OptionalFloat("famedChance") ?? 0f;
            _masterworkChance = args.OptionalFloat("masterworkChance") ?? 0f;
            if (_famedChance < 0f || _masterworkChance < 0f || _famedChance + _masterworkChance > 1f)
            {
                args.Error("the rarity chances must be non-negative and sum to at most 1");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Artifacts == null)
            {
                return EffectResult.Skipped("artifacts are not set up in this context");
            }

            var result = context.Artifacts.GrantRandom(_famedChance, _masterworkChance, context.SourceId);
            return result.Ok
                ? EffectResult.Done($"gave {result.Artifact!.Id} ({context.Artifacts.NameOf(result.Artifact)}), {result.Artifact.Rarity}")
                : EffectResult.Skipped($"could not give a random artifact: {result.Failure}");
        }

        public ScriptLine? Describe(ScriptContext context) => _famedChance + _masterworkChance <= 0f
            ? new ScriptLine("{=loa_fx_random_artifact}Gain a common artifact", true)
            : new ScriptLine("{=loa_fx_random_artifact_chance}Gain an artifact ({CHANCE} chance it is famed or better)", true,
                ("CHANCE", (_famedChance + _masterworkChance).ToString("P0", System.Globalization.CultureInfo.CurrentCulture)));
    }

    /// <summary>
    /// Holds when the player holds an artifact made from this content, or with equipped="true" has one in its slot.
    /// &lt;Condition type="has_artifact" artifact="loa:wolf_helm" [equipped="true"]/&gt;
    /// </summary>
    [LoaCondition("has_artifact")]
    public sealed class HasArtifactCondition : ICondition, IDescribedScript
    {
        private readonly string _artifact;
        private readonly bool _equipped;

        public HasArtifactCondition(ScriptArgs args)
        {
            _artifact = args.Require("artifact");
            var equipped = args.Optional("equipped");
            if (equipped != null && equipped != "true" && equipped != "false")
            {
                args.Error($"equipped=\"{equipped}\" must be true or false");
            }

            _equipped = equipped == "true";
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Artifacts == null)
            {
                return ConditionResult.Fail("artifacts are not set up in this context");
            }

            var held = context.Artifacts.Owned.Where(a => a.TemplateId == _artifact).ToList();
            var holds = _equipped ? held.Any(a => a.Equipped) : held.Count > 0;
            return ConditionResult.Of(holds, $"the player {(holds ? "has" : "has no")} {_artifact}{(_equipped ? " equipped" : string.Empty)}");
        }

        public ScriptLine? Describe(ScriptContext context) => _equipped
            ? new ScriptLine("{=loa_cond_artifact_equipped}Needs {ARTIFACT} equipped", false, ("ARTIFACT", "@artifact:" + _artifact))
            : new ScriptLine("{=loa_cond_artifact}Needs {ARTIFACT}", false, ("ARTIFACT", "@artifact:" + _artifact));
    }

    /// <summary>
    /// Holds when the player holds at least this many artifacts of any kind, or with equipped="true" has that many in
    /// their slots (C18). For content about artifacts in general, such as a rival claiming one.
    /// &lt;Condition type="artifacts_at_least" value="1" [equipped="true"]/&gt;
    /// </summary>
    [LoaCondition("artifacts_at_least")]
    public sealed class ArtifactsAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly int _value;
        private readonly bool _equipped;

        public ArtifactsAtLeastCondition(ScriptArgs args)
        {
            _value = args.RequireInt("value");
            var equipped = args.Optional("equipped");
            if (equipped != null && equipped != "true" && equipped != "false")
            {
                args.Error($"equipped=\"{equipped}\" must be true or false");
            }

            _equipped = equipped == "true";
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Artifacts == null)
            {
                return ConditionResult.Fail("artifacts are not set up in this context");
            }

            var count = context.Artifacts.Owned.Count(a => !_equipped || a.Equipped);
            return ConditionResult.Of(count >= _value, $"the player has {count} artifact(s){(_equipped ? " equipped" : string.Empty)}, needs {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) => _equipped
            ? new ScriptLine("{=loa_cond_artifacts_equipped}Needs {VALUE} artifact(s) equipped", false, ("VALUE", _value.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            : new ScriptLine("{=loa_cond_artifacts}Needs {VALUE} artifact(s)", false, ("VALUE", _value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }
}
