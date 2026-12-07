using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Systems.Artifacts;
using LOA.Systems.Events;
using TaleWorlds.Localization;

namespace LOA.Systems.Contracts
{
    internal static class ScholarReceiptWindow
    {
        internal static void Offer()
        {
            var state = LoaServices.ContractState;
            var behavior = EventsBehavior.Current;
            if (state.ScholarReceipts.Count == 0 || behavior == null || behavior.Pending != null || behavior.IsShowing
                || !EventsBehavior.CanShow(out _))
            {
                return;
            }

            var (id, giver) = state.ScholarReceipts[0];
            var artifacts = LoaServices.Artifacts;
            var artifact = artifacts.Find(id);
            if (artifact == null)
            {
                state.AcknowledgeScholarReceipt(id);
                return;
            }

            var pending = LoaServices.Events.PrepareById("loa:scholar_reward", null, "scholar_receipt", null, null, force: true, out var reason);
            if (pending == null)
            {
                state.AcknowledgeScholarReceipt(id);
                Bands.CampMenu.Message(ArtifactTexts.Found(artifact, artifacts));
                LoaLog.Warn(ContractService.SystemName, $"Could not show the scholar reward: {reason}");
                return;
            }

            pending.TextVariables = new Dictionary<string, string>
            {
                ["SCHOLAR"] = ContractTexts.HeroName(giver).ToString(),
                ["ARTIFACT"] = artifacts.NameOf(artifact),
                ["RARITY"] = ArtifactTexts.RarityName(artifact.Rarity),
                ["DESCRIPTION"] = ArtifactTexts.Description(artifact, artifacts),
                ["BONUSES"] = ArtifactTexts.Bonuses(ArtifactService.BonusesOf(artifact)),
            };
            pending.PreviewArt = artifacts.ArtOf(artifact).Concat(new[] { ArtifactService.DefaultArt }).ToArray();
            pending.PreviewRing = art => artifacts.RingOf(artifact, art);
            pending.AfterResolve = _ => state.AcknowledgeScholarReceipt(id);
            behavior.Offer(pending, out _);
        }
    }
}
