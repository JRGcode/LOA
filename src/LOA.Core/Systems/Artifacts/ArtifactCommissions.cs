using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Bands;
using LOA.Systems.Events;
using TaleWorlds.Localization;

namespace LOA.Systems.Artifacts
{
    internal static class ArtifactCommissions
    {
        private const double OfferInterval = 35;
        private const string Traveler = "traveler";
        private static ArtifactCommissionState State => LoaServices.ArtifactCommissions;

        internal static bool Enabled => ArtifactsBehavior.Running && LoaServices.Settings.ArtifactCommissionsEnabled;

        internal static IReadOnlyList<ArtifactCommissionRequest> Requests()
        {
            State.ExpireRequests(LoaServices.Clock.Now);
            var party = new HashSet<string>(CampaignCommissionHeroes.Eligible(), StringComparer.Ordinal);
            State.Requests.RemoveAll(request => Profile(request) == null
                || (request.TavernTownId == null ? !party.Contains(request.HeroId)
                    : CampaignCommissionHeroes.WandererTown(request.HeroId) != request.TavernTownId));
            return Enabled ? State.Requests : Array.Empty<ArtifactCommissionRequest>();
        }

        internal static void Tick()
        {
            var now = LoaServices.Clock.Now;
            State.ExpireRequests(now);
            var trip = State.Active;
            if (trip == null)
            {
                if (!Enabled || !EventsBehavior.CanShow(out _))
                {
                    return;
                }

                if (State.NextOfferDay < 0)
                {
                    State.NextOfferDay = now + 3;
                }
                else if (now >= State.NextOfferDay)
                {
                    State.NextOfferDay = now + (QueuePartyRequest() ? OfferInterval : 1);
                }

                return;
            }

            if (State.ReturnedArtifact is ArtifactInstance returned)
            {
                if (Enabled)
                {
                    OfferReturn(trip, returned);
                }

                return;
            }

            trip.Tick(now, !Enabled || CampaignCommissionHeroes.IsCaptive(trip.HeroId));
            if (!CampaignCommissionHeroes.IsExpeditionTraveler(trip.HeroId, trip.ReturnTownId))
            {
                if (trip.TravelerAway)
                {
                    CampaignCommissionHeroes.ReleaseOutsideClan(trip.HeroId, trip.ReturnTownId);
                }

                FinishTrip();
                CampMenu.Message(Text("{=loa_commission_lost}{TRAVELER}'s artifact expedition has ended. The expedition funds are lost.", trip));
                return;
            }

            if (trip.Paused)
            {
                return;
            }

            // Trips from before the roster change can already be in progress. Only remove a traveler actually in the main party.
            if (trip.ReturnTownId == null && !trip.TravelerAway && !trip.ReadyToReturn)
            {
                trip.TravelerAway = CampaignCommissionHeroes.TryDepart(trip.HeroId);
            }

            if (trip.AwaitingDilemma)
            {
                OfferDilemma(trip);
            }
            else if (trip.ReadyToReturn && (!trip.TravelerAway || (trip.ReturnTownId is string town
                ? CampaignCommissionHeroes.TryReturnWanderer(trip.HeroId, town)
                : CampaignCommissionHeroes.TryReturn(trip.HeroId))))
            {
                PrepareReturn(trip);
            }
        }

        internal static bool QueuePartyRequest(string? templateId = null)
        {
            var requests = Requests();
            var candidates = CampaignCommissionHeroes.Eligible().Where(hero => requests.All(request => request.HeroId != hero)).ToArray();
            return candidates.Length > 0 && QueueRequest(candidates[LoaServices.Random.Next(candidates.Length)], null, templateId);
        }

        internal static void OfferFromTavern(string heroId, string townId) => QueueRequest(heroId, townId, null);

        private static bool QueueRequest(string heroId, string? townId, string? templateId)
        {
            var requests = Requests();
            var available = townId == null ? CampaignCommissionHeroes.Eligible().Contains(heroId)
                : CampaignCommissionHeroes.WandererTown(heroId) == townId;
            if (!Enabled || !available || requests.Count >= ArtifactCommissionState.RequestLimit || State.Active?.HeroId == heroId
                || requests.Any(request => request.HeroId == heroId))
            {
                return false;
            }

            var profiles = LoaServices.Content?.ArtifactCommissions.Entries.Select(e => e.Value)
                .Where(template => templateId == null || template.Id == templateId).ToArray();
            if (profiles == null || profiles.Length == 0)
            {
                return false;
            }

            var profile = profiles[LoaServices.Random.Next(profiles.Length)];
            LoaServices.World.TryGetSkill(heroId, profile.Skill, out var skill);
            State.Requests.Add(new ArtifactCommissionRequest(profile.Id, heroId, townId, Math.Max(0, Math.Min(300, skill)),
                LoaServices.Clock.Now + CampaignCommissionHeroes.DaysInWeek));
            return true;
        }

