using System;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.State;

namespace LOA.Systems.Artifacts
{
    [LoaCondition("artifacts_available")]
    public sealed class ArtifactsAvailableCondition : ICondition, IDescribedScript
    {
        public ArtifactsAvailableCondition(ScriptArgs args) { }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(context.Artifacts?.Enabled == true, "artifacts are switched off");

        public ScriptLine Describe(ScriptContext context) => new ScriptLine("{=loa_cond_artifacts_enabled}Requires Artifacts in Mod Options", false);
    }

    [LoaEffect("give_artifact_by_flags")]
    public sealed class GiveArtifactByFlagsEffect : IEffect, IDescribedScript
    {
        private readonly string[] _flags;
        private readonly string[] _artifacts;

        public GiveArtifactByFlagsEffect(ScriptArgs args)
        {
            _flags = args.Require("flags").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            _artifacts = args.Require("artifacts").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (_flags.Length == 0 || _flags.Any(flag => !FlagStore.IsValidName(flag)) || _flags.Distinct().Count() != _flags.Length
                || _artifacts.Length != _flags.Length + 1 || _artifacts.Any(artifact => !ContentIds.IsValid(artifact)))
            {
                args.Error("needs distinct flags and one more artifact id than flags, in ascending reward order");
            }

            foreach (var artifact in _artifacts)
            {
                args.Reference(ScriptReferenceKind.Artifact, artifact);
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var artifact = SelectedArtifact(context);
            return context.Artifacts?.Grant(artifact, context.SourceId).Ok == true
                ? EffectResult.Done($"gave {artifact}") : EffectResult.Skipped($"could not give {artifact}");
        }

        public ScriptLine Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_artifact}Gain {ARTIFACT}", true, ("ARTIFACT", "@artifact:" + SelectedArtifact(context)));

        private string SelectedArtifact(ScriptContext context) =>
            _artifacts[_flags.Count(flag => context.Flags?.Has(flag, context.Clock.Now) == true)];
    }
}
