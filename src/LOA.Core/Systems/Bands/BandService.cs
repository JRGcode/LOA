using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Systems.Provisions;
using LOA.Services.Scripting;

namespace LOA.Systems.Bands
{
    /// <summary>Why a band action didn't happen. The menus and console turn these into text.</summary>
    public enum BandFailure
    {
        None,
        NoTroop,
        NoMenAdded,
        NotFound,
        AlreadyFull,
        NotEnoughGold,
        NoPlayer,
        OverCapacity,
        UnknownBand,
        NotRecruitable,
        NotEnoughProvisions,
        NoProvisions,
    }

    /// <summary>What a refill is paid with. Design: lost men are refilled "for gold or provisions; the player picks".</summary>
    public enum RefillPayment
    {
        Gold,
        Provisions,
    }

    /// <summary>What a band action did: the band, men moved and gold or provisions paid, or why it failed.</summary>
    public sealed class BandResult
    {
        private BandResult(BandFailure failure, Band? band, int men, int gold, bool overCapacity, int provisions)
        {
            Failure = failure;
            Band = band;
            Men = men;
            Gold = gold;
            OverCapacity = overCapacity;
            Provisions = provisions;
        }

        public bool Ok => Failure == BandFailure.None;

        public BandFailure Failure { get; }

        public Band? Band { get; }

        /// <summary>Men added (give, recruit, refill) or removed (dismiss).</summary>
        public int Men { get; }

        /// <summary>Gold paid, 0 or more.</summary>
        public int Gold { get; }

        /// <summary>True if the action left the party holding more bands than its capacity.</summary>
        public bool OverCapacity { get; }

        /// <summary>Provisions paid, 0 or more.</summary>
        public int Provisions { get; }

        public static BandResult Fail(BandFailure failure, Band? band = null) => new BandResult(failure, band, 0, 0, false, 0);

        public static BandResult Done(Band band, int men, int gold, bool overCapacity = false, int provisions = 0) =>
            new BandResult(BandFailure.None, band, men, gold, overCapacity, provisions);
    }

    /// <summary>
    /// Band rules over the ledger and the roster: capacity, the company factor, giving, dismissing and
    /// refilling for gold or provisions. Holds no state of its own, so LoaServices makes one on demand. Design: "Troops and rewards",
    /// Unit acquisition. Decisions are in docs/tasks/C01-bands.md and C03-camp-recruitment.md.
    /// </summary>
    public sealed class BandService
    {
        /// <summary>Bands the party holds before camp upgrades and Paths add to roster_capacity.</summary>
        public const int BaseCapacity = 3;

        /// <summary>What each band beyond the first adds to the company factor.</summary>
        public const float FactorPerExtraBand = 0.10f;

        /// <summary>What each man of the bands' total full size adds to the company factor.</summary>
        public const float FactorPerMan = 0.005f;

        private readonly BandLedger _ledger;
        private readonly ITroopWorld _troops;
        private readonly IGameWorld _world;
        private readonly ModifierService _modifiers;
        private readonly IGameClock _clock;
        private readonly ProvisionStore? _provisions;

