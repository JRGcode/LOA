using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Systems.Artifacts
{
    public interface IArtifactForgeWorld
    {
        string? ForgeTownId { get; }
        string TownName(string townId);
        string? ForgedItemName(string itemId, ArtifactRarity rarity);
        bool GiveForgedItem(string itemId, ArtifactRarity rarity);
        bool PickForge(IReadOnlyList<ArtifactForgeQuote> quotes, ArtifactService artifacts, int gold, Func<ArtifactForgeQuote, bool> place);
    }

    public sealed class ArtifactForgeOrder
    {
        public ArtifactForgeOrder(string artifactId, string townId, string itemId, ArtifactRarity rarity, double dueDay)
        {
            ArtifactId = artifactId;
            TownId = townId;
            ItemId = itemId;
            Rarity = rarity;
            DueDay = dueDay;
        }

        public string ArtifactId { get; }
        public string TownId { get; }
        public string ItemId { get; }
        public ArtifactRarity Rarity { get; }
        public double DueDay { get; }
    }

    public sealed class ArtifactForgeState
    {
        private readonly HashSet<string> _used = new HashSet<string>(StringComparer.Ordinal);

        public ArtifactForgeOrder? Order { get; internal set; }
        public bool Used(string id) => _used.Contains(id);
        internal void Complete(string id) => _used.Add(id);

        public List<string> Save()
        {
            var lines = _used.OrderBy(id => id, StringComparer.Ordinal).Select(id => "used|" + id).ToList();
            if (Order is ArtifactForgeOrder order)
            {
                lines.Add(FormattableString.Invariant($"order|{order.ArtifactId}|{order.TownId}|{order.ItemId}|{(int)order.Rarity}|{order.DueDay:R}"));
            }

            return lines;
        }

        public int Load(IEnumerable<string>? lines)
        {
            _used.Clear();
            Order = null;
            var skipped = 0;
            foreach (var line in lines ?? Enumerable.Empty<string>())
            {
                var parts = (line ?? string.Empty).Split('|');
                if (parts.Length == 2 && parts[0] == "used" && parts[1].Length > 0)
                {
                    _used.Add(parts[1]);
                }
                else if (parts.Length == 6 && parts[0] == "order" && Order == null
                    && parts.Skip(1).Take(3).All(part => part.Length > 0)
                    && int.TryParse(parts[4], NumberStyles.None, CultureInfo.InvariantCulture, out var rarity) && rarity <= (int)ArtifactRarity.Illustrious
                    && double.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out var day)
                    && !double.IsInfinity(day) && !double.IsNaN(day))
                {
                    Order = new ArtifactForgeOrder(parts[1], parts[2], parts[3], (ArtifactRarity)rarity, day);
                }
                else
                {
                    skipped++;
                }
            }

            if (Order != null && Used(Order.ArtifactId))
            {
                Order = null;
                skipped++;
            }

            return skipped;
        }
    }

    public sealed class ArtifactForgeQuote
    {
        internal ArtifactForgeQuote(ArtifactInstance artifact, string itemId, string itemName, int cost, int days)
        {
            Artifact = artifact;
            ItemId = itemId;
            ItemName = itemName;
            Cost = cost;
            Days = days;
        }

        public ArtifactInstance Artifact { get; }
        public string ItemId { get; }
        public string ItemName { get; }
        public int Cost { get; }
        public int Days { get; }
    }

    public sealed class ArtifactForgeService
    {
        private static readonly int[] Costs = { 5000, 20000, 45000, 90000 };
        private static readonly int[] Days = { 7, 14, 21, 28 };
        private readonly ArtifactForgeState _state;
        private readonly ArtifactService _artifacts;
        private readonly IArtifactForgeWorld _forge;
        private readonly IGameWorld _world;
        private readonly IGameClock _clock;

        public ArtifactForgeService(ArtifactForgeState state, ArtifactService artifacts, IArtifactForgeWorld forge, IGameWorld world, IGameClock clock)
        {
            _state = state;
            _artifacts = artifacts;
            _forge = forge;
            _world = world;
            _clock = clock;
        }

        public string? Town => _forge.ForgeTownId;
        public ArtifactForgeOrder? Pending => _state.Order;
        public string? PendingTown => Pending == null ? null : _forge.TownName(Pending.TownId);
        public string? PendingItem => Pending == null ? null : _forge.ForgedItemName(Pending.ItemId, Pending.Rarity);
        public int DaysLeft => Pending == null ? 0 : (int)Math.Ceiling(Math.Max(0, Pending.DueDay - _clock.Now));
        public int Gold => _world.MainHeroId == null ? 0 : _world.GetGold(_world.MainHeroId);
        public bool ReadyHere => _artifacts.Enabled && Pending != null && Town == Pending.TownId && DaysLeft == 0 && PendingItem != null;

        public IReadOnlyList<ArtifactForgeQuote> Quotes() =>
            !_artifacts.Enabled || Pending != null ? Array.Empty<ArtifactForgeQuote>()
                : _artifacts.Owned.Select(Quote).OfType<ArtifactForgeQuote>().ToList();

        public bool OpenPicker()
        {
            var quotes = Quotes();
            return Town is string town && quotes.Any(quote => quote.Cost <= Gold)
                && _forge.PickForge(quotes, _artifacts, Gold, quote => Place(quote.Artifact.Id, town, quote.Cost, quote.ItemId));
        }

        public bool Place(string artifactId, string town, int quotedCost, string? quotedItem = null)
        {
            var quote = Quotes().FirstOrDefault(candidate => candidate.Artifact.Id == artifactId);
            if (quote == null || quote.Cost != quotedCost || (quotedItem != null && quote.ItemId != quotedItem)
                || town != Town || _world.MainHeroId is not string hero || Gold < quote.Cost)
            {
                return false;
            }

            _world.ChangeGold(hero, -quote.Cost);
            _state.Order = new ArtifactForgeOrder(artifactId, town, quote.ItemId, quote.Artifact.Rarity, _clock.Now + quote.Days);
            return true;
        }

        public bool Collect()
        {
            var order = Pending;
            if (order == null || !ReadyHere || !_forge.GiveForgedItem(order.ItemId, order.Rarity))
            {
                return false;
            }

            _state.Complete(order.ArtifactId);
            _state.Order = null;
            return true;
        }

        private ArtifactForgeQuote? Quote(ArtifactInstance artifact)
        {
            if (artifact.IsBroken || _state.Used(artifact.Id))
            {
                return null;
            }

            var items = _artifacts.FindTemplate(artifact.TemplateId)?.ForgeItems;
            if (items == null || items.Count == 0)
            {
                items = _artifacts.FindType(artifact.TypeId)?.ForgeItems;
            }

            var rank = (int)artifact.Rarity;
            if (items == null || rank < 0 || rank >= items.Count || rank >= Costs.Length)
            {
                return null;
            }

            var item = items[rank];
            var name = _forge.ForgedItemName(item, artifact.Rarity);
            return name == null ? null : new ArtifactForgeQuote(artifact, item, name, Costs[rank], Days[rank]);
        }
    }
}
