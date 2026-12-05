# Task: Pose actions

## Goal

A dilemma's `<Pose>` can play any action from the game's warrior action set, such as a cheer, a bow, a threat or a kneel, not only the six conversation reactions.

## Design

Events, "Dilemmas": the window shows the player and the actor as posed 3D figures (C15, testing notes batch 3). The design names no animation list, so this widens what `<Pose>` can reach without changing how the window works.

## What changed

- `schemas/shared/Scripting.xsd`: `CharacterPose` gains `action`, which must match `act_[a-z0-9_]+`. Events and dialogue options both use this type. Dialogue options already accepted `<Pose>`, but only the event window plays poses, so `action` does nothing in dialogue yet, like the rest of `<Pose>`.
- `src/LOA.Core/Services/Content/EventPoses.cs`: reads `action`. A name in the wrong form is an error, which skips the event like any other bad content. A pose with only an action is allowed. `ChooseOneShot` picks what plays: the action if the person's action set has it, otherwise the reaction, otherwise nothing, with a warning for each name the game lacked.
- `src/LOA.Core/Services/Content/EventTemplates.cs`: `EventPose.Action`, an optional last constructor argument, so the window's own "took the check well/badly" pose is unchanged.
- `src/LOA.Core/Adapters/CharacterPoses.cs`: `HasWarriorAction` checks the name before it reaches the tableau, which asserts on a name it can't find. The action plays through the same `CustomAnimation` path as reactions.
- `src/LOA.Content/ModuleData/LOA/events/events.xml`: three poses use it (see the in-game check).
- `docs/modding-guide.md`: the `<Pose>` row lists `action`.

No new save ids, settings, strings or bonuses.

## Game code checked (refs/1.5.7)

- `TaleWorlds.MountAndBlade.View/Tableaus/CharacterTableau.cs`: the figure's action set is `MBGlobals.GetActionSetWithSuffix(FaceGen.GetBaseMonsterFromRace(race), isFemale, "_warrior")`. `StartCustomAnimation` asserts when `ActionIndexCache.Create(name).Index < 0`. When an action ends, `StopCustomAnimationIfCantContinue` moves on to its continue-to action, so a kneel can stay kneeling.
- `TaleWorlds.MountAndBlade/ActionIndexCache.cs`, `MBAnimation.GetActionCodeWithName`, `MBActionSet.CheckActionAnimationClipExists`, `MBGlobals.GetActionSetWithSuffix`.
- `SandBox/Objects/AnimationPoints/AnimationPoint.cs`: vanilla checks an action against an agent's set with `CheckActionAnimationClipExists`, as LOA now does.
- `Native/ModuleData/action_sets.xml` (game data, not committed): `act_conversation_threat_point`, `act_main_story_conspirator_kneel_down_1` (and `_continue`) and `act_taunt_01` are in `as_human_warrior`. `as_human_female_warrior` builds on it.

## Tests

`tests/LOA.Tests/EventPoseTests.cs`: an action alone loads; an action loads beside pose, face and reaction; five badly formed names are errors; and `ChooseOneShot` plays a known action, falls back to the reaction, skips with no reaction, warns twice when both are missing, leaves reaction-only poses as they were, and plays nothing for a pose with neither.

## Not checked

The agent can't run the game. Whether each action looks right in the window's frame (facing, cropping, the kneel holding) is for the in-game check. See [pose-actions-in-game-check.md](pose-actions-in-game-check.md).
