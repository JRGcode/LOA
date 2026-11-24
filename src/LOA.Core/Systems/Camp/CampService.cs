using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;

namespace LOA.Systems.Camp
{
    /// <summary>Why a camp action didn't happen.</summary>
    public enum CampFailure
    {
        None,

        /// <summary>No upgrade or purpose has that id.</summary>
        NotFound,

        /// <summary>Another upgrade is being built.</summary>
        BuildInProgress,

        /// <summary>The upgrade has no tier left to build.</summary>
        MaxTier,

        NotEnoughGold,

        /// <summary>Nothing is being built.</summary>
        NoBuild,

        /// <summary>That is already the company's purpose.</summary>
        SamePurpose,

        /// <summary>The purpose was changed less than a year ago.</summary>
        PurposeCooldown,
    }

    /// <summary>What a camp action did: ok or why not, plus the gold and tier involved.</summary>
    public sealed class CampResult
    {
        private CampResult(CampFailure failure, string? id, int tier, int gold, bool finished)
        {
            Failure = failure;
            Id = id;
            Tier = tier;
            Gold = gold;
            Finished = finished;
        }

        public bool Ok => Failure == CampFailure.None;

        public CampFailure Failure { get; }

        /// <summary>The upgrade or purpose acted on.</summary>
        public string? Id { get; }

        public int Tier { get; }

        /// <summary>Gold paid (or refunded, for a cancel).</summary>
        public int Gold { get; }

        /// <summary>True when the build finished, at once (a tier of 0 days) or on this day.</summary>
        public bool Finished { get; }

        public static CampResult Fail(CampFailure failure, string? id = null) => new CampResult(failure, id, 0, 0, false);

        public static CampResult Success(string id, int tier, int gold, bool finished = false) => new CampResult(CampFailure.None, id, tier, gold, finished);
    }

    /// <summary>One upgrade as the camp menu lists it: where it stands and what its next tier costs.</summary>
    public sealed class CampUpgradeChoice
    {
        public CampUpgradeChoice(CampUpgradeTemplate template, int tier, CampTier? next, CampFailure failure)
        {
            Template = template;
            Tier = tier;
            Next = next;
            Failure = failure;
        }

        public CampUpgradeTemplate Template { get; }

        /// <summary>The tier built so far, 0 for none.</summary>
        public int Tier { get; }

        /// <summary>The next tier to build, or null at the top tier.</summary>
        public CampTier? Next { get; }

        /// <summary>None if the next tier can be started now.</summary>
        public CampFailure Failure { get; }

        public bool CanBuild => Failure == CampFailure.None;
    }

    /// <summary>
    /// The camp's rules (C05), with no game code: building upgrades tier by tier with gold and days, one at a
    /// time and from anywhere; choosing the company purpose; and keeping the camp's bonuses in the modifier
    /// service. Gold only for now; Prestige prices come with the Prestige system.
    /// </summary>
    public sealed class CampService
    {
        /// <summary>Every camp bonus's source id starts with this, so they can all be cleared at once.</summary>
        public const string SourcePrefix = "loa_camp:";

        /// <summary>The gold price of changing purpose after the first, free, choice. Prestige replaces it later.</summary>
        public const int PurposeChangeGold = 2000;

        private readonly CampState _state;
        private readonly ContentRegistry<CampUpgradeTemplate>? _upgrades;
        private readonly ContentRegistry<CampPurposeTemplate>? _purposes;
        private readonly IGameWorld _world;
        private readonly ModifierService _modifiers;
        private readonly IGameClock _clock;
        private readonly double _purposeCooldownDays;

        public CampService(CampState state, ContentRegistry<CampUpgradeTemplate>? upgrades, ContentRegistry<CampPurposeTemplate>? purposes,
            IGameWorld world, ModifierService modifiers, IGameClock clock, double purposeCooldownDays)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _upgrades = upgrades;
            _purposes = purposes;
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _purposeCooldownDays = purposeCooldownDays;
        }

        public CampState State => _state;

        /// <summary>The cooldown between purpose changes, in days (a campaign year in game).</summary>
        public double PurposeCooldownDays => _purposeCooldownDays;

        /// <summary>Every loaded upgrade, in camp order.</summary>
        public IReadOnlyList<CampUpgradeTemplate> Upgrades =>
            (_upgrades?.Entries.Select(e => e.Value) ?? Enumerable.Empty<CampUpgradeTemplate>())
                .OrderBy(u => u.Order).ThenBy(u => u.Id, StringComparer.Ordinal).ToList();

