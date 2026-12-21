using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Scripting;
using LOA.Systems.Prestige;

namespace LOA.Systems.Bands
{
    /// <summary>One way a band can be promoted: to one troop type its own can upgrade to, with the price and what is short.</summary>
    public sealed class PromotionOption
    {
        public PromotionOption(string targetId, string targetName, int targetTier, int men, int xpPerMan, int xpNeeded, int xpPool, int gold, int prestige, BandFailure failure, int battles = 0, int battlesNeeded = 0)
        {
            Battles = battles;
            BattlesNeeded = battlesNeeded;
            TargetId = targetId;
            TargetName = targetName;
            TargetTier = targetTier;
            Men = men;
            XpPerMan = xpPerMan;
            XpNeeded = xpNeeded;
            XpPool = xpPool;
            Gold = gold;
            Prestige = prestige;
            Failure = failure;
        }

        public string TargetId { get; }

        public string TargetName { get; }

        public int TargetTier { get; }

        /// <summary>The men who would be promoted: all of the band's men in the roster.</summary>
        public int Men { get; }

        /// <summary>The experience one man needs to upgrade to the target.</summary>
        public int XpPerMan { get; }

        /// <summary>The experience the whole band needs: <see cref="XpPerMan"/> for each man.</summary>
        public int XpNeeded { get; }

        /// <summary>The experience the band holds in its shared pool.</summary>
        public int XpPool { get; }

        /// <summary>The battles the band has fought at its current rank.</summary>
        public int Battles { get; }

        /// <summary>The battles at its rank it needs before this promotion (BandBond.BattlesForTier).</summary>
        public int BattlesNeeded { get; }

        public int Gold { get; }

        public int Prestige { get; }

        public BandFailure Failure { get; }

        public bool CanPromote => Failure == BandFailure.None;
    }

    /// <summary>
    /// Promotion by band: the men of a band share one pool of experience (the roster's pooled experience for their
    /// troop type, split between bands of the same type by their men), and the whole band moves up to the next troop
    /// type at once. The pool must hold what every man in the band needs to upgrade (the game's own experience cost
    /// each). It costs the gold of the troop the band moves to, per man, and Prestige of 25 per tier of that troop.
    /// It also needs the battles of a rank (BandBond): a band is promoted for what it has been through, not for experience alone. The target must be a band the player could recruit from the camp now: unlocked, and within the tier ladder.
    /// Experience beyond what the promotion needs goes with the men to their new type. Plain C#.
    /// </summary>
    public sealed class BandPromotion
    {
        public const int PrestigePerTier = 25;

        private readonly BandService _bands;
        private readonly CampRecruitment _recruitment;
        private readonly ITroopWorld _troops;
        private readonly IGameWorld _world;
        private readonly PrestigeStore _prestige;

        public BandPromotion(BandService bands, CampRecruitment recruitment, ITroopWorld troops, IGameWorld world, PrestigeStore prestige)
        {
            _bands = bands ?? throw new ArgumentNullException(nameof(bands));
            _recruitment = recruitment ?? throw new ArgumentNullException(nameof(recruitment));
            _troops = troops ?? throw new ArgumentNullException(nameof(troops));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _prestige = prestige ?? throw new ArgumentNullException(nameof(prestige));
        }

        /// <summary>The Prestige a promotion to a troop of this tier costs.</summary>
        public static int PrestigeFor(int targetTier) => Math.Max(1, targetTier) * PrestigePerTier;

        /// <summary>The share of the roster's pooled experience for the band's troop type that belongs to this band.</summary>
        public int PoolOf(Band band)
        {
            if (band == null)
            {
                throw new ArgumentNullException(nameof(band));
            }

            var inRoster = Math.Max(_troops.GetPartyCount(band.TroopId), band.Current);
            return inRoster <= 0 || band.Current <= 0
                ? 0
                : (int)((long)Math.Max(0, _troops.GetPartyXp(band.TroopId)) * band.Current / inRoster);
        }