        public BandService(BandLedger ledger, ITroopWorld troops, IGameWorld world, ModifierService modifiers, IGameClock clock, ProvisionStore? provisions = null)
        {
            _provisions = provisions;
            _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            _troops = troops ?? throw new ArgumentNullException(nameof(troops));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        public BandLedger Ledger => _ledger;

        /// <summary>How many bands the party can hold: 3 plus roster_capacity, never below 0.</summary>
        public int Capacity
        {
            get
            {
                var value = CapacityBreakdown.ApplyTo(BaseCapacity);
                return float.IsNaN(value) ? BaseCapacity : Math.Max(0, (int)Math.Round(value, MidpointRounding.AwayFromZero));
            }
        }

        /// <summary>The roster_capacity modifiers, for the capacity tooltip.</summary>
        public StatBreakdown CapacityBreakdown => _modifiers.Calculate(StatKeys.RosterCapacity);

        public bool HasRoom => _ledger.Count < Capacity;

        /// <summary>
        /// The multiplier on every recruit and refill price: 1 + 0.10 for each band beyond the first + 0.005 for
        /// each man of full size. 3 bands of 12 is ×1.38; 6 bands of 10 is ×1.8.
        /// </summary>
        public static float CompanyFactorFor(int bands, int fullSize) =>
            1f + (FactorPerExtraBand * Math.Max(0, bands - 1)) + (FactorPerMan * Math.Max(0, fullSize));

        /// <summary>The company factor for the bands the party holds now.</summary>
        public float CompanyFactor => CompanyFactorFor(_ledger.Count, _ledger.TotalFullSize);

        /// <summary>Brings each band's Current up to date with the roster. Returns unbanded men per troop id.</summary>
        public IReadOnlyDictionary<string, int> Reconcile() => _ledger.Reconcile(_troops.GetPartyCount);

        /// <summary>
        /// Adds a full band from a template to the party: the men join the roster and the band joins the
        /// ledger. Capacity is not checked: rewards and the console may go over it (the result says so).
        /// </summary>
        public BandResult Give(BandTemplate template, string source)
        {
            if (template == null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            if (_troops.GetTroop(template.TroopId) == null)
            {
                return BandResult.Fail(BandFailure.NoTroop);
            }

            Reconcile();
            var added = _troops.AddToParty(template.TroopId, template.Size);
            if (added <= 0)
            {
                return BandResult.Fail(BandFailure.NoMenAdded);
            }

            var band = _ledger.Add(template.Id, template.TroopId, template.Size, _clock.Now, source, added);
            Reconcile();
            return BandResult.Done(band, added, 0, _ledger.Count > Capacity);
        }

        /// <summary>Sends a band's men away and drops it from the ledger.</summary>
        public BandResult Dismiss(int number)
        {
            Reconcile();
            var band = _ledger.Find(number);
            if (band == null)
            {
                return BandResult.Fail(BandFailure.NotFound);
            }

            var removed = band.Current > 0 ? _troops.RemoveFromParty(band.TroopId, band.Current) : 0;
            _ledger.Remove(number);
            Reconcile();
            return BandResult.Done(band, removed, 0);
        }

        /// <summary>
        /// The price of refilling a band: the game's recruit price per missing man × the company factor, then
        /// band_refill_cost.
        /// </summary>
        public PriceQuote QuoteRefill(Band band)
        {
            if (band == null)
            {
                throw new ArgumentNullException(nameof(band));
            }

            return PriceQuote.Create(_troops.GetRecruitCost(band.TroopId), band.Missing, CompanyFactor, _modifiers.Calculate(StatKeys.BandRefillCost));
        }

        /// <summary>
        /// The price of refilling a band in provisions: provisions per man by tier (ProvisionRules.RefillPerMan)
        /// x missing men x the company factor, then band_refill_cost.
        /// </summary>
        public PriceQuote QuoteRefillInProvisions(Band band)
        {
            if (band == null)
            {
                throw new ArgumentNullException(nameof(band));
            }

            var troop = _troops.GetTroop(band.TroopId);
            var perMan = troop == null ? 0 : ProvisionRules.RefillPerMan(troop.Tier, troop.IsMounted);
            return PriceQuote.Create(perMan, band.Missing, CompanyFactor, _modifiers.Calculate(StatKeys.BandRefillCost));
        }

        /// <summary>The price of refilling a band, in gold or provisions.</summary>
        public PriceQuote QuoteRefill(Band band, RefillPayment payment) =>
            payment == RefillPayment.Provisions ? QuoteRefillInProvisions(band) : QuoteRefill(band);

        /// <summary>Refills one band to full for gold, from anywhere.</summary>
        public BandResult Refill(int number) => Refill(number, RefillPayment.Gold);

        /// <summary>Refills one band to full, paid in gold or provisions.</summary>
        public BandResult Refill(int number, RefillPayment payment)
        {
            Reconcile();
            var band = _ledger.Find(number);
            if (band == null)
            {
                return BandResult.Fail(BandFailure.NotFound);
            }

            return RefillReconciled(band, payment);
        }

        /// <summary>Refills every band that is short, in band order, while the gold lasts.</summary>
        public IReadOnlyList<BandResult> RefillAll() => RefillAll(RefillPayment.Gold);

        /// <summary>Refills every band that is short, in band order, while the gold or provisions last.</summary>
        public IReadOnlyList<BandResult> RefillAll(RefillPayment payment)
        {
            Reconcile();
            var results = new List<BandResult>();
            foreach (var band in _ledger.Bands.Where(b => !b.IsFull).ToList())
            {
                results.Add(RefillReconciled(band, payment));
            }

            return results;
        }

        /// <summary>The cost of refilling every band that is short, and how many men that is.</summary>
        public int QuoteRefillAll(out int men) => QuoteRefillAll(RefillPayment.Gold, out men);

        /// <summary>The cost in gold or provisions of refilling every band that is short, and how many men that is.</summary>
        public int QuoteRefillAll(RefillPayment payment, out int men)
        {
            Reconcile();
            men = 0;
            var total = 0L;
            foreach (var band in _ledger.Bands.Where(b => !b.IsFull))
            {
                men += band.Missing;
                total += QuoteRefill(band, payment).Total;
            }

            return (int)Math.Min(int.MaxValue, total);
        }

        /// <summary>Takes gold from the player. False if there is no player or not enough gold.</summary>
        internal bool TryPay(int cost, out BandFailure failure)
        {
            var hero = _world.MainHeroId;
            if (string.IsNullOrEmpty(hero))
            {
                failure = BandFailure.NoPlayer;
                return false;
            }

            if (cost > 0 && _world.GetGold(hero!) < cost)
            {
                failure = BandFailure.NotEnoughGold;
                return false;
            }

            if (cost > 0)
            {
                _world.ChangeGold(hero!, -cost);
            }

            failure = BandFailure.None;
            return true;
        }

        /// <summary>Takes whole provisions from the store. False if there is no store or not enough.</summary>
        internal bool TryPayProvisions(int cost, out BandFailure failure)
        {
            if (_provisions == null)
            {
                failure = BandFailure.NoProvisions;
                return false;
            }

            if (cost > 0 && _provisions.Amount < cost)
            {
                failure = BandFailure.NotEnoughProvisions;
                return false;
            }

            if (cost > 0)
            {
                _provisions.Amount -= cost;
            }

            failure = BandFailure.None;
            return true;
        }

        private BandResult RefillReconciled(Band band, RefillPayment payment)
        {
            if (band.IsFull)
            {
                return BandResult.Fail(BandFailure.AlreadyFull, band);
            }

            if (_troops.GetTroop(band.TroopId) == null)
            {
                return BandResult.Fail(BandFailure.NoTroop, band);
            }

            var quote = QuoteRefill(band, payment);
            var paid = payment == RefillPayment.Provisions
                ? TryPayProvisions(quote.Total, out var failure)
                : TryPay(quote.Total, out failure);
            if (!paid)
            {
                return BandResult.Fail(failure, band);
            }

            var added = _troops.AddToParty(band.TroopId, band.Missing);
            Reconcile();
            return payment == RefillPayment.Provisions
                ? BandResult.Done(band, added, 0, provisions: quote.Total)
                : BandResult.Done(band, added, quote.Total);
        }
    }
}
