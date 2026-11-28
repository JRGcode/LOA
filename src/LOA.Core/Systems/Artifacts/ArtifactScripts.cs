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
    public sealed class GiveArtifactEffect : IEffect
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
    }

    /// <summary>
    /// Holds when the player holds an artifact made from this content, or with equipped="true" has one in its slot.
    /// &lt;Condition type="has_artifact" artifact="loa:wolf_helm" [equipped="true"]/&gt;
    /// </summary>
    [LoaCondition("has_artifact")]
    public sealed class HasArtifactCondition : ICondition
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
    }
}