        /// <summary>Every loaded purpose, in camp order.</summary>
        public IReadOnlyList<CampPurposeTemplate> Purposes =>
            (_purposes?.Entries.Select(e => e.Value) ?? Enumerable.Empty<CampPurposeTemplate>())
                .OrderBy(p => p.Order).ThenBy(p => p.Id, StringComparer.Ordinal).ToList();

        public CampUpgradeTemplate? FindUpgrade(string id) => _upgrades?.Find(id);

        public CampPurposeTemplate? FindPurpose(string id) => _purposes?.Find(id);

        /// <summary>The current purpose, or null before the first choice or if its content is gone.</summary>
        public CampPurposeTemplate? Purpose => _state.PurposeId == null ? null : FindPurpose(_state.PurposeId);

        /// <summary>The tier an upgrade has reached, never above what its content now defines.</summary>
        public int TierOf(string upgradeId)
        {
            var tier = _state.TierOf(upgradeId);
            var template = FindUpgrade(upgradeId);
            return template == null ? tier : Math.Min(tier, template.Tiers.Count);
        }

        private int Gold => _world.MainHeroId == null ? 0 : _world.GetGold(_world.MainHeroId);

        // ---- Upgrades ----

        public IReadOnlyList<CampUpgradeChoice> UpgradeChoices() => Upgrades.Select(Choice).ToList();

        public CampUpgradeChoice Choice(CampUpgradeTemplate template)
        {
            var tier = TierOf(template.Id);
            var next = template.Tier(tier + 1);
            CampFailure failure;
            if (next == null)
            {
                failure = CampFailure.MaxTier;
            }
            else if (_state.Build != null)
            {
                failure = CampFailure.BuildInProgress;
            }
            else if (Gold < next.Gold)
            {
                failure = CampFailure.NotEnoughGold;
            }
            else
            {
                failure = CampFailure.None;
            }

            return new CampUpgradeChoice(template, tier, next, failure);
        }

        /// <summary>Pays for an upgrade's next tier and starts building it. A 0-day tier is built at once.</summary>
        public CampResult StartBuild(string upgradeId)
        {
            var template = FindUpgrade(upgradeId);
            if (template == null)
            {
                return CampResult.Fail(CampFailure.NotFound, upgradeId);
            }

            var choice = Choice(template);
            if (!choice.CanBuild)
            {
                return CampResult.Fail(choice.Failure, upgradeId);
            }

            var next = choice.Next!;
            var tier = choice.Tier + 1;
            if (next.Gold > 0)
            {
                _world.ChangeGold(_world.MainHeroId!, -next.Gold);
            }

            _state.Build = new CampBuild(upgradeId, tier, next.Days, next.Gold);
            if (next.Days <= 0)
            {
                Complete();
                return CampResult.Success(upgradeId, tier, next.Gold, finished: true);
            }

            return CampResult.Success(upgradeId, tier, next.Gold);
        }

        /// <summary>Stops the build under way and refunds what was paid for it.</summary>
        public CampResult CancelBuild()
        {
            var build = _state.Build;
            if (build == null)
            {
                return CampResult.Fail(CampFailure.NoBuild);
            }

            _state.Build = null;
            if (build.GoldPaid > 0 && _world.MainHeroId != null)
            {
                _world.ChangeGold(_world.MainHeroId, build.GoldPaid);
            }

            return CampResult.Success(build.UpgradeId, build.Tier, build.GoldPaid);
        }

        /// <summary>
        /// One day of building, wherever the party is. Returns the result when the build finishes, or null.
        /// A build whose upgrade or tier has left the content is cancelled and refunded (Finished is false).
        /// </summary>
        public CampResult? AdvanceDay()
        {
            var build = _state.Build;
            if (build == null)
            {
                return null;
            }

            var template = FindUpgrade(build.UpgradeId);
            if (template == null || template.Tier(build.Tier) == null)
            {
                return CancelBuild();
            }

            build.DaysLeft = Math.Max(0, build.DaysLeft - 1);
            if (build.DaysLeft > 0)
            {
                return null;
            }

            Complete();
            return CampResult.Success(build.UpgradeId, build.Tier, build.GoldPaid, finished: true);
        }

        /// <summary>Finishes the build under way now (loa.finish_build). Null if there is none.</summary>
        public CampResult? FinishNow()
        {
            var build = _state.Build;
            if (build == null)
            {
                return null;
            }

            Complete();
            return CampResult.Success(build.UpgradeId, build.Tier, build.GoldPaid, finished: true);
        }

