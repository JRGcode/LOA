using System;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;

namespace LOA.Systems.Intrigue
{
    /// <summary>
    /// Secrets and favours (C21): leverage over Bannerlord's lords and notables, spent through the game's own levers
    /// (relation, crime, a notable's power, gold) in dialogue options. Plain C#: the game is reached through
    /// <see cref="IIntrigueWorld"/>, <see cref="IGameWorld"/> and <see cref="IHeroWorld"/>, so the tests can run every
    /// rule. Built fresh for each use by <c>LoaServices.Intrigue</c>; everything that lasts is in <see cref="IntrigueState"/>.
    /// </summary>
    public sealed class IntrigueService : IIntrigue
    {
        public const string SystemName = "Intrigue";
        public const string TargetScope = "target";
        public const int SecretChance = 50;
        public const double StrongFavourRestDays = 84;
        public const int MinorFavourDays = 45;
        public const int RevealTries = 10;

        private readonly ContentSet? _content;
        private readonly IntrigueState _state;
        private readonly IGameWorld _world;
        private readonly IHeroWorld? _heroes;
        private readonly IIntrigueWorld? _game;
        private readonly ModifierService _modifiers;
        private readonly IRandom _random;
        private readonly IGameClock _clock;
        private readonly Func<string, ScriptContext> _newContext;
        private readonly Action<ScriptLine>? _notify;
        private readonly bool _enabled;

        public IntrigueService(ContentSet? content, IntrigueState state, IGameWorld world, IHeroWorld? heroes, IIntrigueWorld? game, ModifierService modifiers,
            IRandom random, IGameClock clock, Func<string, ScriptContext> newContext, Action<ScriptLine>? notify, bool enabled)
        {
            _content = content;
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _heroes = heroes;
            _game = game;
            _modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _newContext = newContext ?? throw new ArgumentNullException(nameof(newContext));
            _notify = notify;
            _enabled = enabled;
        }

        /// <summary>Whether intrigue runs: switched on in the settings, with content and a game to act on.</summary>
        public bool IsEnabled => _enabled && _content != null && _game != null;

        public IntrigueState State => _state;

        public SecretTemplate? FindSecret(string? secretId) => secretId == null ? null : _content?.Secrets.Find(secretId);

        /// <summary>A context for intrigue scripts: the player as root, the other hero in scope "target".</summary>
        public ScriptContext TargetContext(string sourceId, string targetId)
        {
            var context = _newContext(sourceId);
            context.Intrigue = this;
            context.SetScope(TargetScope, targetId);
            return context;
        }

        /// <summary>One day: the spymaster's search for secrets.</summary>
        public void DailyTick()
        {
            _state.ExpireFavours(_clock.Now);
            if (IsEnabled)
            {
                DailyReveal();
            }
        }

        /// <summary>
        /// A quest for this hero was done (Bannerlord's own quests): a lord or notable now owes the player a weak
        /// favour, unless they already owe one.
        /// </summary>
        public bool QuestDone(string? giverId)
        {
            if (!IsEnabled || giverId == null || giverId == _world.MainHeroId || !_world.HeroExists(giverId) || !_game!.IsAlive(giverId)
                || !(_game.IsLord(giverId) || _game.IsNotable(giverId)) || OutstandingFavour(giverId) != null)
            {
                return false;
            }

            AddFavour(giverId, false);
            return true;
        }

        // ----- favours -----

        public FavourRecord? OutstandingFavour(string heroId) =>
            _state.FavourOf(heroId) is FavourRecord favour && !favour.IsExpired(_clock.Now) ? favour : null;

        public bool IsExpired(FavourRecord favour) => favour.IsExpired(_clock.Now);

        public int DaysUntilExpiry(FavourRecord favour) => favour.Strong ? 0 : (int)Math.Ceiling(Math.Max(0, favour.ExpiresOn - _clock.Now));

        public bool HasFavour(string heroId, bool strongOnly)
        {
            var favour = OutstandingFavour(heroId);
            return favour != null && (!strongOnly || favour.Strong) && IsUsable(favour);
        }

