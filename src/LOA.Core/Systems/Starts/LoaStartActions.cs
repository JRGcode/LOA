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

        public string? ChoosePurpose(string purposeId)
        {
            var result = LoaServices.Camp.ChoosePurpose(purposeId);
            return result.Ok ? null : result.Failure.ToString();
        }

        public string? ScheduleEvent(string eventId, int days) =>
            LoaServices.Events.Schedule(eventId, days, null, null, null, out var reason) ? null : reason;

        public void OnStartChosen(string startId) => LoaServices.Chains.OnStartChosen(startId);

        public bool IsChainRunning(string chainId) => LoaServices.Chains.IsRunning(chainId);

        public string? StartChain(string chainId) =>
            LoaServices.Chains.Start(chainId, null, null, false, out var reason) ? null : reason;
    }
}