        /// <summary>Sets an upgrade's tier directly (loa.set_upgrade), clamped to its tiers. Drops a build of it without refund.</summary>
        public CampResult SetTier(string upgradeId, int tier)
        {
            var template = FindUpgrade(upgradeId);
            if (template == null)
            {
                return CampResult.Fail(CampFailure.NotFound, upgradeId);
            }

            tier = Math.Max(0, Math.Min(tier, template.Tiers.Count));
            if (_state.Build?.UpgradeId == upgradeId)
            {
                _state.Build = null;
            }

            _state.SetTier(upgradeId, tier);
            ApplyModifiers();
            return CampResult.Success(upgradeId, tier, 0);
        }

        private void Complete()
        {
            var build = _state.Build!;
            _state.Build = null;
            _state.SetTier(build.UpgradeId, Math.Max(build.Tier, _state.TierOf(build.UpgradeId)));
            ApplyModifiers();
        }

        // ---- Purpose ----

        /// <summary>The gold the next purpose choice costs: nothing for the first.</summary>
        public int PurposeCost => _state.PurposeId == null ? 0 : PurposeChangeGold;

        /// <summary>Days until the purpose can change again, 0 if it can now.</summary>
        public double PurposeCooldownLeft
        {
            get
            {
                if (_state.PurposeId == null || _state.PurposeDay == null)
                {
                    return 0;
                }

                return Math.Max(0, _state.PurposeDay.Value + _purposeCooldownDays - _clock.Now);
            }
        }

        /// <summary>Why the purpose can't be changed to this one now, or None.</summary>
        public CampFailure WhyNotPurpose(string purposeId)
        {
            if (FindPurpose(purposeId) == null)
            {
                return CampFailure.NotFound;
            }

            if (_state.PurposeId == purposeId)
            {
                return CampFailure.SamePurpose;
            }

            if (PurposeCooldownLeft > 0)
            {
                return CampFailure.PurposeCooldown;
            }

            return Gold < PurposeCost ? CampFailure.NotEnoughGold : CampFailure.None;
        }

        /// <summary>Chooses the company purpose. The first is free; later changes cost gold and start the cooldown again.</summary>
        public CampResult ChoosePurpose(string purposeId)
        {
            var failure = WhyNotPurpose(purposeId);
            if (failure != CampFailure.None)
            {
                return CampResult.Fail(failure, purposeId);
            }

            var cost = PurposeCost;
            if (cost > 0)
            {
                _world.ChangeGold(_world.MainHeroId!, -cost);
            }

            _state.PurposeId = purposeId;
            _state.PurposeDay = _clock.Now;
            ApplyModifiers();
            return CampResult.Success(purposeId, 0, cost);
        }

        /// <summary>Lets the purpose change at once (loa.reset_purpose_cooldown).</summary>
        public void ResetPurposeCooldown()
        {
            if (_state.PurposeDay != null)
            {
                _state.PurposeDay = _clock.Now - _purposeCooldownDays;
            }
        }

        // ---- Bonuses ----

        public static string UpgradeSource(string upgradeId) => SourcePrefix + "upgrade:" + upgradeId;

        public static string PurposeSource(string purposeId) => SourcePrefix + "purpose:" + purposeId;

        /// <summary>
        /// Puts the camp's bonuses in the modifier service to match the state: each built upgrade's tier, and
        /// the purpose unless it is upcoming. Clears the old ones first, so calling it again is safe.
        /// </summary>
        public void ApplyModifiers()
        {
            ClearModifiers();
            foreach (var upgrade in Upgrades)
            {
                var tier = upgrade.Tier(TierOf(upgrade.Id));
                if (tier == null)
                {
                    continue;
                }

                var source = UpgradeSource(upgrade.Id);
                var name = upgrade.Name ?? upgrade.Id;
                foreach (var m in tier.Modifiers)
                {
                    _modifiers.Add(new Modifier(m.Stat, m.Value, m.Kind, source, name));
                }
            }

            var purpose = Purpose;
            if (purpose != null && !purpose.Upcoming)
            {
                var source = PurposeSource(purpose.Id);
                var name = purpose.Name ?? purpose.Id;
                foreach (var m in purpose.Modifiers)
                {
                    _modifiers.Add(new Modifier(m.Stat, m.Value, m.Kind, source, name));
                }
            }
        }

        /// <summary>Takes every camp bonus out of the modifier service, e.g. when the camp is switched off.</summary>
        public int ClearModifiers() => _modifiers.RemoveSourcesStartingWith(SourcePrefix);
    }
}
