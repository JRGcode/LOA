using System;
using System.Collections.Generic;
using System.Linq;

namespace LOA.State
{
    /// <summary>
    /// Which clans are adventurers: landless companies the recruitment lockdown and other LOA rules apply to.
    /// Holds clan string ids so it stays plain C#; Integration/GameClans maps game clans onto it.
    /// Saved by AdventurerBehavior. Phase 1 flags only the player clan.
    /// </summary>
    public sealed class AdventurerState
    {
        private readonly HashSet<string> _clanIds = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Raised when a clan is flagged or unflagged.</summary>
        public event Action? Changed;

        public int Count => _clanIds.Count;

        /// <summary>
        /// Whether a campaign meeting LOA for the first time makes the player an adventurer. A new game does only when
        /// it was begun from LOA's main menu button; a save that gains LOA does. With starts switched off there is no
        /// button, so every campaign does.
        /// </summary>
        public static bool StartsAsAdventurer(bool newGame, bool fromLoaMenu, bool startsEnabled) =>
            !newGame || fromLoaMenu || !startsEnabled;

        public bool IsAdventurer(string? clanId) => clanId != null && _clanIds.Contains(clanId);

        /// <summary>Flags or unflags a clan. Returns true if that changed anything.</summary>
        public bool Set(string clanId, bool isAdventurer)
        {
            if (string.IsNullOrWhiteSpace(clanId))
            {
                throw new ArgumentException("A clan id is needed.", nameof(clanId));
            }

            var changed = isAdventurer ? _clanIds.Add(clanId) : _clanIds.Remove(clanId);
            if (changed)
            {
                Changed?.Invoke();
            }

            return changed;
        }

        /// <summary>Replaces the set with saved data. Blank ids are skipped.</summary>
        public void Load(IEnumerable<string>? clanIds)
        {
            _clanIds.Clear();
            foreach (var id in clanIds ?? Enumerable.Empty<string>())
            {
                if (!string.IsNullOrWhiteSpace(id))
                {
                    _clanIds.Add(id);
                }
            }

            Changed?.Invoke();
        }

        /// <summary>The ids in a stable order, for saving and for the console.</summary>
        public List<string> ToList() => _clanIds.OrderBy(id => id, StringComparer.Ordinal).ToList();
    }
}
