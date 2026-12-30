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

        /// <summary>A new building needs a slot, and every slot is taken. The central building's tiers give more.</summary>
        NoFreeSlot,

        /// <summary>The attachment is already built (U01).</summary>
        AlreadyBuilt,

        /// <summary>The building the attachment belongs to isn't built, or the attachment to take down isn't.</summary>
        NotBuilt,

        /// <summary>The attachment needs a purpose the company doesn't have.</summary>
        WrongPurpose,

        /// <summary>The building holds as many attachments as its tier. A higher tier makes room.</summary>
        NoAttachmentSlot,

        /// <summary>The officer post isn't open: what opens it isn't built, or its purpose isn't the company's.</summary>
        PostClosed,

        /// <summary>The hero isn't in the party, or can't serve.</summary>
        HeroUnavailable,

        /// <summary>No one holds that post.</summary>
        NoOfficer,
    }

    /// <summary>What a camp action did: ok or why not, plus the gold and tier involved.</summary>
    public sealed class CampResult
    {
        private CampResult(CampFailure failure, string? id, int tier, int gold, bool finished, bool attachment = false)
        {
            Failure = failure;
            Id = id;
            Tier = tier;
            Gold = gold;
            Finished = finished;
            Attachment = attachment;
        }

        /// <summary>True when Id is an attachment's (U01); Tier is then 0.</summary>
        public bool Attachment { get; }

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

        public static CampResult AttachmentSuccess(string id, int gold, bool finished = false) => new CampResult(CampFailure.None, id, 0, gold, finished, attachment: true);

        /// <summary>The result for a build, whichever kind it is.</summary>
        public static CampResult ForBuild(CampBuild build, int gold, bool finished) => build.IsAttachment
            ? AttachmentSuccess(build.AttachmentId!, gold, finished)
            : Success(build.UpgradeId, build.Tier, gold, finished);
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

        /// <summary>Days the company keeps a purpose before it can change again.</summary>
        public const int PurposeChangeDays = 45;

        /// <summary>Building slots a camp has before its central building gives more (camp_slots).</summary>
        public const int BaseSlots = 1;

        private readonly CampState _state;
        private readonly ContentRegistry<CampUpgradeTemplate>? _upgrades;
        private readonly ContentRegistry<CampPurposeTemplate>? _purposes;
        private readonly IGameWorld _world;
        private readonly ModifierService _modifiers;
        private readonly IGameClock _clock;
        private readonly double _purposeCooldownDays;
        private readonly ContentRegistry<CampOfficerTemplate>? _officers;
        private readonly IPartyHeroes? _heroes;
        private readonly bool _officersEnabled;

        public CampService(CampState state, ContentRegistry<CampUpgradeTemplate>? upgrades, ContentRegistry<CampPurposeTemplate>? purposes,
            IGameWorld world, ModifierService modifiers, IGameClock clock, double purposeCooldownDays,
            ContentRegistry<CampOfficerTemplate>? officers = null, IPartyHeroes? heroes = null, bool officersEnabled = true)
        {
            _officers = officers;
            _heroes = heroes;
            _officersEnabled = officersEnabled;
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _upgrades = upgrades;
            _purposes = purposes;
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _purposeCooldownDays = purposeCooldownDays;
        }

        public CampState State => _state;

        /// <summary>The cooldown between purpose changes, in days.</summary>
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

        private int ConstructionDays(int days) => days <= 0 ? 0
            : Math.Max(1, (int)Math.Round(_modifiers.Calculate(StatKeys.CampBuildTime).ApplyTo(days), MidpointRounding.AwayFromZero));

        // ---- Slots (U01) ----

        /// <summary>The camp's central building: the first loaded upgrade marked central, or null if no content has one.</summary>
        public CampUpgradeTemplate? Central => Upgrades.FirstOrDefault(u => u.Central);

        /// <summary>
        /// True when buildings need slots. That is only when the content has a central building to give them, so
        /// a pack without one keeps the C05 rule of no limit.
        /// </summary>
        public bool UsesSlots => Central != null;

        /// <summary>The camp_slots modifiers, for the slot tooltip.</summary>
        public StatBreakdown SlotBreakdown => _modifiers.Calculate(StatKeys.CampSlots);

        /// <summary>How many buildings other than the central one the camp has room for: 1 plus camp_slots, never below 0.</summary>
        public int SlotCount
        {
            get
            {
                var value = SlotBreakdown.ApplyTo(BaseSlots);
                return float.IsNaN(value) ? BaseSlots : Math.Max(0, (int)Math.Round(value, MidpointRounding.AwayFromZero));
            }
        }

        /// <summary>
        /// The buildings in slots, in camp order: every non-central upgrade built to tier 1 or more, and one whose
        /// first tier is being built. A camp from an old save may hold more than <see cref="SlotCount"/>; they all
        /// stay, and only new buildings are refused.
        /// </summary>
        public IReadOnlyList<CampUpgradeTemplate> SlottedUpgrades =>
            Upgrades.Where(u => !u.Central && (TierOf(u.Id) > 0 || _state.Build?.UpgradeId == u.Id)).ToList();

        public int UsedSlots => SlottedUpgrades.Count;

        public bool HasFreeSlot => !UsesSlots || UsedSlots < SlotCount;

        /// <summary>
        /// Every camp has its central building's level 1 built (the notes batch after C25). A camp saved before that
        /// counted the central building's levels from 0, so with <paramref name="oldLayout"/> its built level, and a
        /// level being built, move up one and the camp keeps the slots it paid for. Returns true if anything changed.
        /// </summary>
        public bool SetUpCentral(bool oldLayout)
        {
            var central = Central;
            if (central == null || central.Tiers.Count == 0)
            {
                return false;
            }

            var changed = false;
            var tier = _state.TierOf(central.Id);
            if (oldLayout && tier > 0)
            {
                tier = Math.Min(tier + 1, central.Tiers.Count);
                _state.SetTier(central.Id, tier);
                changed = true;
            }

            var build = _state.Build;
            if (oldLayout && build != null && !build.IsAttachment && build.UpgradeId == central.Id)
            {
                _state.Build = new CampBuild(build.UpgradeId, Math.Min(build.Tier + 1, central.Tiers.Count), build.DaysLeft, build.GoldPaid);
                changed = true;
            }

            if (tier == 0)
            {
                _state.SetTier(central.Id, 1);
                changed = true;
            }

            return changed;
        }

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
            else if (tier == 0 && !template.Central && _state.Build?.UpgradeId != template.Id && !HasFreeSlot)
            {
                failure = CampFailure.NoFreeSlot;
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

            _state.Build = new CampBuild(upgradeId, tier, ConstructionDays(next.Days), next.Gold);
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

            return CampResult.ForBuild(build, build.GoldPaid, finished: false);
        }

        /// <summary>
        /// One day of building, wherever the party is. Returns the result when the build finishes, or null.
        /// A build whose upgrade, tier or attachment has left the content is cancelled and refunded (Finished is false).
        /// </summary>
        public CampResult? AdvanceDay()
        {
            var build = _state.Build;
            if (build == null)
            {
                return null;
            }

            if (build.IsAttachment ? FindAttachment(build.AttachmentId!) == null : FindUpgrade(build.UpgradeId)?.Tier(build.Tier) == null)
            {
                return CancelBuild();
            }

            build.DaysLeft = Math.Max(0, build.DaysLeft - 1);
            if (build.DaysLeft > 0)
            {
                return null;
            }

            Complete();
            return CampResult.ForBuild(build, build.GoldPaid, finished: true);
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
            return CampResult.ForBuild(build, build.GoldPaid, finished: true);
        }

        /// <summary>Sets an upgrade's tier directly (loa.set_upgrade), clamped to its tiers. Drops a build of its tiers without refund.</summary>
        public CampResult SetTier(string upgradeId, int tier)
        {
            var template = FindUpgrade(upgradeId);
            if (template == null)
            {
                return CampResult.Fail(CampFailure.NotFound, upgradeId);
            }

            tier = Math.Max(0, Math.Min(tier, template.Tiers.Count));
            if (_state.Build?.UpgradeId == upgradeId && !_state.Build.IsAttachment)
            {
                _state.Build = null;
            }

            _state.SetTier(upgradeId, tier);
            DropUnopenedOfficers();
            ApplyModifiers();
            return CampResult.Success(upgradeId, tier, 0);
        }

        private void Complete()
        {
            var build = _state.Build!;
            _state.Build = null;
            if (build.IsAttachment)
            {
                _state.SetAttachment(build.AttachmentId!, true);
            }
            else
            {
                _state.SetTier(build.UpgradeId, Math.Max(build.Tier, _state.TierOf(build.UpgradeId)));
            }

            ApplyModifiers();
        }

        // ---- Attachments (U01) ----

        /// <summary>Every loaded attachment, building by building in camp order.</summary>
        public IReadOnlyList<CampAttachmentTemplate> Attachments => Upgrades.SelectMany(u => u.Attachments).ToList();

        /// <summary>An attachment by id: the first in camp order, should two buildings use one id.</summary>
        public CampAttachmentTemplate? FindAttachment(string id) => Attachments.FirstOrDefault(a => a.Id == id);

        public bool IsAttachmentBuilt(string attachmentId) => _state.HasAttachment(attachmentId);

        /// <summary>How many attachments a building holds at once: its tier. None for the central building.</summary>
        public int AttachmentSlots(string upgradeId)
        {
            var upgrade = FindUpgrade(upgradeId);
            return upgrade == null || upgrade.Central ? 0 : TierOf(upgradeId);
        }

        /// <summary>The building's attachments built, plus one being built.</summary>
        public int UsedAttachmentSlots(string upgradeId)
        {
            var upgrade = FindUpgrade(upgradeId);
            if (upgrade == null)
            {
                return 0;
            }

            return upgrade.Attachments.Count(a => _state.HasAttachment(a.Id) || _state.Build?.AttachmentId == a.Id);
        }

        /// <summary>True while its bonus counts: it is built, its building stands and the company has the purpose it needs.</summary>
        public bool IsAttachmentActive(CampAttachmentTemplate attachment) =>
            _state.HasAttachment(attachment.Id) && TierOf(attachment.UpgradeId) > 0
            && (attachment.Purpose == null || attachment.Purpose == _state.PurposeId);

        /// <summary>Why the attachment can't be started now, or None.</summary>
        public CampFailure WhyNotAttachment(CampAttachmentTemplate attachment)
        {
            if (_state.HasAttachment(attachment.Id))
            {
                return CampFailure.AlreadyBuilt;
            }

            if (_state.Build?.AttachmentId == attachment.Id)
            {
                return CampFailure.BuildInProgress;
            }

            if (TierOf(attachment.UpgradeId) < 1)
            {
                return CampFailure.NotBuilt;
            }

            if (attachment.Purpose != null && attachment.Purpose != _state.PurposeId)
            {
                return CampFailure.WrongPurpose;
            }

            if (UsedAttachmentSlots(attachment.UpgradeId) >= AttachmentSlots(attachment.UpgradeId))
            {
                return CampFailure.NoAttachmentSlot;
            }

            if (_state.Build != null)
            {
                return CampFailure.BuildInProgress;
            }

            return Gold < attachment.Gold ? CampFailure.NotEnoughGold : CampFailure.None;
        }

        /// <summary>Pays for an attachment and starts building it, in the camp's one build queue. A 0-day one is built at once.</summary>
        public CampResult StartAttachment(string attachmentId)
        {
            var attachment = FindAttachment(attachmentId);
            if (attachment == null)
            {
                return CampResult.Fail(CampFailure.NotFound, attachmentId);
            }

            var failure = WhyNotAttachment(attachment);
            if (failure != CampFailure.None)
            {
                return CampResult.Fail(failure, attachmentId);
            }

            if (attachment.Gold > 0)
            {
                _world.ChangeGold(_world.MainHeroId!, -attachment.Gold);
            }

            _state.Build = new CampBuild(attachment.UpgradeId, 0, ConstructionDays(attachment.Days), attachment.Gold, attachment.Id);
            if (attachment.Days <= 0)
            {
                Complete();
                return CampResult.AttachmentSuccess(attachment.Id, attachment.Gold, finished: true);
            }

            return CampResult.AttachmentSuccess(attachment.Id, attachment.Gold);
        }

        /// <summary>The gold taking an attachment down gives back: half its price.</summary>
        public static int TakeDownRefund(CampAttachmentTemplate attachment) => attachment.Gold / 2;

        /// <summary>
        /// Takes down a built attachment, refunding half its price, and frees its slot. A hero in a post that
        /// nothing built opens any more leaves it.
        /// </summary>
        public CampResult TakeDownAttachment(string attachmentId)
        {
            var attachment = FindAttachment(attachmentId);
            if (attachment == null)
            {
                return CampResult.Fail(CampFailure.NotFound, attachmentId);
            }

            if (!_state.HasAttachment(attachmentId))
            {
                return CampResult.Fail(CampFailure.NotBuilt, attachmentId);
            }

            _state.SetAttachment(attachmentId, false);
            var refund = TakeDownRefund(attachment);
            if (refund > 0 && _world.MainHeroId != null)
            {
                _world.ChangeGold(_world.MainHeroId, refund);
            }

            DropUnopenedOfficers();
            ApplyModifiers();
            return CampResult.AttachmentSuccess(attachmentId, refund);
        }

        /// <summary>Builds or removes an attachment at no cost (loa.set_attachment). Drops a build of it without refund.</summary>
        public CampResult SetAttachment(string attachmentId, bool built)
        {
            if (FindAttachment(attachmentId) == null)
            {
                return CampResult.Fail(CampFailure.NotFound, attachmentId);
            }

            if (_state.Build?.AttachmentId == attachmentId)
            {
                _state.Build = null;
            }

            _state.SetAttachment(attachmentId, built);
            DropUnopenedOfficers();
            ApplyModifiers();
            return CampResult.AttachmentSuccess(attachmentId, 0);
        }

        // ---- Officers (U01) ----

        /// <summary>True when officer bonuses count: the Officers switch is on and the game's party can be read.</summary>
        public bool OfficersApply => _officersEnabled && _heroes != null;

        public IPartyHeroes? Heroes => _heroes;

        /// <summary>Every loaded officer post, in camp order.</summary>
        public IReadOnlyList<CampOfficerTemplate> Officers =>
            (_officers?.Entries.Select(e => e.Value) ?? Enumerable.Empty<CampOfficerTemplate>())
                .OrderBy(o => o.Order).ThenBy(o => o.Id, StringComparer.Ordinal).ToList();

        public CampOfficerTemplate? FindOfficer(string id) => _officers?.Find(id);

        /// <summary>The attachments that open a post.</summary>
        public IReadOnlyList<CampAttachmentTemplate> OpenersOf(CampOfficerTemplate post) => Attachments.Where(a => a.Officer == post.Id).ToList();

        private bool HasOpener(CampOfficerTemplate post) => post.UpgradeId != null || Attachments.Any(a => a.Officer == post.Id);

        private bool UpgradeOpens(CampOfficerTemplate post) => post.UpgradeId != null && TierOf(post.UpgradeId) >= Math.Max(1, post.Tier);

        /// <summary>
        /// True when something built opens the post, whether or not its bonus counts now. A post with nothing to
        /// open it always is. A hero keeps a post while this holds.
        /// </summary>
        public bool IsPostAvailable(CampOfficerTemplate post) =>
            !HasOpener(post) || UpgradeOpens(post) || OpenersOf(post).Any(a => _state.HasAttachment(a.Id));

        /// <summary>
        /// True when the post can be filled and its bonus counts: an opener is active. An attachment under the
        /// wrong purpose keeps its post filled (<see cref="IsPostAvailable"/>) but closes it.
        /// </summary>
        public bool IsPostOpen(CampOfficerTemplate post) =>
            FitsPurpose(post) && (!HasOpener(post) || UpgradeOpens(post) || OpenersOf(post).Any(IsAttachmentActive));

        /// <summary>
        /// Combat officers: true when the company's purpose lets the post work. A post that names purposes is closed
        /// under any other, or with no purpose chosen; its holder keeps it, as with an attachment under the wrong purpose.
        /// </summary>
        public bool FitsPurpose(CampOfficerTemplate post) => post.FitsPurpose(_state.PurposeId);

        /// <summary>The hero holding a post, or null.</summary>
        public string? OfficerOf(string postId) => _state.OfficerOf(postId);

        public bool CanSendMessages(CampOfficerTemplate post) => _officersEnabled && post.SendsMessages && IsPostOpen(post)
            && OfficerOf(post.Id) is string hero && _heroes?.IsAvailable(hero) == true;

        /// <summary>The post a hero holds, or null.</summary>
        public string? PostOf(string heroId) => _state.Officers.FirstOrDefault(o => o.Value == heroId).Key;

        /// <summary>A hero's aptitude for a post, 0 if the party can't be read.</summary>
        public OfficerAptitude Aptitude(CampOfficerTemplate post, string heroId)
        {
            var heroes = _heroes;
            return heroes == null
                ? OfficerAptitude.Of(post, _ => 0, _ => 0)
                : OfficerAptitude.Of(post, skill => heroes.SkillOf(heroId, skill), trait => heroes.TraitOf(heroId, trait));
        }

        /// <summary>The heroes who could hold a post, best aptitude first, then by name.</summary>
        public IReadOnlyList<OfficerCandidate> Candidates(CampOfficerTemplate post)
        {
            var heroes = _heroes;
            if (heroes == null)
            {
                return Array.Empty<OfficerCandidate>();
            }

            return heroes.HeroIds().Where(heroes.IsAvailable)
                .Select(h => new OfficerCandidate(h, Aptitude(post, h), PostOf(h)))
                .OrderByDescending(c => c.Aptitude.Total).ThenBy(c => heroes.NameOf(c.HeroId), StringComparer.CurrentCulture)
                .ToList();
        }

        /// <summary>Why a hero can't take a post now, or None.</summary>
        public CampFailure WhyNotAssign(string postId, string heroId)
        {
            var post = FindOfficer(postId);
            if (post == null)
            {
                return CampFailure.NotFound;
            }

            if (!IsPostOpen(post))
            {
                return CampFailure.PostClosed;
            }

            return _heroes == null || string.IsNullOrEmpty(heroId) || !_heroes.IsAvailable(heroId) ? CampFailure.HeroUnavailable : CampFailure.None;
        }

        /// <summary>Puts a hero in a post, free. They leave any other post, and whoever held this one leaves it.</summary>
        public CampResult AssignOfficer(string postId, string heroId)
        {
            var failure = WhyNotAssign(postId, heroId);
            if (failure != CampFailure.None)
            {
                return CampResult.Fail(failure, postId);
            }

            var held = PostOf(heroId);
            if (held != null)
            {
                _state.SetOfficer(held, null);
            }

            _state.SetOfficer(postId, heroId);
            ApplyModifiers();
            return CampResult.Success(postId, 0, 0);
        }

        /// <summary>Empties a post.</summary>
        public CampResult RemoveOfficer(string postId)
        {
            if (_state.OfficerOf(postId) == null)
            {
                return CampResult.Fail(CampFailure.NoOfficer, postId);
            }

            _state.SetOfficer(postId, null);
            ApplyModifiers();
            return CampResult.Success(postId, 0, 0);
        }

        /// <summary>
        /// Takes out of their posts the heroes who have left the party, been captured or died. Returns each
        /// (post, hero) removed. Does nothing when the party can't be read.
        /// </summary>
        public IReadOnlyList<KeyValuePair<string, string>> DropMissingOfficers()
        {
            if (_heroes == null)
            {
                return Array.Empty<KeyValuePair<string, string>>();
            }

            var gone = _state.Officers.Where(o => !_heroes.IsAvailable(o.Value)).ToList();
            foreach (var entry in gone)
            {
                _state.SetOfficer(entry.Key, null);
            }

            if (gone.Count > 0)
            {
                ApplyModifiers();
            }

            return gone;
        }

        /// <summary>What a post teaches its holder each day, leaving out skills this game doesn't have.</summary>
        public IReadOnlyList<KeyValuePair<string, int>> Lessons(CampOfficerTemplate post) =>
            new[] { new KeyValuePair<string, int>(post.Skill, post.Xp), new KeyValuePair<string, int>(post.SecondSkill ?? string.Empty, post.SecondXp), new KeyValuePair<string, int>(post.DrillSkill ?? string.Empty, post.DrillXp) }
                .Where(l => l.Value > 0 && _heroes?.HasSkill(l.Key) == true).ToList();

        /// <summary>
        /// Gives the holders of open posts their XP for a number of days. The caller checks the camp applies at all.
        /// Returns what was given.
        /// </summary>
        public IReadOnlyList<OfficerTraining> TrainOfficers(int days = 1)
        {
            var given = new List<OfficerTraining>();
            if (!OfficersApply || days <= 0)
            {
                return given;
            }

            foreach (var post in Officers)
            {
                var hero = _state.OfficerOf(post.Id);
                if (hero == null || !IsPostOpen(post) || !_heroes!.IsAvailable(hero))
                {
                    continue;
                }

                foreach (var lesson in Lessons(post))
                {
                    if (_heroes!.TrainSkill(hero, lesson.Key, lesson.Value * days))
                    {
                        given.Add(new OfficerTraining(post.Id, hero, lesson.Key, lesson.Value * days));
                    }
                }
            }

            return given;
        }

        /// <summary>Empties the posts nothing built opens any more. A post whose content is gone keeps its holder, in case it comes back.</summary>
        private void DropUnopenedOfficers()
        {
            foreach (var entry in _state.Officers.ToList())
            {
                var post = FindOfficer(entry.Key);
                if (post != null && !IsPostAvailable(post))
                {
                    _state.SetOfficer(entry.Key, null);
                }
            }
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

        public static string AttachmentSource(string attachmentId) => SourcePrefix + "attachment:" + attachmentId;

        public static string OfficerSource(string postId) => SourcePrefix + "officer:" + postId;

        /// <summary>Batch 7 note 4: once the company is landed, the camp's bonuses fade over this many days, down to the permanent share.</summary>
        public const int FadeDays = 30;

        /// <summary>
        /// How much of the camp's bonuses still applies <paramref name="now"/>, for a company landed on
        /// <paramref name="landedDay"/>: 1 on the day it landed, falling evenly to 0 after <see cref="FadeDays"/> days.
        /// </summary>
        public static float FadeShare(double landedDay, double now, float floor = 0f)
        {
            var share = 1.0 - ((now - landedDay) / FadeDays);
            return (float)Math.Max(Math.Max(0f, floor), Math.Min(1.0, share));
        }

        /// <summary>
        /// The share of the camp's bonuses any clan that is no longer an adventurer company (a vassal, landed or not, or
        /// a ruler) keeps for good once the fade ends.
        /// </summary>
        public const float PermanentShare = 0.25f;

        /// <summary>
        /// Puts the camp's bonuses in the modifier service to match the state: each built upgrade's tier, each
        /// active attachment, the purpose unless it is upcoming, and each open post's officer by their aptitude.
        /// Clears the old ones first, so calling it again is safe. With a <paramref name="share"/> below 1 (a landed
        /// company's fading camp, batch 7 note 4) every value is scaled by it and each source is renamed through
        /// <paramref name="fadingName"/>; at 0 or below the camp gives nothing.
        /// </summary>
        public void ApplyModifiers(float share = 1f, Func<string, string>? fadingName = null)
        {
            ClearModifiers();
            if (share <= 0f)
            {
                return;
            }

            void Add(string stat, float value, ModifierKind kind, string source, string name) =>
                _modifiers.Add(new Modifier(stat, share >= 1f ? value : value * share, kind, source, share < 1f && fadingName != null ? fadingName(name) : name));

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
                    Add(m.Stat, m.Value, m.Kind, source, name);
                }
            }

            var purpose = Purpose;
            if (purpose != null && !purpose.Upcoming)
            {
                var source = PurposeSource(purpose.Id);
                var name = purpose.Name ?? purpose.Id;
                foreach (var m in purpose.Modifiers)
                {
                    Add(m.Stat, m.Value, m.Kind, source, name);
                }
            }

            foreach (var attachment in Attachments)
            {
                if (!IsAttachmentActive(attachment))
                {
                    continue;
                }

                var source = AttachmentSource(attachment.Id);
                var name = attachment.Name ?? attachment.Id;
                foreach (var m in attachment.Modifiers)
                {
                    Add(m.Stat, m.Value, m.Kind, source, name);
                }
            }

            if (!OfficersApply)
            {
                return;
            }

            foreach (var post in Officers)
            {
                var hero = _state.OfficerOf(post.Id);
                if (hero == null || !IsPostOpen(post) || !_heroes!.IsAvailable(hero))
                {
                    continue;
                }

                var aptitude = Aptitude(post, hero).Total;
                var source = OfficerSource(post.Id);
                var name = _heroes.SourceName(post.Name ?? post.Id, hero);
                foreach (var m in post.Modifiers)
                {
                    Add(m.Stat, m.At(aptitude), m.Kind, source, name);
                }
            }
        }

        /// <summary>Takes every camp bonus out of the modifier service, e.g. when the camp is switched off.</summary>
        public int ClearModifiers() => _modifiers.RemoveSourcesStartingWith(SourcePrefix);
    }
}
