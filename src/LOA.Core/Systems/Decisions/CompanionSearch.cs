using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;

namespace LOA.Systems.Decisions
{
    public interface ICompanionSearchWorld
    {
        string? SearchTownId { get; }
        bool HasCompanionSlot { get; }
        IReadOnlyList<string> UnusedWandererTemplates();
        string? CreateProspect(string templateId, string archetypeName, IReadOnlyDictionary<string, int> skills, int age);
        bool ProspectHere(string heroId);
        bool PickProspect(IReadOnlyList<string> candidates, Func<string, bool> hire);
        bool RecruitWanderer(string heroId, bool paid);
    }

    public sealed class CompanionSearchState
    {
        public string? Town { get; private set; }
        public double Expires { get; private set; }
        public List<string> Candidates { get; } = new List<string>();
        public bool Active(double now) => Town != null && Expires > now && Candidates.Count > 0;

        public void Open(string town, double expires)
        {
            Town = town;
            Expires = expires;
            Candidates.Clear();
        }

        public void Close()
        {
            Town = null;
            Expires = 0;
            Candidates.Clear();
        }

        public List<string> Save() => Town == null || Candidates.Count == 0 ? new List<string>()
            : new List<string> { FormattableString.Invariant($"{Town}|{Expires:R}") }.Concat(Candidates).ToList();

        public bool Load(List<string>? lines)
        {
            Close();
            if (lines == null || lines.Count == 0)
            {
                return true;
            }

            var header = lines[0].Split('|');
            if (header.Length != 2 || header[0].Length == 0 || lines.Count < 2 || lines.Count > 4
                || !double.TryParse(header[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var expires)
                || double.IsNaN(expires) || double.IsInfinity(expires)
                || lines.Skip(1).Any(id => string.IsNullOrWhiteSpace(id) || id.Contains("|"))
                || lines.Skip(1).Distinct(StringComparer.Ordinal).Count() != lines.Count - 1)
            {
                return false;
            }

            Open(header[0], expires);
            Candidates.AddRange(lines.Skip(1));
            return true;
        }
    }

    public sealed class CompanionSearchService
    {
        public const int CandidateCount = 3;
        public const int OfferDays = 7;
        private readonly CompanionSearchState _state;
        private readonly ContentRegistry<CompanionArchetype> _archetypes;
        private readonly ICompanionSearchWorld _world;
        private readonly IGameClock _clock;
        private readonly IRandom _random;

        public CompanionSearchService(CompanionSearchState state, ContentRegistry<CompanionArchetype> archetypes, ICompanionSearchWorld world, IGameClock clock, IRandom random)
        {
            _state = state;
            _archetypes = archetypes;
            _world = world;
            _clock = clock;
            _random = random;
        }

        public bool HasShortlist => _state.Active(_clock.Now);
        public bool CanSearch => !HasShortlist && _world.SearchTownId != null && _world.HasCompanionSlot
            && _archetypes.Count >= CandidateCount && _world.UnusedWandererTemplates().Count >= CandidateCount;
        public bool CanReview => HasShortlist && _world.SearchTownId == _state.Town && _world.HasCompanionSlot
            && _state.Candidates.Any(_world.ProspectHere);

        public bool Invite()
        {
            var town = _world.SearchTownId;
            if (HasShortlist || town == null || !_world.HasCompanionSlot)
            {
                return false;
            }

            var archetypes = _archetypes.Entries.Select(e => e.Value).ToList();
            var templates = _world.UnusedWandererTemplates().Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToList();
            if (archetypes.Count < CandidateCount || templates.Count < CandidateCount)
            {
                return false;
            }

            _state.Open(town, _clock.Now + OfferDays);
            for (var index = 0; index < CandidateCount; index++)
            {
                var archetype = Draw(archetypes);
                var skills = archetype.Skills.ToDictionary(s => s.Skill, s => _random.Next(s.Min, s.Max + 1), StringComparer.OrdinalIgnoreCase);
                var prospect = _world.CreateProspect(Draw(templates), archetype.Name, skills, _random.Next(23, 43));
                if (prospect != null)
                {
                    _state.Candidates.Add(prospect);
                }
            }

            return Review();
        }

        public bool Review()
        {
            if (!CanReview)
            {
                return false;
            }

            return _world.PickProspect(_state.Candidates.Where(_world.ProspectHere).ToList(), Hire);
        }

        private bool Hire(string id)
        {
            if (!CanReview || !_state.Candidates.Contains(id) || !_world.RecruitWanderer(id, paid: true))
            {
                return false;
            }

            _state.Close();
            return true;
        }

        private T Draw<T>(List<T> candidates)
        {
            var index = _random.Next(candidates.Count);
            var candidate = candidates[index];
            candidates.RemoveAt(index);
            return candidate;
        }
    }
}
