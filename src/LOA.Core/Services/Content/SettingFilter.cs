using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>Content that can carry setting="...": the world it depends on, such as "calradia".</summary>
    public interface ISettingTagged
    {
        /// <summary>The setting the definition needs, or null if it works in any world.</summary>
        string? Setting { get; }
    }

    /// <summary>
    /// Switches off content written for a setting the game isn't using, so a total conversion can keep LOA's
    /// systems without Calradia's towns, cultures and troops. Runs once every pack has loaded, so a later pack
    /// that replaces a tagged definition with its own (untagged or another setting) keeps it. Then drops what
    /// can no longer work without the dropped content: an event whose option starts a dropped chain, a contract
    /// whose party was dropped, and so on, until nothing else depends on something gone. Lists of choices lose
    /// just the dropped choice: a start's band and artifact offers, a random start's culture bands, and reward
    /// table entries.
    /// </summary>
    public static class SettingFilter
    {
        /// <summary>LOA's own world. Content tagged with it uses Calradia's map, cultures, troops or lore.</summary>
        public const string Calradia = "calradia";

        /// <summary>Splits a list of settings ("calradia, other" or "calradia other") into lower case names.</summary>
        public static IEnumerable<string> Parse(string? text) =>
            (text ?? string.Empty).Split(new[] { ' ', ',', ';', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim().ToLowerInvariant());

        /// <summary>True if <paramref name="setting"/> is set and switched off.</summary>
        public static bool IsDisabled(string? setting, ICollection<string> disabled) =>
            setting != null && disabled.Contains(setting.Trim().ToLowerInvariant());

        /// <summary>
        /// Removes every definition whose setting is in <paramref name="disabled"/>, then everything that depends on
        /// one removed. Returns what was dropped, as "type id" lines in the order they went.
        /// </summary>
        public static IReadOnlyList<string> Apply(ContentSet set, ICollection<string> disabled)
        {
            if (set == null)
            {
                throw new ArgumentNullException(nameof(set));
            }

            var dropped = new List<string>();
            if (disabled == null || disabled.Count == 0)
            {
                return dropped;
            }

            var gone = new HashSet<string>(StringComparer.Ordinal);

            void DropTagged<T>(ContentRegistry<T> registry)
                where T : class, ISettingTagged
            {
                foreach (var entry in registry.Entries.Where(e => IsDisabled(e.Value.Setting, disabled)).ToList())
                {
                    registry.Remove(entry.Id);
                    gone.Add(Key(registry.TypeName, entry.Id));
                    dropped.Add($"{registry.TypeName} {entry.Id}");
                }
            }

            DropTagged(set.Bands);
            DropTagged(set.AutoBandRules);
            DropTagged(set.CampUpgrades);
            DropTagged(set.CampPurposes);
            DropTagged(set.CampCultureNames);
            DropTagged(set.CampOfficers);
            DropTagged(set.Spawns);
            DropTagged(set.Locations);
            DropTagged(set.Contracts);
            DropTagged(set.RewardTables);
            DropTagged(set.ArtifactTypes);
            DropTagged(set.Artifacts);
            DropTagged(set.Events);
            DropTagged(set.Decisions);
            DropTagged(set.Chains);
            DropTagged(set.Starts);
            DropTagged(set.Secrets);
            DropTagged(set.Dialogues);
            DropTagged(set.NamedAdventurers);
            DropTagged(set.AdventurerNicknames);
            DropTagged(set.Activities);
            DropTagged(set.Pursuits);

            if (gone.Count == 0)
            {
                return dropped;
            }

            // A reference only counts when its target was dropped here. One that never existed is left for the
            // normal reference checks to report, so a typo still shows as a typo.
            bool Gone(string typeName, string? id) => id != null && gone.Contains(Key(typeName, id));
            bool GoneRef(ScriptReference r) => Gone(TypeOf(set, r.Kind), r.Id);

            bool changed;
            do
            {
                changed = false;

                bool DropWhere<T>(ContentRegistry<T> registry, Func<T, bool> broken)
                    where T : class
                {
                    var any = false;
                    foreach (var entry in registry.Entries.Where(e => broken(e.Value)).ToList())
                    {
                        registry.Remove(entry.Id);
                        gone.Add(Key(registry.TypeName, entry.Id));
                        dropped.Add($"{registry.TypeName} {entry.Id}");
                        any = true;
                    }

                    return any;
                }

                changed |= DropWhere(set.ScriptedConditions, v => v.References.Any(GoneRef));
                changed |= DropWhere(set.ScriptedEffects, v => v.References.Any(GoneRef));
                changed |= DropWhere(set.Events, v => v.References.Any(GoneRef));
                changed |= DropWhere(set.Decisions, v => v.References.Any(GoneRef));
                changed |= DropWhere(set.Secrets, v => v.References.Any(GoneRef));
                changed |= DropWhere(set.Dialogues, v => v.References.Any(GoneRef));
                changed |= DropWhere(set.Contracts, v => v.References.Any(GoneRef)
                    || Gone(set.Spawns.TypeName, v.SpawnId) || Gone(set.Spawns.TypeName, v.AmbushSpawnId) || Gone(set.Spawns.TypeName, v.PursuitSpawnId)
                    || Gone(set.Events.TypeName, v.PursuitEventId) || Gone(set.Events.TypeName, v.StopEventId));
                changed |= DropWhere(set.Chains, v => v.References.Any(GoneRef) || v.Entries.Any(e =>
                    (e.Type == ChainEntryTypes.Decision && Gone(set.Decisions.TypeName, e.Id))
                    || (e.Type == ChainEntryTypes.EventOption && Gone(set.Events.TypeName, e.Id))
                    || (e.Type == ChainEntryTypes.Start && Gone(set.Starts.TypeName, e.Id))));
                changed |= DropWhere(set.Starts, v => v.References.Any(GoneRef)
                    || v.Bands.Any(b => Gone(set.Bands.TypeName, b.TemplateId))
                    || v.Artifacts.Any(a => Gone(set.Artifacts.TypeName, a))
                    || Gone(set.CampPurposes.TypeName, v.Purpose));
                changed |= DropWhere(set.Artifacts, v => Gone(set.ArtifactTypes.TypeName, v.TypeId));
                changed |= DropWhere(set.NamedAdventurers, v => v.Bands.Any(b => Gone(set.Bands.TypeName, b.BandId)));
                changed |= DropWhere(set.ArtifactCommissions, v => Gone(set.ArtifactTypes.TypeName, v.Type)
                    || v.Dilemmas.Any(d => Gone(set.Events.TypeName, d.EventId)));
                changed |= DropWhere(set.Activities, v => Gone(set.Events.TypeName, v.StartEvent)
                    || v.Outcomes.Any(o => Gone(set.Events.TypeName, o.EventId)));
                changed |= DropWhere(set.Pursuits, v => Gone(set.Activities.TypeName, v.Activity)
                    || Gone(set.ArtifactTypes.TypeName, v.Trophy));
            }
            while (changed);

            // Choices: drop the choice, keep the list.
            foreach (var entry in set.Starts.Entries)
            {
                var start = entry.Value;
                start.Offers = start.Offers.Where(o => !Gone(OfferType(set, o.Kind), o.Id)).ToList();

                // A culture whose bands were all written for the switched-off setting goes with them.
                var cultures = new List<StartCultureOption>();
                foreach (var culture in start.Cultures)
                {
                    var bands = culture.Bands.Where(b => !Gone(set.Bands.TypeName, b)).ToList();
                    if (bands.Count > 0 || culture.Bands.Count == 0)
                    {
                        culture.Bands = bands;
                        cultures.Add(culture);
                    }
                }

                start.Cultures = cultures;
            }

            foreach (var entry in set.RewardTables.Entries)
            {
                var table = entry.Value;
                var kept = table.Entries.Where(e => !(e.Kind == RewardKind.Band && Gone(set.Bands.TypeName, e.Id))
                    && !(e.Kind == RewardKind.Artifact && Gone(set.Artifacts.TypeName, e.Id))).ToList();
                if (kept.Count != table.Entries.Count)
                {
                    dropped.Add($"{set.RewardTables.TypeName} {entry.Id}: {table.Entries.Count - kept.Count} entr{(table.Entries.Count - kept.Count == 1 ? "y" : "ies")}");
                    table.Entries = kept;
                    if (kept.Count == 0)
                    {
                        set.AddIssue(new ContentIssue(entry.File, entry.Line,
                            $"reward table \"{entry.Id}\" has no entries left with {string.Join(", ", disabled)} switched off. Merge in entries for your setting", isWarning: true));
                    }
                }
            }

            return dropped;
        }

        private static string Key(string typeName, string id) => typeName + "\n" + id;

        private static string TypeOf(ContentSet set, ScriptReferenceKind kind)
        {
            switch (kind)
            {
                case ScriptReferenceKind.Condition: return set.ScriptedConditions.TypeName;
                case ScriptReferenceKind.Effect: return set.ScriptedEffects.TypeName;
                case ScriptReferenceKind.Event: return set.Events.TypeName;
                case ScriptReferenceKind.Secret: return set.Secrets.TypeName;
                case ScriptReferenceKind.LeveledTrait: return set.LeveledTraits.TypeName;
                case ScriptReferenceKind.Artifact: return set.Artifacts.TypeName;
                default: return set.Chains.TypeName;
            }
        }

        private static string OfferType(ContentSet set, StartOfferKind kind) =>
            kind == StartOfferKind.Band ? set.Bands.TypeName
            : kind == StartOfferKind.Artifact ? set.Artifacts.TypeName
            : set.CampPurposes.TypeName;
    }
}
