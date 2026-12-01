using System;
using System.Collections.Generic;
using System.Linq;
using CharacterCreator.Api;

namespace CharacterCreator.Creation
{
    /// <summary>What a plus or minus button changes.</summary>
    internal enum CreatorStatKind
    {
        Attribute,
        Focus,
        Skill,
    }

    /// <summary>
    /// The stats the player adds on the creator's right column, before any reach the hero. The age's free focus points,
    /// attribute points and skill levels are spent first; past them the points come from a panel's budget at its
    /// rates. Keyed by the attribute's or skill's string id, so tests need no game types. The caps (the
    /// game's most attribute and focus, the most skill) are passed in by the caller.
    /// </summary>
    internal sealed class CreatorStats
    {
        private readonly Dictionary<string, int> _attributes = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _focus = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _steps = new Dictionary<string, int>();

        /// <summary>Each skill step's skill, oldest first, so trimming takes the newest.</summary>
        private readonly List<string> _stepOrder = new List<string>();

        public int FreeFocus { get; private set; }

        public int FreeAttributes { get; private set; }

        /// <summary>The age's free skill levels.</summary>
        public int FreeSkillLevels { get; private set; }

        /// <summary>The free skill levels as whole steps of the current rates.</summary>
        public int FreeSteps => FreeSkillLevels / Rates.SkillStep;

        public CreatorStatRates Rates { get; private set; } = CreatorStatRates.Default;

        public int FocusTotal => _focus.Values.Sum();

        public int AttributeTotal => _attributes.Values.Sum();

        public int StepTotal => _steps.Values.Sum();

        /// <summary>The age's free points not yet used. They go to the hero unspent, as vanilla's age choice gives them.</summary>
        public int UnusedFocus => Math.Max(0, FreeFocus - FocusTotal);

        public int UnusedAttributes => Math.Max(0, FreeAttributes - AttributeTotal);

        /// <summary>The free skill levels not yet used. Unlike focus and attribute points, these are lost if unspent.</summary>
        public int UnusedSkillLevels => Math.Max(0, FreeSteps - StepTotal) * Rates.SkillStep;

        /// <summary>A panel's points can buy skill steps past the free ones.</summary>
        public bool CanBuySkills => Rates.SkillStepCost > 0;

        /// <summary>Skill levels can be added at all: there are free ones, or a panel sells them.</summary>
        public bool HasSkillLevels => FreeSteps > 0 || CanBuySkills;

        /// <summary>The panel points the plan costs.</summary>
        public int Cost =>
            Math.Max(0, FocusTotal - FreeFocus) * Rates.FocusCost
            + Math.Max(0, AttributeTotal - FreeAttributes) * Rates.AttributeCost
            + Math.Max(0, StepTotal - FreeSteps) * Rates.SkillStepCost;

        public int Added(CreatorStatKind kind, string id) => Map(kind).TryGetValue(id, out var n) ? n : 0;

        /// <summary>The levels a skill gains from bought steps.</summary>
        public int AddedLevels(string skillId) => Added(CreatorStatKind.Skill, skillId) * Rates.SkillStep;

        public void SetFree(int focus, int attributes, int skillLevels = 0)
        {
            FreeFocus = Math.Max(0, focus);
            FreeAttributes = Math.Max(0, attributes);
            FreeSkillLevels = Math.Max(0, skillLevels);
            TrimSteps();
        }

        public void SetRates(CreatorStatRates? rates)
        {
            Rates = rates ?? CreatorStatRates.Default;
            TrimSteps();
        }

        /// <summary>With no panel selling skill steps, only the free ones can stay: the last added go first.</summary>
        private void TrimSteps()
        {
            if (CanBuySkills)
            {
                return;
            }

            while (StepTotal > FreeSteps && _stepOrder.Count > 0)
            {
                var id = _stepOrder[_stepOrder.Count - 1];
                _stepOrder.RemoveAt(_stepOrder.Count - 1);
                if (_steps[id] == 1)
                {
                    _steps.Remove(id);
                }
                else
                {
                    _steps[id]--;
                }
            }
        }

        /// <summary>The panel points one more of this would cost now: 0 while free points last.</summary>
        public int NextCost(CreatorStatKind kind)
        {
            switch (kind)
            {
                case CreatorStatKind.Focus: return FocusTotal < FreeFocus ? 0 : Rates.FocusCost;
                case CreatorStatKind.Attribute: return AttributeTotal < FreeAttributes ? 0 : Rates.AttributeCost;
                default: return StepTotal < FreeSteps ? 0 : Rates.SkillStepCost;
            }
        }

        /// <summary>
        /// True when one more can be added: there is room under the cap (how many more the hero can take) and the
        /// budget covers the cost.
        /// </summary>
        public bool CanAdd(CreatorStatKind kind, string id, int room, int budget)
        {
            if (string.IsNullOrEmpty(id) || room <= 0)
            {
                return false;
            }

            if (kind == CreatorStatKind.Skill && !CanBuySkills && StepTotal >= FreeSteps)
            {
                return false;
            }

            return Cost + NextCost(kind) <= Math.Max(0, budget);
        }

        public bool TryAdd(CreatorStatKind kind, string id, int room, int budget)
        {
            if (!CanAdd(kind, id, room, budget))
            {
                return false;
            }

            var map = Map(kind);
            map[id] = Added(kind, id) + 1;
            if (kind == CreatorStatKind.Skill)
            {
                _stepOrder.Add(id);
            }

            return true;
        }

        public bool CanRemove(CreatorStatKind kind, string id) => Added(kind, id) > 0;

        public bool TryRemove(CreatorStatKind kind, string id)
        {
            var n = Added(kind, id);
            if (n <= 0)
            {
                return false;
            }

            var map = Map(kind);
            if (kind == CreatorStatKind.Skill)
            {
                _stepOrder.RemoveAt(_stepOrder.LastIndexOf(id));
            }

            if (n == 1)
            {
                map.Remove(id);
            }
            else
            {
                map[id] = n - 1;
            }

            return true;
        }

        /// <summary>Every addition, for applying to the hero.</summary>
        public IEnumerable<KeyValuePair<string, int>> All(CreatorStatKind kind) => Map(kind).ToList();

        public void Clear()
        {
            _attributes.Clear();
            _focus.Clear();
            _steps.Clear();
            _stepOrder.Clear();
        }

        private Dictionary<string, int> Map(CreatorStatKind kind)
        {
            switch (kind)
            {
                case CreatorStatKind.Attribute: return _attributes;
                case CreatorStatKind.Focus: return _focus;
                default: return _steps;
            }
        }
    }
}