        /// <summary>Every upgrade the band's troop has, each with its price and what is short. Empty at the end of a tree.</summary>
        public IReadOnlyList<PromotionOption> OptionsFor(Band band)
        {
            if (band == null)
            {
                throw new ArgumentNullException(nameof(band));
            }

            _bands.Reconcile();
            var options = new List<PromotionOption>();
            foreach (var targetId in _troops.UpgradeTargets(band.TroopId))
            {
                var option = OptionFor(band, targetId);
                if (option != null)
                {
                    options.Add(option);
                }
            }

            return options;
        }

        public PromotionOption? OptionFor(Band band, string targetId)
        {
            var target = _troops.GetTroop(targetId);
            if (target == null || !_troops.UpgradeTargets(band.TroopId).Contains(targetId))
            {
                return null;
            }

            var men = Math.Max(0, band.Current);
            var perMan = _troops.GetUpgradeXpCost(band.TroopId, targetId);
            var needed = perMan * men;
            var pool = PoolOf(band);
            var gold = _troops.GetRecruitCost(targetId) * men;
            var prestige = PrestigeFor(target.Tier);
            var battlesNeeded = BandBond.BattlesForTier(target.Tier);
            var failure = BandFailure.None;
            if (men <= 0)
            {
                failure = BandFailure.NoMenAdded;
            }
            else if (!_recruitment.IsTroopOpen(targetId))
            {
                failure = BandFailure.TargetLocked;
            }
            else if (band.RankBattles < battlesNeeded)
            {
                failure = BandFailure.NotBattleTested;
            }
            else if (pool < needed)
            {
                failure = BandFailure.NotEnoughXp;
            }
            else if (_prestige.Whole < prestige)
            {
                failure = BandFailure.NotEnoughPrestige;
            }
            else if (_world.MainHeroId is string hero && _world.GetGold(hero) < gold)
            {
                failure = BandFailure.NotEnoughGold;
            }

            return new PromotionOption(targetId, target.Name, target.Tier, men, perMan, needed, pool, gold, prestige, failure, band.RankBattles, battlesNeeded);
        }

        /// <summary>Promotes the whole band to the target troop type: takes the gold, Prestige and experience, and swaps its men.</summary>
        public BandResult Promote(int number, string targetId)
        {
            _bands.Reconcile();
            var band = _bands.Ledger.Find(number);
            if (band == null)
            {
                return BandResult.Fail(BandFailure.NotFound);
            }

            if (_troops.UpgradeTargets(band.TroopId).Count == 0)
            {
                return BandResult.Fail(BandFailure.NoPromotion, band);
            }

            var option = OptionFor(band, targetId);
            if (option == null)
            {
                return BandResult.Fail(BandFailure.NoPromotion, band);
            }

            if (!option.CanPromote)
            {
                return BandResult.Fail(option.Failure, band);
            }

            if (!_bands.TryPay(option.Gold, out var payFailure))
            {
                return BandResult.Fail(payFailure, band);
            }

            if (!_prestige.TrySpend(option.Prestige))
            {
                RefundGold(option.Gold);
                return BandResult.Fail(BandFailure.NotEnoughPrestige, band);
            }

            var from = band.TroopId;
            var allocated = PoolOf(band);
            var rosterXp = Math.Max(0, _troops.GetPartyXp(from));
            var men = option.Men;
            var removed = _troops.RemoveFromParty(from, men);
            var added = removed > 0 ? _troops.AddToParty(targetId, removed) : 0;
            if (added < removed)
            {
                // The new men couldn't join: put the old ones back and hand everything back.
                _troops.AddToParty(from, removed - added);
                RefundGold(option.Gold);
                _prestige.Amount += option.Prestige;
                return BandResult.Fail(BandFailure.NoMenAdded, band);
            }

            _troops.SetPartyXp(from, rosterXp - allocated);
            var surplus = Math.Max(0, allocated - option.XpNeeded);
            if (surplus > 0)
            {
                _troops.SetPartyXp(targetId, _troops.GetPartyXp(targetId) + surplus);
            }

            band.TroopId = targetId;
            band.RankBattles = 0;
            _bands.Reconcile();
            return BandResult.Done(band, added, option.Gold);
        }

        private void RefundGold(int gold)
        {
            if (gold > 0 && _world.MainHeroId is string hero)
            {
                _world.ChangeGold(hero, gold);
            }
        }
    }
}
