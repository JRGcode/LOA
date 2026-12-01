using System;
using System.Linq;
using LOA.Services;
using LOA.Systems.Starts;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace LOA.Adapters
{
    /// <summary>
    /// Shortens Bannerlord's character creation for a featured or random start (Phase 6): the start has already
    /// decided the culture, face, background and name, so the culture, face and background stages are taken out and
    /// the player goes straight to the banner, clan name and review. A custom start uses the whole of vanilla's.
    /// Checked against refs/1.5.7: CharacterCreationManager (its constructor fires OnCharacterCreationInitialized,
    /// then each registered handler's InitializeContent and AfterInitializeContent in priority order; vanilla's
    /// CharacterCreationCampaignBehavior registers at 800 and adds the stages in InitializeContent; RemoveStage),
    /// CharacterCreationContent (GetCultures, SetSelectedCulture, SetMainCharacterName, read back by the review
    /// stage, which names the hero), CharacterCreationCultureStageVM.InitializePlayersFaceKeyAccordingToCultureSelection
    /// (the face from the culture's DefaultCharacterCreationBodyProperty), CharacterCreationCultureStageView (the
    /// generated first name), BodyProperties.FromString and GetRandomBodyProperties, and
    /// CharacterObject.UpdatePlayerCharacterBodyProperties.
    /// </summary>
    internal static class CampaignCharacterCreation
    {
        private const string SystemName = StartService.SystemName;

        /// <summary>After vanilla's 800, so its stages are in place to take out.</summary>
        private const int FirstPriority = 900;

        /// <summary>Adds LOA's handler for the start. Null when the start keeps vanilla's creation or it couldn't be added.</summary>
        public static Handler? Register(CharacterCreationManager manager, StartChoice choice, int seed)
        {
            if (!choice.SkipsCreation)
            {
                return null;
            }

            var handler = new Handler(choice, seed);
            for (var priority = FirstPriority; priority < FirstPriority + 10; priority++)
            {
                try
                {
                    manager.RegisterCharacterCreationContentHandler(handler, priority);
                    return handler;
                }
                catch (ArgumentException)
                {
                    // Another mod has this priority; try the next.
                }
            }

            LoaLog.Warn(SystemName, "Could not add the start to character creation; the full creation runs instead");
            return null;
        }

        internal sealed class Handler : ICharacterCreationContentHandler
        {
            private readonly StartChoice _choice;
            private readonly int _seed;

            public Handler(StartChoice choice, int seed)
            {
                _choice = choice;
                _seed = seed;
            }

            /// <summary>True once the culture, face and background stages were taken out and the name given.</summary>
            public bool Shortened { get; private set; }

            public void InitializeContent(CharacterCreationManager characterCreationManager)
            {
            }

            public void AfterInitializeContent(CharacterCreationManager manager)
            {
                try
                {
                    var content = manager.CharacterCreationContent;
                    var culture = content.GetCultures().FirstOrDefault(c => c.StringId == _choice.CultureId);
                    if (culture == null)
                    {
                        LoaLog.Warn(SystemName, $"Start {_choice.StartId}: culture '{_choice.CultureId}' can't be chosen in character creation; the full creation runs");
                        return;
                    }

                    var player = CharacterObject.PlayerCharacter;
                    var female = _choice.Female ?? player.IsFemale;
                    var face = Face(culture, player.Race, female);
                    if (face != null)
                    {
                        player.UpdatePlayerCharacterBodyProperties(face.Value, player.Race, female);
                    }

                    // The clan name SetSelectedCulture makes is the hero's culture's, as when the culture stage sets it.
                    Hero.MainHero.Culture = culture;
                    content.SetSelectedCulture(culture, manager);
                    content.SetMainCharacterName(Name(culture, female));

                    manager.RemoveStage<CharacterCreationCultureStage>();
                    manager.RemoveStage<CharacterCreationFaceGeneratorStage>();
                    manager.RemoveStage<CharacterCreationNarrativeStage>();
                    Shortened = true;
                    LoaLog.Info(SystemName, $"Start {_choice.StartId}: character creation goes straight to the banner, clan name and review");
                }
                catch (Exception ex)
                {
                    LoaLog.Error(SystemName, $"Start {_choice.StartId}: could not shorten character creation", ex);
                }
            }

            public void OnStageCompleted(CharacterCreationStageBase stage)
            {
            }

            public void OnCharacterCreationFinalize(CharacterCreationManager characterCreationManager)
            {
            }

            private BodyProperties? Face(CultureObject culture, int race, bool female)
            {
                if (_choice.Face != null)
                {
                    if (BodyProperties.FromString(_choice.Face, out var written))
                    {
                        return written;
                    }

                    LoaLog.Warn(SystemName, $"Start {_choice.StartId}: its face key can't be read; a face is made from the culture");
                }

                var range = culture.DefaultCharacterCreationBodyProperty;
                if (range == null)
                {
                    return null;
                }

                return BodyProperties.GetRandomBodyProperties(race, female, range.BodyPropertyMin, range.BodyPropertyMax, 0, _seed,
                    range.HairTags, range.BeardTags, range.TattooTags);
            }

            private string Name(CultureObject culture, bool female) =>
                _choice.HeroName != null
                    ? new TextObject(_choice.HeroName).ToString()
                    : NameGenerator.Current.GenerateFirstNameForPlayer(culture, female).ToString();
        }
    }
}
