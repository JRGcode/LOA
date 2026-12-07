using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.State;

namespace LOA.Systems.Bands
{
    /// <summary>One band the camp offers: its template, troop and price, and whether it can be recruited now.</summary>
    public sealed class RecruitChoice
    {
        public RecruitChoice(BandTemplate template, TroopInfo troop, bool byUnlock, PriceQuote quote, BandFailure failure, bool byMarriage)
        {
            Template = template;
            Troop = troop;
            ByUnlock = byUnlock;
            Quote = quote;
            Failure = failure;
            ByMarriage = byMarriage;
        }

        public BandTemplate Template { get; }

        public TroopInfo Troop { get; }

        /// <summary>True if only an unlock opens it: another culture's band, a tier 6 band, a reward-only band.</summary>
        public bool ByUnlock { get; }

        public bool ByMarriage { get; }

        public PriceQuote Quote { get; }

        /// <summary>None if it can be recruited now, otherwise why not (full company, too little gold).</summary>
        public BandFailure Failure { get; }

        public bool CanRecruit => Failure == BandFailure.None;
    }

    /// <summary>
    /// Recruiting bands from the camp, CK3 men-at-arms style. The hero's own culture's recruitable bands of
    /// tiers 2 to 5 are always open, and unlock_band opens any other. The price is the game's recruit price
    /// per man × men × the company factor with the new band counted, then band_recruit_cost. Holds no state,
    /// so LoaServices makes one on demand. Design: "Troops and rewards", Recruiting from the camp. Decisions
    /// are in docs/tasks/C03-camp-recruitment.md.
    /// </summary>
    public sealed class CampRecruitment
    {
        public const int MinTier = 2;

        public const int MaxTier = 5;

        /// <summary>The band's Source, for the ledger and the console.</summary>
        public const string Source = "camp";

        private readonly BandService _bands;
        private readonly ITroopWorld _troops;
        private readonly IGameWorld _world;
        private readonly ModifierService _modifiers;
        private readonly BandUnlocks _unlocks;
        private readonly ContentRegistry<BandTemplate>? _templates;
        private readonly Func<string?>? _alliedCulture;
        private readonly Func<string, bool>? _patronage;
        private readonly Func<string, bool>? _outlawRecruitment;

        public CampRecruitment(BandService bands, ITroopWorld troops, IGameWorld world, ModifierService modifiers, BandUnlocks unlocks,
            ContentRegistry<BandTemplate>? templates, Func<string?>? alliedCulture = null,
            Func<string, bool>? patronage = null, Func<string, bool>? outlawRecruitment = null)
        {
            _bands = bands ?? throw new ArgumentNullException(nameof(bands));
            _troops = troops ?? throw new ArgumentNullException(nameof(troops));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
            _unlocks = unlocks ?? throw new ArgumentNullException(nameof(unlocks));
            _templates = templates;
            _alliedCulture = alliedCulture;
            _patronage = patronage;
            _outlawRecruitment = outlawRecruitment;
        }

        /// <summary>The player hero's culture id, or null.</summary>
        public string? HeroCultureId => _world.MainHeroId is string hero ? _world.GetCultureId(hero) : null;

        /// <summary>
        /// True if the culture rule opens the band for a hero of <paramref name="heroCultureId"/>: recruitable,
        /// tier 2 to 5, and meant for that culture. Unlocks are checked separately.
        /// </summary>
        public static bool IsOpenByCulture(BandTemplate template, TroopInfo troop, string? heroCultureId) =>
            template.Recruitable
            && troop.Tier >= MinTier && troop.Tier <= MaxTier
            && template.IsForCulture(heroCultureId, troop.CultureId);

        public static bool IsOpenByAlliance(BandTemplate template, TroopInfo troop, string? heroCultureId, string? alliedCultureId) =>
            !string.IsNullOrEmpty(alliedCultureId)
            && !string.Equals(heroCultureId, alliedCultureId, StringComparison.Ordinal)
            && IsOpenByCulture(template, troop, alliedCultureId);