        public bool IsUsable(FavourRecord favour) => favour.Strong
            ? favour.LastUsedDay < 0 || _clock.Now - favour.LastUsedDay >= StrongFavourRestDays
            : !IsExpired(favour);

        /// <summary>Days until leverage can be called on again, or 0.</summary>
        public int RestDays(FavourRecord favour) =>
            !favour.Strong || IsUsable(favour) ? 0 : (int)Math.Ceiling(StrongFavourRestDays - (_clock.Now - favour.LastUsedDay));

        public void AddFavour(string heroId, bool strong)
        {
            _state.AddFavour(heroId, strong, _clock.Now);
            LoaLog.Info(SystemName, $"{heroId} owes a {(strong ? "strong" : "weak")} favour");
            Notify(strong
                ? new ScriptLine("{=loa_intrigue_favour_major}{HERO} owes you a major favour: it opens bigger asks, and rests between uses instead of being spent.", true, ("HERO", "@hero:" + heroId))
                : new ScriptLine("{=loa_intrigue_favour_minor_expires}{HERO} owes you a minor favour for {DAYS} days.", true,
                    ("HERO", "@hero:" + heroId), ("DAYS", MinorFavourDays.ToString(System.Globalization.CultureInfo.InvariantCulture))));
        }

        public bool UseFavour(string heroId, out string reason)
        {
            var favour = OutstandingFavour(heroId);
            if (favour == null || !IsUsable(favour))
            {
                reason = favour == null ? "they owe you no favour" : "your leverage over them is resting";
                return false;
            }

            if (favour.Strong)
            {
                favour.LastUsedDay = _clock.Now;
            }
            else
            {
                _state.RemoveFavour(heroId);
            }

            LoaLog.Info(SystemName, $"Called in a {(favour.Strong ? "strong" : "weak")} favour from {heroId}");
            reason = string.Empty;
            return true;
        }

        // ----- secrets -----

        /// <summary>
        /// The hero's secret, seeded the first time anyone asks: about half of heroes have one, picked by weight, each
        /// trait level moving the weight by the secret's numbers.
        /// </summary>
        public SecretRecord? Seed(string heroId)
        {
            var existing = _state.SecretOf(heroId);
            if (existing != null)
            {
                return existing;
            }

            if (_content == null || _game == null || heroId == _world.MainHeroId || !_world.HeroExists(heroId) || !_game.IsAlive(heroId))
            {
                return null;
            }

            string? secretId = null;
            if (_random.Next(100) < SecretChance)
            {
                var context = TargetContext("loa:intrigue:secrets", heroId);
                var weighted = _content.Secrets.Entries
                    .Select(e => (e.Value, Weight: Weight(e.Value, heroId)))
                    .Where(p => p.Weight > 0 && (p.Value.ValidIf == null || EffectRunner.Check(p.Value.ValidIf, context, SystemName).Passed))
                    .ToList();
                var total = weighted.Sum(p => p.Weight);
                if (total > 0)
                {
                    var roll = _random.Next(total);
                    foreach (var pair in weighted)
                    {
                        roll -= pair.Weight;
                        if (roll < 0)
                        {
                            secretId = pair.Value.Id;
                            break;
                        }
                    }
                }
            }

            return _state.SetSecret(heroId, secretId);
        }

        public int Weight(SecretTemplate secret, string heroId)
        {
            var weight = secret.Weight;
            if (_heroes != null)
            {
                foreach (var trait in secret.Traits)
                {
                    weight += trait.PerLevel * _heroes.GetTraitLevel(heroId, trait.Trait);
                }
            }

            return Math.Max(0, weight);
        }

        public bool KnowsSecret(string heroId, string? secretId)
        {
            var record = _state.SecretOf(heroId);
            return record != null && record.Known && !record.Used && record.SecretId != null && (secretId == null || record.SecretId == secretId);
        }

