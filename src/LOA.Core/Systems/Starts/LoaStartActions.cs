using System.Collections.Generic;
using LOA.Services;

namespace LOA.Systems.Starts
{
    /// <summary>The start's hand-outs through LOA's own services (bands, artifacts, camp, events and chains).</summary>
    internal sealed class LoaStartActions : IStartActions
    {
        public string? GiveBand(string templateId, string source)
        {
            var template = LoaServices.Content?.Bands.Find(templateId);
            if (template == null)
            {
                return "no such band";
            }

            var result = LoaServices.Bands.Give(template, source);
            return result.Ok ? null : result.Failure.ToString();
        }

        public string? GrantArtifact(string templateId, string source)
        {
            var artifacts = LoaServices.Artifacts;
            var result = artifacts.Grant(templateId, source);
            if (!result.Ok)
            {
                return result.Failure.ToString();
            }

            if (result.Artifact != null)
            {
                // Equipping fails quietly when the slot is taken or artifacts are off; it stays stored.
                artifacts.Equip(result.Artifact.Id);
            }

            return null;
        }

        public string? GrantLeveledTrait(string traitId)
        {
            var traits = LoaServices.LeveledTraitsOrNull;
            if (traits == null)
            {
                return "leveled traits are not loaded";
            }

            if (traits.Find(traitId) == null)
            {
                return "no such leveled trait";
            }

            // Grant is false when the hero already owns it, which is no failure.
            traits.Grant(traitId);
            return traits.Owns(traitId) ? null : "the trait could not be granted";
        }

        public string? ChoosePurpose(string purposeId)
        {
            var result = LoaServices.Camp.ChoosePurpose(purposeId);
            return result.Ok ? null : result.Failure.ToString();
        }

        public string? ScheduleEvent(string eventId, int days, IReadOnlyDictionary<string, string> heroes) =>
            LoaServices.Events.Schedule(eventId, days, null, heroes.Count == 0 ? null : heroes, null, out var reason) ? null : reason;

        public void OnStartChosen(string startId, IReadOnlyDictionary<string, string> heroes) =>
            LoaServices.Chains.OnStartChosen(startId, heroes.Count == 0 ? null : heroes);

        public bool IsChainRunning(string chainId) => LoaServices.Chains.IsRunning(chainId);

        public string? StartChain(string chainId, IReadOnlyDictionary<string, string> heroes) =>
            LoaServices.Chains.Start(chainId, heroes.Count == 0 ? null : heroes, null, false, out var reason) ? null : reason;
    }
}
