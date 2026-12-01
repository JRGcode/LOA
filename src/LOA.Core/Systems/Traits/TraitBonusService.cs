using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;

namespace LOA.Systems.Traits
{
    /// <summary>One trait bonus in effect: the trait, the player's level in it, and the source name it shows under.</summary>
    public sealed class ActiveTraitBonus
    {
        public ActiveTraitBonus(string templateId, string trait, int level, string sourceName, IReadOnlyList<CampModifier> modifiers)
        {
            TemplateId = templateId;
            Trait = trait;
            Level = level;
            SourceName = sourceName;
            Modifiers = modifiers;
        }

        public string TemplateId { get; }

        public string Trait { get; }

        public int Level { get; }

        public string SourceName { get; }

        public IReadOnlyList<CampModifier> Modifiers { get; }
    }

    /// <summary>
    /// Trait bonuses (C23): puts the bonuses for the player's level in each personality trait into the modifier
    /// service, under the game's name for that level (for example "Fearless"), so they show in vanilla's
    /// tooltips. The bonuses come from &lt;Traits&gt; content. Nothing is saved: the bonuses are worked out again
    /// from the traits whenever they might have changed.
    /// </summary>
    public sealed class TraitBonusService
    {
        public const string SourcePrefix = "loa_trait:";

        private readonly ContentSet _content;
        private readonly ModifierService _modifiers;
        private readonly Func<string, int> _playerTraitLevel;
        private readonly Func<string, int, string> _levelName;

        /// <param name="playerTraitLevel">The player's level in a trait, by LOA's trait name; 0 when unknown.</param>
        /// <param name="levelName">The game's name for a level of a trait, e.g. ("valor", 2) gives "Fearless".</param>
        public TraitBonusService(ContentSet content, ModifierService modifiers, Func<string, int> playerTraitLevel, Func<string, int, string> levelName)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
            _playerTraitLevel = playerTraitLevel ?? throw new ArgumentNullException(nameof(playerTraitLevel));
            _levelName = levelName ?? throw new ArgumentNullException(nameof(levelName));
        }

        /// <summary>The source id a trait bonus set's modifiers use.</summary>
        public static string Source(string templateId) => SourcePrefix + templateId;

        /// <summary>The trait bonuses that apply at the player's current levels, in content order.</summary>
        public List<ActiveTraitBonus> Active()
        {
            var active = new List<ActiveTraitBonus>();
            foreach (var entry in _content.TraitBonuses.Entries)
            {
                var template = entry.Value;
                var level = Math.Max(-2, Math.Min(2, _playerTraitLevel(template.Trait)));
                var modifiers = template.At(level);
                if (level == 0 || modifiers.Count == 0)
                {
                    continue;
                }

                active.Add(new ActiveTraitBonus(template.Id, template.Trait, level, NameOf(template.Trait, level), modifiers));
            }

            return active;
        }

        /// <summary>
        /// Puts the bonuses for the player's current trait levels into the modifier service, taking the old ones
        /// out first, so calling it again is safe. Returns how many modifiers went in.
        /// </summary>
        public int Apply()
        {
            Clear();
            var count = 0;
            foreach (var bonus in Active())
            {
                var source = Source(bonus.TemplateId);
                foreach (var m in bonus.Modifiers)
                {
                    _modifiers.Add(new Modifier(m.Stat, m.Value, m.Kind, source, bonus.SourceName));
                    count++;
                }
            }

            return count;
        }

        /// <summary>Takes every trait bonus out of the modifier service, e.g. when trait bonuses are switched off.</summary>
        public int Clear() => _modifiers.RemoveSourcesStartingWith(SourcePrefix);

        private string NameOf(string trait, int level)
        {
            string? name = null;
            try
            {
                name = _levelName(trait, level);
            }
            catch (Exception)
            {
                // The game's texts may not be there (tests, or an overhaul without them); fall back below.
            }

            return string.IsNullOrWhiteSpace(name) ? $"{trait} {ScriptLine.Signed(level)}" : name!;
        }
    }
}