        public bool RevealSecret(string heroId, out string reason)
        {
            var record = Seed(heroId);
            if (record?.SecretId == null)
            {
                reason = "they have no secret";
                return false;
            }

            if (record.Known)
            {
                reason = "their secret is already known";
                return false;
            }

            record.Known = true;
            var secret = FindSecret(record.SecretId);
            LoaLog.Info(SystemName, $"Learned {heroId}'s secret {record.SecretId}");
            Notify(new ScriptLine("{=loa_intrigue_secret_learned}Word reaches you of what {HERO} has been keeping quiet: {SECRET}.", true,
                ("HERO", "@hero:" + heroId), ("SECRET", secret?.Name ?? record.SecretId)));
            reason = string.Empty;
            return true;
        }

        /// <summary>The spymaster's daily search: a random lord or notable the player has met, with a chance from the secret_reveal stat.</summary>
        public void DailyReveal()
        {
            var chance = _modifiers.Calculate(StatKeys.SecretReveal).ApplyTo(0f);
            if (!IsEnabled || chance <= 0 || _random.NextFloat() * 100f >= chance)
            {
                return;
            }

            var met = _game!.MetHeroes();
            for (var i = 0; i < RevealTries && met.Count > 0; i++)
            {
                var heroId = met[_random.Next(met.Count)];
                if (Seed(heroId) is SecretRecord record && record.SecretId != null && !record.Known)
                {
                    RevealSecret(heroId, out _);
                    return;
                }
            }
        }

        /// <summary>Makes a known secret public: its OnExpose runs, and it can't be used again.</summary>
        public bool Expose(string heroId, out string reason)
        {
            if (!UsableSecret(heroId, out var record, out var secret, out reason))
            {
                return false;
            }

            record.Used = true;
            LoaLog.Info(SystemName, $"Exposed {heroId}'s secret {secret.Id}");
            Notify(new ScriptLine("{=loa_intrigue_exposed}You make {HERO}'s secret public: {SECRET}.", true, ("HERO", "@hero:" + heroId), ("SECRET", secret.Name)));
            EffectRunner.Run(secret.OnExpose, TargetContext("loa:intrigue:" + secret.Id, heroId), SystemName);
            return true;
        }

        /// <summary>Holds a known secret over the hero: a favour of the secret's strength. The secret is used up.</summary>
        public bool MakeFavour(string heroId, out string reason)
        {
            if (!UsableSecret(heroId, out var record, out var secret, out reason))
            {
                return false;
            }

            record.Used = true;
            AddFavour(heroId, secret.StrongFavour);
            return true;
        }

        private bool UsableSecret(string heroId, out SecretRecord record, out SecretTemplate secret, out string reason)
        {
            record = _state.SecretOf(heroId)!;
            secret = null!;
            if (record == null || !record.Known || record.SecretId == null)
            {
                reason = "you know no secret of theirs";
                return false;
            }

            if (record.Used)
            {
                reason = "their secret is already used";
                return false;
            }

            var found = FindSecret(record.SecretId);
            if (found == null)
            {
                reason = $"the secret {record.SecretId} is no longer loaded";
                return false;
            }

            secret = found;
            reason = string.Empty;
            return true;
        }

        // ----- world -----

        public bool AddCrime(string heroId, float amount, out string reason)
        {
            if (_game == null)
            {
                reason = "there is no game to act on";
                return false;
            }

            return _game.AddCrime(heroId, amount, out reason);
        }

        public bool TryGetCrime(string heroId, out float crime, out string reason)
        {
            if (_game == null)
            {
                crime = 0;
                reason = "there is no game to act on";
                return false;
            }

            return _game.TryGetCrime(heroId, out crime, out reason);
        }

        public bool AddRenown(string heroId, float amount, out string reason)
        {
            if (_game == null)
            {
                reason = "there is no game to act on";
                return false;
            }

            return _game.AddRenown(heroId, amount, out reason);
        }

        /// <summary>A hero died or left: their secret and favour go.</summary>
        public void ForgetHero(string heroId) => _state.ForgetHero(heroId);

        private void Notify(ScriptLine line)
        {
            try
            {
                _notify?.Invoke(line);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not show an intrigue message", ex);
            }
        }
    }
}