        internal static ArtifactCommissionTemplate? Profile(ArtifactCommissionRequest request) =>
            LoaServices.Content?.ArtifactCommissions.Find(request.TemplateId);

        internal static TextObject? FundBlocker(ArtifactCommissionRequest request)
        {
            if (!Enabled || request.ExpiresDay <= LoaServices.Clock.Now || !State.Requests.Contains(request)
                || Profile(request) is not ArtifactCommissionTemplate profile)
            {
                return new TextObject("{=loa_commission_unavailable}This request is no longer available.");
            }

            if (State.Active != null)
            {
                return new TextObject("{=loa_commission_busy}An expedition is already underway.");
            }

            if (LoaServices.World.MainHeroId is not string player || LoaServices.World.GetGold(player) < ArtifactExpedition.Quote(profile, request.Skill))
            {
                return new TextObject("{=loa_commission_need_gold}You need more gold to fund this expedition.");
            }

            var available = request.TavernTownId == null
                ? CampaignCommissionHeroes.Eligible().Contains(request.HeroId)
                : CampaignCommissionHeroes.WandererTown(request.HeroId) == request.TavernTownId;
            return available ? null : new TextObject("{=loa_commission_traveler_unavailable}The traveler is currently unavailable.");
        }

        internal static void Decline(ArtifactCommissionRequest request) => State.Requests.Remove(request);

        internal static void Accept(ArtifactCommissionRequest request)
        {
            try
            {
                var blocker = FundBlocker(request);
                var profile = Profile(request);
                if (blocker != null || profile == null)
                {
                    if (blocker != null)
                    {
                        CampMenu.Message(blocker);
                    }
                    return;
                }

                var now = LoaServices.Clock.Now;
                var town = request.TavernTownId == null ? null : CampaignCommissionHeroes.WandererTown(request.HeroId);
                var trip = new ArtifactExpedition(profile.Id, request.HeroId, profile.Type, profile.Target, profile.Days,
                    request.Skill, profile.Dilemmas, now) { ReturnTownId = town };
                var departed = town == null ? CampaignCommissionHeroes.TryDepart(trip.HeroId)
                    : CampaignCommissionHeroes.TryDepartWanderer(trip.HeroId, town);
                if (!departed)
                {
                    CampMenu.Message(Text("{=loa_commission_cannot_depart_traveler}{TRAVELER} can't set out right now.", trip));
                    return;
                }

                trip.TravelerAway = true;
                State.Active = trip;
                State.Requests.Remove(request);
                LoaServices.World.ChangeGold(LoaServices.World.MainHeroId!, -ArtifactExpedition.Quote(profile, request.Skill));
                CampMenu.Message(Text("{=loa_commission_departed}{TRAVELER} has set out in search of a {TYPE}.", trip));
            }
            catch (Exception ex)
            {
                LoaLog.Error(ArtifactService.SystemName, "Could not fund the artifact expedition", ex);
            }
        }

        private static void OfferDilemma(ArtifactExpedition trip)
        {
            var behavior = EventsBehavior.Current;
            if (behavior == null || behavior.Pending != null || behavior.IsShowing)
            {
                return;
            }

            var index = trip.Outcomes.Count;
            var step = trip.Dilemmas[index];
            if (!LoaServices.Events.Exists(step.EventId))
            {
                LoaLog.Warn(ArtifactService.SystemName, $"Missing dilemma {step.EventId} for {trip.TemplateId}; skipped without changing quality");
                trip.Outcomes.Add(0);
                return;
            }

            var heroes = new Dictionary<string, string>(StringComparer.Ordinal) { [Traveler] = trip.HeroId };
            var pending = LoaServices.Events.PrepareById(step.EventId, null, "artifact_commission", heroes, null, force: true, out var reason);
            if (pending == null)
            {
                LoaLog.Warn(ArtifactService.SystemName, $"Could not prepare dilemma {step.EventId}: {reason}");
                trip.Outcomes.Add(0);
                return;
            }

            pending.StillAvailable = () => Enabled && ReferenceEquals(State.Active, trip) && trip.Outcomes.Count == index
                && CampaignCommissionHeroes.IsExpeditionTraveler(trip.HeroId, trip.ReturnTownId) && !CampaignCommissionHeroes.IsCaptive(trip.HeroId);
            pending.AfterResolve = outcome => trip.Outcomes.Add(outcome.HadCheck ? (outcome.Success ? 2 : -2)
                : outcome.OptionId == "fund" ? 1 : -1);
            behavior.Offer(pending, out _);
        }

