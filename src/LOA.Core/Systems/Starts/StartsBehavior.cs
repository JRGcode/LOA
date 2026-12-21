using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Integration;
using LOA.Services;
using LOA.Services.Content;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Systems.Starts
{
    /// <summary>
    /// Starts in game (Phase 6). Takes the start chosen on LOA's start screen when the new game's character creation
    /// begins, shortens creation for a featured or random start, applies the start once creation is over, asks a
    /// custom start's picks, and asks every start which town it begins in. Saves the start's id under loa_start_id
    /// (State/SaveIds.md). Checked in refs/1.5.7: CampaignEvents.OnCharacterCreationInitializedEvent (fired by the
    /// CharacterCreationManager constructor) and OnCharacterCreationIsOverEvent, which CharacterCreationState fires
    /// with indexes 0 to 9 after it pushes the map and sets the hero's gold to 1000. Vanilla's own starting options
    /// use index 8 (CampaignAdvancedStartingPlayerOptionsCampaignBehavior), so LOA uses 9 and goes last. Its
    /// questions are vanilla's inquiry popups (InformationManager.ShowInquiry, MBInformationManager.ShowMultiSelectionInquiry),
    /// asked from the frame tick once the open map is free, as the purpose prompt does. Nothing here throws into the game.
    /// </summary>
    internal sealed class StartsBehavior : CampaignBehaviorBase
    {
        private const string SystemName = StartService.SystemName;
        private const string SaveKey = "loa_start_id";
        private const int CreationOverIndex = 9;

        private static WeakReference<StartsBehavior>? _current;
        private static bool _tickFailed;

        private string _startId = string.Empty;
        private PendingStart? _pending;
        private StartChoice? _customChoice;
        private CampaignCharacterCreation.Handler? _handler;
        private Step _step;
        private StartOffer? _purpose;
        private bool _cultureTownsOnly;

        private enum Step
        {
            None,
            Waiting,
            CustomPurpose,
            CustomExtras,
            Town,
            TownFilter,
            TownList,
        }

        /// <summary>The behaviour of the game being played, or null.</summary>
        public static StartsBehavior? Current => _current != null && _current.TryGetTarget(out var b) && Campaign.Current != null ? b : null;

        /// <summary>True while a start is still asking its questions; the purpose prompt waits for it.</summary>
        public static bool Busy => Current?._step is { } step && step != Step.None;

        /// <summary>The start this game began with, or null for a game not started from LOA's start screen.</summary>
        public string? StartId => string.IsNullOrEmpty(_startId) ? null : _startId;

        /// <summary>The start being made in this game's character creation, or null. Character Creator's LOA panel reads it.</summary>
        internal PendingStart? Pending => _pending;

        /// <summary>
        /// A custom start's picks made on Character Creator's screen. Applied once creation is over in place of the
        /// popups, which stay as the way to pick when the creator is not loaded. The creator's screen also picks the
        /// start town, so the town questions are skipped.
        /// </summary>
        internal void UseCustomChoice(StartChoice choice)
        {
            if (_pending != null && _pending.Template.IsCustom && _pending.Choice == null && choice.StartId == _pending.Template.Id)
            {
                _customChoice = choice;
                LoaLog.Info(SystemName, $"Start {choice.StartId}: picks made on the creator's screen");
            }
        }

        public override void RegisterEvents()
        {
            _current = new WeakReference<StartsBehavior>(this);
            CampaignEvents.OnCharacterCreationInitializedEvent.AddNonSerializedListener(this, OnCreationInitialized);
#if GAME_1_4
            // 1.4.x fires the event once, with no index.
            CampaignEvents.OnCharacterCreationIsOverEvent.AddNonSerializedListener(this, () => OnCreationIsOver(CreationOverIndex));
#else
            CampaignEvents.OnCharacterCreationIsOverEvent.AddNonSerializedListener(this, OnCreationIsOver);
#endif
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                // Missing in old saves and in games not started from LOA's screen: no start.
                dataStore.SyncData(SaveKey, ref _startId);
                _startId ??= string.Empty;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load the start", ex);
            }
        }

        /// <summary>SubModule.OnApplicationTick calls this each frame to ask the start's questions.</summary>
        public static void Tick(float dt)
        {
            if (_tickFailed)
            {
                return;
            }

            try
            {
                Current?.FrameTick();
            }
            catch (Exception ex)
            {
                // Logged once, then it stays off for the session rather than failing every frame.
                _tickFailed = true;
                LoaLog.Error(SystemName, "The start's questions failed; the game goes on where the party stands", ex);
            }
        }

        /// <summary>Applies a start to the current hero now, then asks its questions. loa.apply_start uses it.</summary>
        public void Begin(PendingStart pending)
        {
            _pending = pending;
            _customChoice = null;
            _handler = null;
            StartAfterCreation();
        }

        private void OnCreationInitialized(CharacterCreationManager manager)
        {
            try
            {
                var pending = LoaServices.TakePendingStart();
                if (pending == null)
                {
                    return;
                }

                if (!LoaServices.Settings.StartsEnabled)
                {
                    LoaLog.Info(SystemName, $"Starts are switched off; {pending.Template.Id} is not applied");
                    return;
                }

                _pending = pending;
                _customChoice = null;
                if (pending.Choice != null)
                {
                    _handler = CampaignCharacterCreation.Register(manager, pending.Choice, LoaServices.Random.Next(int.MaxValue));
                }

                LoaLog.Info(SystemName, $"New game with start {pending.Template.Id}");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not take the start into character creation", ex);
            }
        }

        private void OnCreationIsOver(int index)
        {
            if (index != CreationOverIndex || _pending == null)
            {
                return;
            }

            try
            {
                StartAfterCreation();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Could not apply start {_pending?.Template.Id}", ex);
                _step = Step.None;
            }
        }

        private void StartAfterCreation()
        {
            var pending = _pending!;
            _startId = pending.Template.Id;
            if (pending.Template.IsCustom && pending.Choice == null && _customChoice != null)
            {
                // The creator's screen chose the start town too and has already moved the party there.
                var picked = _customChoice;
                _customChoice = null;
                Apply(picked);
                LoaLog.Info(SystemName, $"Start {picked.StartId}: the creator placed the party, so no town is asked");
                Finish();
                return;
            }

            if (pending.Template.IsCustom && pending.Choice == null)
            {
                _step = Step.CustomPurpose;
                return;
            }

            var choice = pending.Choice ?? (pending.Template.IsRandom
                ? Service.Roll(pending.Template, LoaServices.Random)
                : Service.Featured(pending.Template));
            Apply(choice);
            _step = Step.Town;
        }

        private static StartService Service => new StartService(LoaServices.Content, LoaServices.TroopCulture, LoaServices.SkillExists);

        private void Apply(StartChoice choice)
        {
            var problems = StartService.Apply(choice, new CampaignStartWorld(keepName: _handler?.Shortened == true), new LoaStartActions());
            foreach (var problem in problems)
            {
                LoaLog.Warn(SystemName, $"Start {choice.StartId}: {problem}");
            }

            LoaLog.Info(SystemName, $"Applied start {choice.StartId}" + (problems.Count > 0 ? $" with {problems.Count} problem(s)" : string.Empty));
        }

        private void FrameTick()
        {
            if (_step == Step.None || _step == Step.Waiting || _pending == null || !PurposePrompt.MapIsFree())
            {
                return;
            }

            var step = _step;
            _step = Step.Waiting;
            switch (step)
            {
                case Step.CustomPurpose:
                    AskPurpose();
                    break;
                case Step.CustomExtras:
                    AskExtras();
                    break;
                case Step.Town:
                    AskTown();
                    break;
                case Step.TownFilter:
                    AskTownFilter();
                    break;
                case Step.TownList:
                    AskTownList();
                    break;
            }
        }

        private string? HeroCulture => Hero.MainHero?.Culture?.StringId;

        private void AskPurpose()
        {
            var template = _pending!.Template;
            var purposes = Service.Offers(template, HeroCulture).Where(o => o.Kind == StartOfferKind.Purpose).ToList();
            if (purposes.Count == 0)
            {
                _purpose = null;
                _step = Step.CustomExtras;
                return;
            }

            var elements = purposes
                .Select(o => new InquiryElement(o, StartTexts.OfferLine(o), null, o.Cost <= template.DefaultPoints, StartTexts.OfferHint(o)))
                .ToList();
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=loa_start_purpose_title}Your company's purpose").ToString(),
                new TextObject("{=loa_start_purpose_text}You have {POINTS} points to spend on your company. First choose its purpose: the work it seeks and the bonus it gives. What is left buys bands and artifacts.")
                    .SetTextVariable("POINTS", template.DefaultPoints).ToString(),
                elements,
                isExitShown: false,
                minSelectableOptionCount: 1,
                maxSelectableOptionCount: 1,
                affirmativeText: new TextObject("{=loa_start_next}Next").ToString(),
                negativeText: string.Empty,
                affirmativeAction: selected => Guard(() =>
                {
                    _purpose = selected.FirstOrDefault()?.Identifier as StartOffer;
                    _step = _purpose == null ? Step.CustomPurpose : Step.CustomExtras;
                }),
                negativeAction: _ => Guard(() => _step = Step.CustomPurpose)));
        }

        private void AskExtras()
        {
            var template = _pending!.Template;
            var spent = _purpose?.Cost ?? 0;
            var left = template.DefaultPoints - spent;
            var extras = Service.Offers(template, HeroCulture).Where(o => o.Kind != StartOfferKind.Purpose).ToList();
            if (extras.Count == 0)
            {
                FinishCustom(new List<StartOffer>());
                return;
            }

            var elements = extras
                .Select(o => new InquiryElement(o, StartTexts.OfferLine(o), null, o.Cost <= left, StartTexts.OfferHint(o)))
                .ToList();
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=loa_start_extras_title}Bands and artifacts").ToString(),
                new TextObject("{=loa_start_extras_text}You have {LEFT} of {POINTS} points left. Choose the bands that march with you and the artifacts you carry. Points you don't spend are lost.")
                    .SetTextVariable("LEFT", left).SetTextVariable("POINTS", template.DefaultPoints).ToString(),
                elements,
                isExitShown: true,
                minSelectableOptionCount: 0,
                maxSelectableOptionCount: elements.Count,
                affirmativeText: new TextObject("{=loa_start_done}Done").ToString(),
                negativeText: new TextObject("{=loa_start_back}Back").ToString(),
                affirmativeAction: selected => Guard(() =>
                {
                    var picks = selected.Select(e => e.Identifier).OfType<StartOffer>().ToList();
                    var cost = StartService.Cost(picks);
                    if (cost > left)
                    {
                        MBInformationManager.AddQuickInformation(new TextObject("{=loa_start_over_budget}Those cost {COST} points and you have {LEFT}.")
                            .SetTextVariable("COST", cost).SetTextVariable("LEFT", left));
                        _step = Step.CustomExtras;
                        return;
                    }

                    FinishCustom(picks);
                }),
                negativeAction: _ => Guard(() => _step = Step.CustomPurpose)));
        }

        private void FinishCustom(List<StartOffer> extras)
        {
            var template = _pending!.Template;
            var picks = new List<StartOffer>(extras);
            if (_purpose != null)
            {
                picks.Insert(0, _purpose);
            }

            if (!Service.TryCustom(template, HeroCulture, picks, out var choice, out var reason) || choice == null)
            {
                LoaLog.Warn(SystemName, $"Start {template.Id}: the picks were refused: {reason}");
                MBInformationManager.AddQuickInformation(new TextObject("{=loa_start_picks_refused}Those picks can't be taken. Choose again."));
                _step = Step.CustomPurpose;
                return;
            }

            Apply(choice);
            _step = Step.Town;
        }

        private void AskTown()
        {
            var vanilla = CampaignStartTowns.VanillaPlacement();
            if (vanilla != null)
            {
                LoaLog.Info(SystemName, $"The '{vanilla}' starting option placed the party; LOA doesn't ask for a town");
                Finish();
                return;
            }

            var suggested = CampaignStartTowns.Find(_pending!.Template.SuggestedTown);
            if (suggested == null)
            {
                _step = Step.TownFilter;
                return;
            }

            var town = suggested.Name.ToString();
            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=loa_start_town_title}Where your story begins").ToString(),
                new TextObject("{=loa_start_town_suggested}This story begins in {TOWN}, but you can begin it anywhere. Wherever you are, it will find you.")
                    .SetTextVariable("TOWN", town).ToString(),
                true,
                true,
                new TextObject("{=loa_start_town_begin_in}Begin in {TOWN}").SetTextVariable("TOWN", town).ToString(),
                new TextObject("{=loa_start_town_other}Choose another town").ToString(),
                () => Guard(() => MoveTo(suggested)),
                () => Guard(() => _step = Step.TownFilter)), pauseGameActiveState: true);
        }

        private void AskTownFilter()
        {
            var culture = CampaignStartTowns.HeroCultureName();
            if (culture == null || CampaignStartTowns.Towns(heroCultureOnly: true).Count == 0)
            {
                _cultureTownsOnly = false;
                _step = Step.TownList;
                return;
            }

            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=loa_start_town_title}Where your story begins").ToString(),
                new TextObject("{=loa_start_town_filter_text}Choose the town you begin in. You can look among the towns of your own people or across all of Calradia.").ToString(),
                true,
                true,
                new TextObject("{=loa_start_town_culture}{CULTURE} towns").SetTextVariable("CULTURE", culture).ToString(),
                new TextObject("{=loa_start_town_all}All towns").ToString(),
                () => Guard(() => { _cultureTownsOnly = true; _step = Step.TownList; }),
                () => Guard(() => { _cultureTownsOnly = false; _step = Step.TownList; })), pauseGameActiveState: true);
        }

        private void AskTownList()
        {
            var towns = CampaignStartTowns.Towns(_cultureTownsOnly);
            if (towns.Count == 0)
            {
                LoaLog.Warn(SystemName, "There are no towns to begin in; the party stays where creation put it");
                Finish();
                return;
            }

            var elements = towns
                .Select(s => new InquiryElement(s, s.Name.ToString(), null, true, CampaignStartTowns.Owner(s)))
                .ToList();
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=loa_start_town_title}Where your story begins").ToString(),
                new TextObject("{=loa_start_town_list_text}Your company gathers at the gates of the town you choose.").ToString(),
                elements,
                isExitShown: true,
                minSelectableOptionCount: 1,
                maxSelectableOptionCount: 1,
                affirmativeText: new TextObject("{=loa_start_town_confirm}Begin here").ToString(),
                negativeText: new TextObject("{=loa_start_back}Back").ToString(),
                affirmativeAction: selected => Guard(() =>
                {
                    if (selected.FirstOrDefault()?.Identifier is Settlement settlement)
                    {
                        MoveTo(settlement);
                    }
                    else
                    {
                        _step = Step.TownList;
                    }
                }),
                negativeAction: _ => Guard(() => _step = Step.Town)));
        }

        private void MoveTo(Settlement settlement)
        {
            CampaignStartTowns.MoveTo(settlement);
            LoaLog.Info(SystemName, $"Start {_startId}: the company begins at {settlement.StringId}");
            Finish();
        }

        private void Finish()
        {
            _step = Step.None;
            _pending = null;
            _handler = null;
            _purpose = null;
        }

        /// <summary>Runs an inquiry callback; a failure ends the questions rather than reaching the game.</summary>
        private void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "A start question failed; the game goes on where the party stands", ex);
                Finish();
            }
        }
    }
}
