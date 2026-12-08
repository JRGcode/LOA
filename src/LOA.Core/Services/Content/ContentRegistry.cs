using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LOA.Services.Content
{
    /// <summary>How a definition treats an earlier one with the same id. Set with mode="..." in XML.</summary>
    public enum ContentMode
    {
        /// <summary>Add the id, or replace whatever had it. The default.</summary>
        Replace,

        /// <summary>Combine with the existing definition, in a way each content type defines.</summary>
        Merge,

        /// <summary>Delete the existing definition.</summary>
        Remove,
    }

    /// <summary>One definition in a registry, and the pack that last set it.</summary>
    public sealed class ContentEntry<T>
        where T : class
    {
        internal ContentEntry(string id, T value, string packId, string file, int line)
        {
            Id = id;
            Value = value;
            PackId = packId;
            File = file;
            Line = line;
        }

        public string Id { get; }

        public T Value { get; }

        /// <summary>The pack whose definition won: the last to add, replace or merge it.</summary>
        public string PackId { get; }

        public string File { get; }

        public int Line { get; }
    }

    /// <summary>
    /// Definitions of one content type by id, built pack by pack in load order. A pack may add ids only in its
    /// own namespace ("mypack:..."); it may replace, merge or remove anyone's. Every override is logged.
    /// </summary>
    public sealed class ContentRegistry<T>
        where T : class
    {
        private readonly Dictionary<string, ContentEntry<T>> _entries = new Dictionary<string, ContentEntry<T>>(StringComparer.Ordinal);
        private readonly Func<T, T, T>? _merge;

        /// <param name="typeName">The content type as modders read it, e.g. "scripted condition".</param>
        /// <param name="merge">Combines an existing value with a merging one, or null if this type cannot merge.</param>
        public ContentRegistry(string typeName, Func<T, T, T>? merge)
        {
            TypeName = typeName;
            _merge = merge;
        }

        public string TypeName { get; }

        public int Count => _entries.Count;

        /// <summary>Every definition, ordered by id.</summary>
        public IEnumerable<ContentEntry<T>> Entries => _entries.Values.OrderBy(e => e.Id, StringComparer.Ordinal);

        public T? Find(string id) => _entries.TryGetValue(id, out var entry) ? entry.Value : null;

        public ContentEntry<T>? Get(string id) => _entries.TryGetValue(id, out var entry) ? entry : null;

        public bool Contains(string id) => _entries.ContainsKey(id);

        /// <summary>Drops a definition found unusable after every pack loaded, e.g. a band whose troop doesn't exist.</summary>
        internal bool Remove(string id) => _entries.Remove(id);

        /// <summary>
        /// Adds a definition LOA made itself once every pack had loaded, such as a band from an &lt;AutoBands&gt; rule or
        /// an artifact for each rarity of a type. It never replaces one a pack wrote. Returns false if the id is taken.
        /// </summary>
        internal bool AddGenerated(string id, T value, string packId, string file, int line)
        {
            if (_entries.ContainsKey(id))
            {
                return false;
            }

            _entries[id] = new ContentEntry<T>(id, value, packId, file, line);
            return true;
        }

        /// <summary>
        /// Applies one definition from a pack. The value may be null only for a removal. Returns true if the
        /// registry changed. Problems go to the set's issues, and overrides to its override log.
        /// </summary>
        internal bool Apply(ContentSet set, LoadedPack pack, string id, ContentMode mode, T? value, string file, int line)
        {
            var where = Where(file, line);
            _entries.TryGetValue(id, out var existing);

            switch (mode)
            {
                case ContentMode.Remove:
                    if (existing == null)
                    {
                        set.AddIssue(new ContentIssue(file, line, $"{TypeName} \"{id}\" can't be removed: nothing loaded before this defines it", isWarning: true));
                        return false;
                    }

                    _entries.Remove(id);
                    set.AddOverride($"{TypeName} {id} (from {existing.PackId}) removed by {pack.Id} at {where}");
                    return true;

                case ContentMode.Merge:
                    if (_merge == null)
                    {
                        set.AddIssue(new ContentIssue(file, line, $"a {TypeName} can't be merged. Replace it (leave out mode) or remove it"));
                        return false;
                    }

                    if (existing == null)
                    {
                        set.AddIssue(new ContentIssue(file, line, $"{TypeName} \"{id}\" can't be merged: nothing loaded before this defines it"));
                        return false;
                    }

                    _entries[id] = new ContentEntry<T>(id, _merge(existing.Value, value!), pack.Id, file, line);
                    set.AddOverride($"{TypeName} {id} (from {existing.PackId}) merged by {pack.Id} at {where}");
                    return true;

                default:
                    if (existing == null)
                    {
                        if (ContentIds.NamespaceOf(id) != pack.Id)
                        {
                            set.AddIssue(new ContentIssue(file, line, $"pack \"{pack.Id}\" can only add ids that start with \"{pack.Id}:\", not \"{id}\". To change another pack's {TypeName}, that pack must load first"));
                            return false;
                        }

                        _entries[id] = new ContentEntry<T>(id, value!, pack.Id, file, line);
                        return true;
                    }

                    if (existing.PackId == pack.Id)
                    {
                        set.AddIssue(new ContentIssue(file, line, $"{TypeName} \"{id}\" is defined twice in pack \"{pack.Id}\"; this one replaces the one at {Where(existing.File, existing.Line)}", isWarning: true));
                    }

                    _entries[id] = new ContentEntry<T>(id, value!, pack.Id, file, line);
                    set.AddOverride($"{TypeName} {id} (from {existing.PackId}) replaced by {pack.Id} at {where}");
                    return true;
            }
        }

        private static string Where(string file, int line) => line > 0 ? $"{file}({line})" : file;
    }

    /// <summary>Content id rules. Ids are "namespace:name", lower case with underscores, e.g. "loa:varek".</summary>
    public static class ContentIds
    {
        private static readonly Regex Pattern = new Regex("^[a-z][a-z0-9_]*:[a-z0-9_]+$", RegexOptions.CultureInvariant);

        public static bool IsValid(string id) => Pattern.IsMatch(id);

        /// <summary>The part before the colon, or an empty string.</summary>
        public static string NamespaceOf(string id)
        {
            var colon = id.IndexOf(':');
            return colon > 0 ? id.Substring(0, colon) : string.Empty;
        }
    }
}
