using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;

namespace LOA.Systems.Traits
{
    public sealed class LeveledTraitState
    {
        private readonly Dictionary<(string Hero, string Trait), (int Xp, int Contracts)> _progress =
            new Dictionary<(string, string), (int, int)>();

        public (int Xp, int Contracts) Get(string hero, string trait) =>
            _progress.TryGetValue((hero, trait), out var progress) ? progress : default;

        internal void Set(string hero, string trait, int xp, int contracts) => _progress[(hero, trait)] = (xp, contracts);

        public List<string> Save() => _progress.OrderBy(p => p.Key.Hero, StringComparer.Ordinal).ThenBy(p => p.Key.Trait, StringComparer.Ordinal)
            .Select(p => FormattableString.Invariant($"{p.Key.Hero}|{p.Key.Trait}|{p.Value.Xp}|{p.Value.Contracts}")).ToList();

        public int Load(IEnumerable<string>? lines)
        {
            _progress.Clear();
            var skipped = 0;
            foreach (var line in lines ?? Enumerable.Empty<string>())
            {
                var parts = (line ?? string.Empty).Split('|');
                if (parts.Length != 4 || parts[0].Length == 0 || parts[1].Length == 0
                    || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var xp)
                    || !int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out var contracts))
                {
                    skipped++;
                    continue;
                }

                Set(parts[0], parts[1], xp, contracts);
            }

            return skipped;
        }
    }

    public sealed class LeveledTraitProgress
    {
        internal LeveledTraitProgress(LeveledTraitTemplate template, int xp, int contracts)
        {
            Template = template;
            Xp = xp;
            Contracts = contracts;
            Level = template.Levels.Count(level => xp >= level.Xp);
        }

        public LeveledTraitTemplate Template { get; }
        public int Xp { get; }
        public int Contracts { get; }
        public int Level { get; }
        public LeveledTraitLevel? Current => Level == 0 ? null : Template.Levels[Level - 1];
        public LeveledTraitLevel? Next => Level < Template.Levels.Count ? Template.Levels[Level] : null;
    }

    public sealed class LeveledTraitService
    {
        public const string SourcePrefix = "loa_leveled_trait:";
        private const int XpLimit = 1000000;
        private readonly ContentRegistry<LeveledTraitTemplate> _templates;
        private readonly LeveledTraitState _state;
        private readonly ModifierService _modifiers;
        private readonly string? _hero;

        public LeveledTraitService(ContentRegistry<LeveledTraitTemplate> templates, LeveledTraitState state, ModifierService modifiers, string? hero, bool enabled)
        {
            _templates = templates;
            _state = state;
            _modifiers = modifiers;
            _hero = hero;
            Enabled = enabled;
        }

        public bool Enabled { get; }
        public LeveledTraitTemplate? Find(string id) => _templates.Find(id);
        public IEnumerable<LeveledTraitProgress> Progress => _templates.Entries.Select(e => ProgressOf(e.Value));
        public int LevelOf(string id) => Enabled && Find(id) is LeveledTraitTemplate template ? ProgressOf(template).Level : 0;

        public int AwardXp(string id, int amount)
        {
            var template = Find(id);
            if (!Enabled || _hero == null || template == null || amount <= 0)
            {
                return 0;
            }

            var before = ProgressOf(template);
            var xp = (int)Math.Min(XpLimit, (long)before.Xp + amount);
            _state.Set(_hero, id, xp, before.Contracts);
            if (before.Next != null && xp >= before.Next.Xp)
            {
                Apply();
            }

            return xp - before.Xp;
        }

        public void RecordContract(ContractType type)
        {
            if (!Enabled || _hero == null)
            {
                return;
            }

            foreach (var progress in Progress.Where(p => p.Next != null && p.Template.ContractTypes.Contains(type)))
            {
                var template = progress.Template;
                var count = Math.Min(progress.Contracts, template.ContractsPerAward - 1) + 1;
                var awarded = count == template.ContractsPerAward;
                _state.Set(_hero, template.Id, progress.Xp, awarded ? 0 : count);
                if (awarded)
                {
                    AwardXp(template.Id, template.ContractXp);
                }
            }
        }

        public int Apply()
        {
            _modifiers.RemoveSourcesStartingWith(SourcePrefix);
            if (!Enabled)
            {
                return 0;
            }

            var count = 0;
            foreach (var progress in Progress)
            {
                foreach (var modifier in progress.Current?.Modifiers ?? Array.Empty<CampModifier>())
                {
                    _modifiers.Add(new Modifier(modifier.Stat, modifier.Value, modifier.Kind, SourcePrefix + progress.Template.Id, progress.Template.Name));
                    count++;
                }
            }

            return count;
        }

        private LeveledTraitProgress ProgressOf(LeveledTraitTemplate template)
        {
            var (xp, contracts) = _hero == null ? default : _state.Get(_hero, template.Id);
            return new LeveledTraitProgress(template, Math.Min(XpLimit, xp), contracts);
        }
    }
}
