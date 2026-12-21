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
        AtUnitCap,
        AtBaseSize,

        /// <summary>The band's troops are above the tier the camp can recruit (CampRecruitment.MaxTierNow).</summary>
        TierLocked,

        /// <summary>The band's troop type has nothing to upgrade to.</summary>
        NoPromotion,

        /// <summary>The band's pooled experience is short of what its men need to upgrade.</summary>
        NotEnoughXp,

        /// <summary>The band hasn't fought enough battles at its rank to be promoted (BandBond.BattlesForTier).</summary>
        NotBattleTested,

        NotEnoughPrestige,

        /// <summary>No band of the troop it would upgrade to is open to the player: unlock it first.</summary>
        TargetLocked,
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
    /// Unit acquisition.
    /// </summary>
    public sealed class BandService
    {
        /// <summary>Bands the party holds before camp upgrades and Paths add to roster_capacity.</summary>
        public const int BaseCapacity = 2;

        /// <summary>How many times its base size a band can grow to before camp upgrades and Paths add to band_unit_cap.</summary>
        public const int BaseUnitCap = 1;

        /// <summary>The modifier source for the band unit cap the clan's tier gives.</summary>
        public const string ClanTierSourceId = "loa_clan_tier";

        /// <summary>The modifier source of the sworn bands' hit points.</summary>
        public const string SwornSourceId = "loa_sworn_bands";

        /// <summary>The first clan tier that raises the band unit cap; each tier from it adds one more.</summary>
        public const int ClanTierCapFrom = 3;

        /// <summary>The band_unit_cap a clan tier gives: nothing up to tier 2, +1 at tier 3, +2 at tier 4, and so on.</summary>
        public static int ClanTierUnitCap(int tier) => Math.Max(0, tier - ClanTierCapFrom + 1);

        /// <summary>The growth fee per man already in the band at full size, as a share of his recruit price.</summary>
        public const float GrowFeeShare = 0.5f;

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
        /// The band unit cap: how many times its base size a band can grow to. 1 plus band_unit_cap, never below 1.
        /// A band of 10 under a cap of 10 can grow to 100.
        /// </summary>
        public int UnitCap
        {
            get
            {
                var value = UnitCapBreakdown.ApplyTo(BaseUnitCap);
                return float.IsNaN(value) ? BaseUnitCap : Math.Max(1, (int)Math.Round(value, MidpointRounding.AwayFromZero));
            }
        }

        /// <summary>The band_unit_cap modifiers, for the unit cap tooltip.</summary>
        public StatBreakdown UnitCapBreakdown => _modifiers.Calculate(StatKeys.BandUnitCap);

        /// <summary>
        /// Puts in the band unit cap the clan's tier gives (<see cref="ClanTierUnitCap"/>), under one source named
        /// sourceName, replacing what was there. Returns the bonus, 0 when the tier gives none.
        /// </summary>
        /// <summary>
        /// Keeps the sworn bands' hit points in the modifier stack: <see cref="BandBond.SwornHitPoints"/> while any band is
        /// sworn, named for the tooltip, and gone when none is. The battle models give them to the men of the sworn bands only.
        /// </summary>
        public bool ApplySworn(string sourceName)
        {
            _modifiers.RemoveSource(SwornSourceId);
            var any = _ledger.Bands.Any(BandBond.NeverWalksOut);
            if (any)
            {
                _modifiers.Add(new Modifier(StatKeys.SwornBandHitPoints, BandBond.SwornHitPoints, ModifierKind.Flat, SwornSourceId, sourceName));
            }

            return any;
        }

        public int ApplyClanTier(int tier, string sourceName)
        {
            _modifiers.RemoveSource(ClanTierSourceId);
            var bonus = ClanTierUnitCap(tier);
            if (bonus > 0)
            {
                _modifiers.Add(new Modifier(StatKeys.BandUnitCap, bonus, ModifierKind.Flat, ClanTierSourceId, sourceName));
            }

            return bonus;
        }

        /// <summary>The most men a band can hold when full: its base size × the unit cap.</summary>
        public int MaxSizeOf(Band band) => (band ?? throw new ArgumentNullException(nameof(band))).BaseSize * UnitCap;

        /// <summary>True if the band is below the unit cap and can grow by another base size.</summary>
        public bool CanGrowInSize(Band band) => (band ?? throw new ArgumentNullException(nameof(band))).FullSize + band.BaseSize <= MaxSizeOf(band);

        /// <summary>
        /// The fee to grow a band by one base size: half the recruit price for each man of its full size now ×
        /// the company factor, then band_grow_cost. Each step costs more than the last. The new men are then
        /// paid for with a normal refill.
        /// </summary>
        public PriceQuote QuoteGrow(Band band)
        {
            if (band == null)
            {
                throw new ArgumentNullException(nameof(band));
            }

            var perMan = (int)Math.Ceiling(_troops.GetRecruitCost(band.TroopId) * GrowFeeShare);
            return PriceQuote.Create(perMan, band.FullSize, CompanyFactor, _modifiers.Calculate(StatKeys.BandGrowCost),
                tierMarkup: PriceQuote.TierMarkupFor(_troops.GetTroop(band.TroopId)?.Tier ?? 0));
        }

        /// <summary>
        /// Grows a band by one base size for a fee in gold. No men join: the band's new places are filled by a
        /// refill. Fails at the unit cap. Result.Men is the new places.
        /// </summary>
        public BandResult Grow(int number)
        {
            Reconcile();
            var band = _ledger.Find(number);
            if (band == null)
            {
                return BandResult.Fail(BandFailure.NotFound);
            }

            if (!CanGrowInSize(band))
            {
                return BandResult.Fail(BandFailure.AtUnitCap, band);
            }

            if (_troops.GetTroop(band.TroopId) == null)
            {
                return BandResult.Fail(BandFailure.NoTroop, band);
            }

            var quote = QuoteGrow(band);
            if (!TryPay(quote.Total, out var failure))
            {
                return BandResult.Fail(failure, band);
            }

            band.FullSize += band.BaseSize;
            Reconcile();
            return BandResult.Done(band, band.BaseSize, quote.Total);
        }

        /// <summary>True if the band has grown and can shrink by one base size.</summary>
        public bool CanShrink(Band band) => (band ?? throw new ArgumentNullException(nameof(band))).FullSize - band.BaseSize >= band.BaseSize;

        /// <summary>
        /// Shrinks a band by one base size, never below its base size. Men above the new full size leave the party;
        /// men who were outside any band before stay. The growth fee is not paid back. Result.Men is the men who left.
        /// </summary>
        public BandResult Shrink(int number)
        {
            Reconcile();
            var band = _ledger.Find(number);
            if (band == null)
            {
                return BandResult.Fail(BandFailure.NotFound);
            }

            if (!CanShrink(band))
            {
                return BandResult.Fail(BandFailure.AtBaseSize, band);
            }

            var before = band.Current;
            band.FullSize -= band.BaseSize;
            var letGo = Math.Max(0, before - band.FullSize);
            var unbanded = Reconcile();
            var removed = 0;
            if (letGo > 0 && unbanded.TryGetValue(band.TroopId, out var spare) && spare > 0)
            {
                // A later band of the same troop that is short keeps the men it can take; the rest leave.
                removed = _troops.RemoveFromParty(band.TroopId, Math.Min(spare, letGo));
            }

            Reconcile();
            return BandResult.Done(band, removed, 0);
        }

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

        /// <summary>
        /// The weakest band that could walk out: the smallest share of its full size in the roster, the newest of equals.
        /// Sworn bands (BandBond) never walk out, so they are never picked. Null with no such band.
        /// </summary>
        public static Band? WeakestBand(BandLedger ledger) =>
            (ledger ?? throw new ArgumentNullException(nameof(ledger))).Bands
                .Where(b => !BandBond.NeverWalksOut(b))
                .OrderBy(b => (float)b.Current / Math.Max(1, b.FullSize)).ThenByDescending(b => b.Number).FirstOrDefault();

        /// <summary>How full the weakest band is, 0 to 1, or null with no bands.</summary>
        public static float? WeakestShare(BandLedger ledger)
        {
            var band = WeakestBand(ledger);
            return band == null ? (float?)null : (float)band.Current / Math.Max(1, band.FullSize);
        }

        /// <summary>
        /// A battle is over: every band with men in the line fights it, if it counts (BandBond.Counts). Returns how many
        /// bands gained a battle, and the bands that crossed into a new bond level.
        /// </summary>
        public int RecordBattle(int enemyMen, int ownMen, List<Band>? bonded = null)
        {
            if (!BandBond.Counts(enemyMen, ownMen))
            {
                return 0;
            }

            Reconcile();
            var gained = 0;
            foreach (var band in _ledger.Bands)
            {
                if (band.Current <= 0)
                {
                    continue;
                }

                var before = BandBond.LevelOf(band);
                band.Battles++;
                band.RankBattles++;
                gained++;
                if (BandBond.LevelOf(band) != before)
                {
                    bonded?.Add(band);
                }
            }

            return gained;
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

            return PriceQuote.Create(_troops.GetRecruitCost(band.TroopId), band.Missing, CompanyFactor, _modifiers.Calculate(StatKeys.BandRefillCost),
                tierMarkup: PriceQuote.TierMarkupFor(_troops.GetTroop(band.TroopId)?.Tier ?? 0));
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
            // Provisions are not marked up: the band markup is on gold prices.
            return PriceQuote.Create(perMan, band.Missing, CompanyFactor, _modifiers.Calculate(StatKeys.BandRefillCost), markup: 1d);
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
