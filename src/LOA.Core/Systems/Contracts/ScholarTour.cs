using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;

namespace LOA.Systems.Contracts
{
    internal static class ScholarRoute
    {
        internal const int StopCount = 3;

        internal static IReadOnlyList<string> Pick(string origin, int tier, IReadOnlyList<(string Town, string Culture)> towns,
            Func<string, string, float?> distance, IRandom random)
        {
            var route = new List<string>();
            var usedCultures = new HashSet<string>(StringComparer.Ordinal);
            return AddStop(origin) ? route : Array.Empty<string>();

            bool AddStop(string from)
            {
                if (route.Count == StopCount)
                {
                    return distance(from, origin) != null;
                }

                var eligible = towns.Where(t => t.Town != origin && !usedCultures.Contains(t.Culture))
                    .Select(t => (t.Town, t.Culture, Distance: distance(from, t.Town)))
                    .Where(t => t.Distance.HasValue).OrderBy(t => t.Distance).ThenBy(t => t.Town, StringComparer.Ordinal).ToList();
                if (eligible.Count == 0)
                {
                    return false;
                }

                var preferred = (eligible.Count - 1) * Math.Max(0, Math.Min(2, tier - 1)) / 2;
                // Draw from nearby stops at low tiers and progressively farther stops at high tiers.
                var offset = random.Next(Math.Min(5, eligible.Count));
                preferred = Math.Max(0, Math.Min(eligible.Count - 1, preferred + offset - (tier > 1 ? 2 : 0)));
                foreach (var stop in eligible.Select((t, i) => (Town: t, Rank: Math.Abs(i - preferred))).OrderBy(t => t.Rank))
                {
                    route.Add(stop.Town.Town);
                    usedCultures.Add(stop.Town.Culture);
                    if (AddStop(stop.Town.Town))
                    {
                        return true;
                    }

                    route.RemoveAt(route.Count - 1);
                    usedCultures.Remove(stop.Town.Culture);
                }

                return false;
            }
        }
    }

    public sealed partial class ContractService
    {
        private IReadOnlyList<string> PickScholarRoute(string townId, int tier)
        {
            if (_world is not IContractCultureRoutes cultures)
            {
                return Array.Empty<string>();
            }

            var towns = _world.AllTowns().Where(t => t != townId && ContractState.IsSaveableId(t) && !_world.HostileToPlayer(t))
                .Select(t => (Town: t, Culture: cultures.TownCulture(t))).Where(t => !string.IsNullOrEmpty(t.Culture))
                .Select(t => (t.Town, t.Culture!)).ToList();
            return towns.Select(t => t.Item2).Distinct(StringComparer.Ordinal).Count() < ScholarRoute.StopCount
                ? Array.Empty<string>()
                : ScholarRoute.Pick(townId, tier, towns, (from, to) => TryRoute(from, to, out var length) ? length : (float?)null, _random);
        }

        private bool QueueScholarStop(ActiveContract contract, ContractTemplate template, double delay = 0)
        {
            if (template.Type != ContractType.ScholarTour || contract.Defeated >= contract.Itinerary.Count)
            {
                return false;
            }

            return ScheduleContractScene(contract, template.StopEventId, contract.Itinerary[contract.Defeated], delay);
        }

        private bool CollectStop(ActiveContract contract, ContractTemplate template)
        {
            if (template.Type != ContractType.ScholarTour || contract.Defeated >= contract.Itinerary.Count
                || (_world as IContractCultureRoutes)?.PlayerSettlementId != contract.Itinerary[contract.Defeated])
            {
                return false;
            }

            contract.Defeated++;
            _journal.Progress(contract);
            if (contract.Defeated < contract.Itinerary.Count)
            {
                QueueScholarStop(contract, template);
            }

            return true;
        }

        private bool ScheduleContractScene(ActiveContract contract, string? eventId, string? stop = null, double delay = 0)
        {
            if (eventId == null || _scripts?.Invoke(contract.TemplateId) is not { EventsEnabled: true, Events: not null } context)
            {
                return false;
            }

            context.SpawnOwner = contract.SpawnOwner;
            if (_world.HeroAlive(contract.GiverId))
            {
                context.SetScope(GiverScope, contract.GiverId);
            }

            context.SetSettlementScope(TownScope, contract.TownId);
            context.SetSettlementScope(TargetScope, contract.TargetId);
            if (stop != null)
            {
                context.SetSettlementScope("stop", stop);
            }

            return context.Events.Schedule(eventId, delay, context, out _);
        }

        private void RunSuccessEffects(ActiveContract contract, bool exceptional)
        {
            var artifacts = Template(contract.TemplateId)?.Type == ContractType.ScholarTour
                ? _scripts?.Invoke(contract.TemplateId)?.Artifacts : null;
            var ownedBefore = artifacts == null ? null : new HashSet<string>(artifacts.Owned.Select(a => a.Id), StringComparer.Ordinal);
            RunEffects(contract, t => exceptional && t.OnExceptional.Count > 0 ? t.OnExceptional : t.OnSuccess);

            if (ownedBefore != null && artifacts != null)
            {
                foreach (var granted in artifacts.Owned.Where(a => !ownedBefore.Contains(a.Id)))
                {
                    _state.AddScholarReceipt(granted.Id, contract.GiverId);
                }
            }
        }

        internal bool CanShowScene(ActiveContract contract, string eventId, string? playerTown)
        {
            if (_clock.Now >= contract.DueDay)
            {
                return false;
            }

            var template = Template(contract.TemplateId);
            if (template?.StopEventId == eventId)
            {
                if (template.Type == ContractType.VillageRescue)
                {
                    return contract.Defeated == 0 && playerTown == contract.TargetId;
                }

                // A house job's scene opens once its house has been visited, back in the town menu of that town.
                if (template.Type == ContractType.HouseJob)
                {
                    return contract.Defeated > 0 && playerTown == contract.TargetId;
                }

                return contract.Defeated < contract.Itinerary.Count && playerTown == contract.Itinerary[contract.Defeated];
            }

            return template?.PursuitEventId != eventId || contract.Pursuit == PursuitStage.Confronting;
        }
    }
}