        private static void PrepareReturn(ArtifactExpedition trip)
        {
            trip.TravelerAway = false;
            var rarity = trip.RollRarity(LoaServices.Random);
            var source = Text("{=loa_commission_source}Expedition led by {TRAVELER}", trip).ToString();
            var result = LoaServices.Artifacts.RollCommission(trip.Type, rarity, source);
            if (result.Artifact == null)
            {
                FinishTrip();
                LoaLog.Warn(ArtifactService.SystemName, $"Commission {trip.TemplateId} could not grant type {trip.Type}: {result.Failure}");
                CampMenu.Message(Text("{=loa_commission_empty}{TRAVELER} returned without the promised artifact.", trip));
                return;
            }

            State.ReturnedArtifact = result.Artifact;
            OfferReturn(trip, result.Artifact);
        }

        private static void OfferReturn(ArtifactExpedition trip, ArtifactInstance artifact)
        {
            var behavior = EventsBehavior.Current;
            if (behavior == null || behavior.Pending != null || behavior.IsShowing)
            {
                return;
            }

            var heroes = new Dictionary<string, string>(StringComparer.Ordinal) { [Traveler] = trip.HeroId };
            var pending = LoaServices.Events.PrepareById("loa:commission_return", null, "artifact_commission", heroes, null, force: true, out var reason);
            var artifacts = LoaServices.Artifacts;
            if (pending == null)
            {
                LoaLog.Warn(ArtifactService.SystemName, $"Could not prepare commission return; kept the reward: {reason}");
                ResolveReturn(artifact, null);
                return;
            }

            var quote = artifacts.SellPrice(artifact);
            var bonuses = ArtifactTexts.Bonuses(ArtifactService.BonusesOf(artifact));
            var fame = ArtifactRarities.Fame(artifact.Rarity);
            if (fame > 0)
            {
                bonuses += (bonuses.Length == 0 ? string.Empty : "\n")
                    + new TextObject("{=loa_commission_return_fame}Prestige per day while equipped +{AMOUNT}")
                        .SetTextVariable("AMOUNT", fame.ToString(System.Globalization.CultureInfo.CurrentCulture)).ToString();
            }

            pending.TextVariables = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["TRAVELER"] = CampaignCommissionHeroes.Name(trip.HeroId),
                ["ARTIFACT"] = artifacts.NameOf(artifact),
                ["RARITY"] = ArtifactTexts.RarityName(artifact.Rarity),
                ["DESCRIPTION"] = ArtifactTexts.Description(artifact, artifacts),
                ["BONUSES"] = bonuses,
                ["PRICE"] = quote.ToString("N0", System.Globalization.CultureInfo.CurrentCulture),
            };
            pending.PreviewArt = artifacts.ArtOf(artifact).Concat(new[] { ArtifactService.DefaultArt }).ToArray();
            pending.PreviewRing = art => artifacts.RingOf(artifact, art);
            pending.StillAvailable = () => Enabled && ReferenceEquals(State.ReturnedArtifact, artifact);
            pending.AfterResolve = outcome => ResolveReturn(artifact, outcome.OptionId == "sell" ? (int?)quote : null);
            behavior.Offer(pending, out _);
        }

        private static void ResolveReturn(ArtifactInstance artifact, int? quotedPrice)
        {
            if (!ReferenceEquals(State.ReturnedArtifact, artifact))
            {
                return;
            }

            var result = State.ResolveReturn(LoaServices.Artifacts, artifact, quotedPrice);
            if (result.Ok)
            {
                FinishTrip();
            }
            else
            {
                LoaLog.Warn(ArtifactService.SystemName, $"Could not resolve commission reward {artifact.Id}: {result.Failure}");
            }
        }

        private static void FinishTrip()
        {
            State.Active = null;
            State.ReturnedArtifact = null;
            State.NextOfferDay = LoaServices.Clock.Now + OfferInterval;
        }

        internal static TextObject Text(string value, ArtifactExpedition trip)
        {
            var text = new TextObject(value);
            text.SetTextVariable("TRAVELER", CampaignCommissionHeroes.Name(trip.HeroId));
            text.SetTextVariable("TYPE", new TextObject(LoaServices.Artifacts.FindType(trip.Type)?.Name ?? "{=loa_commission_unknown_type}artifact"));
            text.SetTextVariable("RARITY", ArtifactTexts.RarityName(trip.Target));
            return text;
        }
    }
}
