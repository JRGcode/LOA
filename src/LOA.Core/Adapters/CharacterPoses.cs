using System;
using System.Collections.Generic;
using Helpers;
using LOA.Services;
using LOA.Services.Content;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace LOA.Adapters
{
    /// <summary>
    /// Batch 3: poses and reactions for the 3D people in the event window, looked up the way vanilla's map
    /// conversation does. Every name goes through TryGetValue, because the tableau asserts on an action name it can't
    /// find. Checked against refs/1.5.7: ConversationAnimationManager.ConversationAnims (Dictionary of
    /// ConversationAnimData: IdleAnimLoop, Reactions), CharacterHelper.GetNonconversationPose, HeroViewModel.FillFrom
    /// (useCharacteristicIdleAction), and CharacterViewModel's IdleAction, IdleFaceAnim, CustomAnimation and
    /// IsPlayingCustomAnimations, which CharacterTableauWidget binds.
    /// Raw actions (action="act_...") are checked the way CharacterTableau loads its figure and vanilla's AnimationPoint
    /// checks an action: ActionIndexCache.Create, MBGlobals.GetActionSetWithSuffix(FaceGen.GetBaseMonsterFromRace(race),
    /// isFemale, "_warrior") and MBActionSet.CheckActionAnimationClipExists. CharacterTableau.StartCustomAnimation
    /// asserts on a name it can't find, and follows an action's continue-to action when it ends.
    /// </summary>
    internal static class CharacterPoses
    {
        private const string SystemName = "Events";

        /// <summary>Conversation actions are for people on foot. CharacterTableau uses the same idle on a
        /// mount model when it shows the mount separately, so strip mount gear from the view model's copy.
        /// Verified in HeroViewModel.FillFrom, CharacterViewModel.SetEquipment and CharacterTableau.UpdateMount.</summary>
        public static HeroViewModel CreateStandingFigure(Hero hero)
        {
            var view = new HeroViewModel();
            view.FillFrom(hero, useCharacteristicIdleAction: true);
            // The encyclopedia hides unmet heroes. A dilemma is a face-to-face meeting.
            if (view.IsHidden && !hero.IsChild)
            {
                view.IsHidden = false;
                view.FillFrom(hero.CharacterObject, bannerCode: hero.ClanBanner?.BannerCode);
            }

            if (!string.IsNullOrEmpty(view.EquipmentCode))
            {
                view.SetEquipment(EquipmentIndex.Horse, default);
                view.SetEquipment(EquipmentIndex.HorseHarness, default);
            }

            view.MountCreationKey = string.Empty;
            return view;
        }

        /// <summary>Applies a pose: the body idle, the face, and an action or reaction played once on top.</summary>
        public static void Apply(HeroViewModel? view, Hero? hero, EventPose pose)
        {
            if (view == null || hero == null)
            {
                return;
            }

            try
            {
                var anims = Campaign.Current?.ConversationManager?.ConversationAnimationManager?.ConversationAnims;
                if (anims == null)
                {
                    return;
                }

                // A reaction belongs to a body pose, as in conversation: the one asked for, or the hero's own.
                var bodyPose = pose.Pose ?? CharacterHelper.GetNonconversationPose(hero.CharacterObject);
                anims.TryGetValue(bodyPose ?? string.Empty, out var data);
                if (pose.Pose != null)
                {
                    if (data != null && !string.IsNullOrEmpty(data.IdleAnimLoop))
                    {
                        view.IdleAction = data.IdleAnimLoop;
                    }
                    else
                    {
                        LoaLog.Warn(SystemName, $"Pose \"{pose.Pose}\" isn't in the game's conversation animations; skipped");
                    }
                }

                if (pose.Face != null)
                {
                    view.IdleFaceAnim = pose.Face;
                }

                var warnings = new List<string>();
                var oneShot = EventPoses.ChooseOneShot(
                    pose,
                    bodyPose,
                    name => HasWarriorAction(hero, name),
                    reaction => data?.Reactions != null && data.Reactions.TryGetValue(reaction, out var action) ? action : null,
                    warnings);
                foreach (var warning in warnings)
                {
                    LoaLog.Warn(SystemName, $"{hero.Name}: {warning}");
                }

                if (oneShot != null)
                {
                    PlayOnce(view, oneShot);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not pose {hero.Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// True if the action set the event window's figure of this hero uses has the action. The name must be a known
        /// action at all (Index 0 or more) and have a clip in that set, which depends on race and sex.
        /// </summary>
        private static bool HasWarriorAction(Hero hero, string name)
        {
            var action = ActionIndexCache.Create(name);
            if (action.Index < 0)
            {
                return false;
            }

            var monster = TaleWorlds.Core.FaceGen.GetBaseMonsterFromRace(hero.CharacterObject.Race);
            if (monster == null)
            {
                return false;
            }

            var actionSet = MBGlobals.GetActionSetWithSuffix(monster, hero.IsFemale, "_warrior");
            return actionSet.IsValid && MBActionSet.CheckActionAnimationClipExists(actionSet, in action);
        }

        /// <summary>
        /// Plays an action once. The widget drops IsPlayingCustomAnimations when it ends, but the view model may still
        /// hold true, so it is turned off and on again to start it.
        /// </summary>
        private static void PlayOnce(HeroViewModel view, string action)
        {
            view.IsPlayingCustomAnimations = false;
            view.ShouldLoopCustomAnimation = false;
            view.CustomAnimation = action;
            view.IsPlayingCustomAnimations = true;
        }
    }
}
