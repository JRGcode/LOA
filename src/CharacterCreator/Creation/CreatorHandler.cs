using System;
using CharacterCreator.Api;
using TaleWorlds.CampaignSystem.CharacterCreationContent;

namespace CharacterCreator.Creation
{
    /// <summary>
    /// Swaps vanilla's seven creation steps for the creator's one screen. Checked against refs/1.5.7:
    /// CharacterCreationManager (its constructor fires OnCharacterCreationInitialized, then every handler's
    /// InitializeContent, then every AfterInitializeContent, in priority order; AddStage, RemoveStage, GetStage,
    /// GetTotalStagesCount) and CharacterCreationCampaignBehavior, which registers at 800 and adds the seven stages
    /// in InitializeContent. The creator steps aside, leaving the game's own creation, when another mod has changed
    /// those stages (it can't tell what theirs need) or an extension asks it to.
    /// </summary>
    internal sealed class CreatorHandler : ICharacterCreationContentHandler
    {
        /// <summary>After vanilla's 800, so its stages are in place, and before mods that tweak the stages later.</summary>
        public const int FirstPriority = 850;

        private const int VanillaStageCount = 7;

        public static void Register(CharacterCreationManager manager)
        {
            var handler = new CreatorHandler();
            for (var priority = FirstPriority; priority < FirstPriority + 10; priority++)
            {
                try
                {
                    manager.RegisterCharacterCreationContentHandler(handler, priority);
                    return;
                }
                catch (ArgumentException)
                {
                    // Another mod has this priority; try the next.
                }
            }

            CreatorLog.Warn("Every priority from 850 to 859 is taken; the game's own creation runs");
        }

        public void InitializeContent(CharacterCreationManager characterCreationManager)
        {
        }

        public void AfterInitializeContent(CharacterCreationManager manager)
        {
            CreatorSession.End();
            try
            {
                if (CharacterCreatorApi.AnySuppresses((extension, ex) => CreatorLog.Error($"{extension.Id} failed to say whether to step aside", ex)))
                {
                    CreatorLog.Info("A mod asked for the game's own creation this time");
                    return;
                }

                if (!HasVanillaStages(manager))
                {
                    CreatorLog.Warn("Character creation's steps were changed by another mod; the game's own creation runs");
                    return;
                }

                if (!CreatorSession.Begin(manager))
                {
                    CreatorLog.Warn("No culture can be chosen; the game's own creation runs");
                    return;
                }

                manager.RemoveStage<CharacterCreationCultureStage>();
                manager.RemoveStage<CharacterCreationFaceGeneratorStage>();
                manager.RemoveStage<CharacterCreationNarrativeStage>();
                manager.RemoveStage<CharacterCreationBannerEditorStage>();
                manager.RemoveStage<CharacterCreationClanNamingStage>();
                manager.RemoveStage<CharacterCreationReviewStage>();
                manager.RemoveStage<CharacterCreationOptionsStage>();
                manager.AddStage(new CreatorStage());
                CreatorLog.Info("Character creation is the one-screen creator");
            }
            catch (Exception ex)
            {
                CreatorSession.End();
                CreatorLog.Error("Could not set up the creator; the game's own creation runs", ex);
            }
        }

        public void OnStageCompleted(CharacterCreationStageBase stage)
        {
        }

        public void OnCharacterCreationFinalize(CharacterCreationManager characterCreationManager)
        {
            try
            {
                CreatorSession.Current?.MoveToStart();
            }
            catch (Exception ex)
            {
                CreatorLog.Error("Could not move the party to its start town", ex);
            }

            CreatorSession.End();
        }

        private static bool HasVanillaStages(CharacterCreationManager manager) =>
            manager.GetTotalStagesCount() == VanillaStageCount
            && manager.GetStage<CharacterCreationCultureStage>() != null
            && manager.GetStage<CharacterCreationFaceGeneratorStage>() != null
            && manager.GetStage<CharacterCreationNarrativeStage>() != null
            && manager.GetStage<CharacterCreationBannerEditorStage>() != null
            && manager.GetStage<CharacterCreationClanNamingStage>() != null
            && manager.GetStage<CharacterCreationReviewStage>() != null
            && manager.GetStage<CharacterCreationOptionsStage>() != null;
    }

    /// <summary>The creator's one stage. Its view is <see cref="UI.CreatorStageView"/>.</summary>
    public sealed class CreatorStage : CharacterCreationStageBase
    {
    }
}