        /// <summary>
        /// Every band the camp offers now, open or greyed out: own-culture bands first, then unlocked ones, each
        /// by tier then id. Bands whose troop is missing from the game are left out.
        /// </summary>
        public IReadOnlyList<RecruitChoice> Choices()
        {
            if (_templates == null)
            {
                return Array.Empty<RecruitChoice>();
            }

            _bands.Reconcile();
            var culture = HeroCultureId;
            var alliedCulture = _alliedCulture?.Invoke();
            var gold = Gold();
            var choices = new List<RecruitChoice>();
            foreach (var entry in _templates.Entries)
            {
                var choice = ChoiceFor(entry.Value, culture, alliedCulture, gold);
                if (choice != null && choice.Failure != BandFailure.NotRecruitable)
                {
                    choices.Add(choice);
                }
            }

            return choices
                .OrderBy(c => c.ByUnlock)
                .ThenBy(c => c.Troop.Tier)
                .ThenBy(c => c.Template.Id, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>The camp's offer of one band, or null if no loaded band has the id or its troop is missing.</summary>
        public RecruitChoice? Choice(string templateId)
        {
            var template = _templates?.Find(templateId);
            if (template == null)
            {
                return null;
            }

            _bands.Reconcile();
            return ChoiceFor(template, HeroCultureId, _alliedCulture?.Invoke(), Gold());
        }

        /// <summary>What recruiting the band costs now, with the company factor counting the new band.</summary>
        public PriceQuote Quote(BandTemplate template)
        {
            if (template == null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            var ledger = _bands.Ledger;
            var factor = BandService.CompanyFactorFor(ledger.Count + 1, ledger.TotalFullSize + template.Size);
            return PriceQuote.Create(_troops.GetRecruitCost(template.TroopId), template.Size, factor, _modifiers.Calculate(StatKeys.BandRecruitCost), PriceQuote.RecruitmentMarkup);
        }

        /// <summary>Recruits a band: checks it is open, takes the gold and adds the full band to the party.</summary>
        public BandResult Recruit(string templateId)
        {
            var template = _templates?.Find(templateId);
            if (template == null)
            {
                return BandResult.Fail(BandFailure.UnknownBand);
            }

            _bands.Reconcile();
            var choice = ChoiceFor(template, HeroCultureId, _alliedCulture?.Invoke(), Gold());
            if (choice == null)
            {
                return BandResult.Fail(BandFailure.NoTroop);
            }

            if (!choice.CanRecruit)
            {
                return BandResult.Fail(choice.Failure);
            }

            if (!_bands.TryPay(choice.Quote.Total, out var failure))
            {
                return BandResult.Fail(failure);
            }

            var given = _bands.Give(template, Source);
            if (!given.Ok)
            {
                // No men joined, so hand the gold back.
                if (choice.Quote.Total > 0 && _world.MainHeroId is string hero)
                {
                    _world.ChangeGold(hero, choice.Quote.Total);
                }

                return given;
            }

            return BandResult.Done(given.Band!, given.Men, choice.Quote.Total);
        }

        private RecruitChoice? ChoiceFor(BandTemplate template, string? culture, string? alliedCulture, int gold)
        {
            var troop = _troops.GetTroop(template.TroopId);
            if (troop == null)
            {
                return null;
            }

            var outlaw = _outlawRecruitment != null;
            var byCulture = !outlaw && IsOpenByCulture(template, troop, culture);
            var unlocked = outlaw ? template.Bandit || _outlawRecruitment!(troop.Id) : _unlocks.IsUnlocked(template.Id) || _patronage?.Invoke(troop.Id) == true;
            var byMarriage = !outlaw && !byCulture && !unlocked && IsOpenByAlliance(template, troop, culture, alliedCulture);
            var quote = Quote(template);
            BandFailure failure;
            if (!byCulture && !unlocked && !byMarriage)
            {
                failure = BandFailure.NotRecruitable;
            }
            else if (!_bands.HasRoom)
            {
                failure = BandFailure.OverCapacity;
            }
            else if (gold < quote.Total)
            {
                failure = BandFailure.NotEnoughGold;
            }
            else
            {
                failure = BandFailure.None;
            }

            return new RecruitChoice(template, troop, !byCulture, quote, failure, byMarriage);
        }

        private int Gold() => _world.MainHeroId is string hero ? _world.GetGold(hero) : 0;
    }
}
