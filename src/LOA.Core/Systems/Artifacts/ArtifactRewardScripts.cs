using System;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Services.Scripting.Builtins;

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
        private readonly string[] _upgradeFlags;
        private readonly string[] _upgradeArtifacts;
        private readonly int? _upgradeAtLeast;

        public GiveArtifactByFlagsEffect(ScriptArgs args)
        {
            _flags = FlagTally.Read(args, "flags");
            _artifacts = ReadArtifacts(args.Require("artifacts"));
            _upgradeFlags = FlagTally.Read(args, "upgradeFlags", required: false);
            _upgradeArtifacts = ReadArtifacts(args.Optional("upgradeArtifacts"));
            _upgradeAtLeast = args.OptionalInt("upgradeAtLeast");
            if (_artifacts.Length != _flags.Length + 1 || _artifacts.Any(artifact => !ContentIds.IsValid(artifact)))
            {
                args.Error("needs one more artifact id than flags, in ascending reward order");
            }

            if ((_upgradeAtLeast.HasValue || _upgradeFlags.Length > 0 || _upgradeArtifacts.Length > 0) &&
                (_upgradeAtLeast == null || _upgradeAtLeast < 1 || _upgradeAtLeast > _upgradeFlags.Length ||
                    _upgradeArtifacts.Length != _artifacts.Length || _upgradeArtifacts.Any(artifact => !ContentIds.IsValid(artifact))))
            {
                args.Error("upgraded rewards need upgradeFlags, upgradeAtLeast and a matching upgradeArtifacts list");
            }

            foreach (var artifact in _artifacts.Concat(_upgradeArtifacts).Distinct())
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

        private static string[] ReadArtifacts(string? value) =>
            value?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>();

        private string SelectedArtifact(ScriptContext context)
        {
            var count = FlagTally.Count(context, _flags);
            return _upgradeAtLeast is int minimum && FlagTally.Count(context, _upgradeFlags) >= minimum
                ? _upgradeArtifacts[count] : _artifacts[count];
        }
    }
}
