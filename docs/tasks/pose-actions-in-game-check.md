# Pose actions: in-game check

This check is for the human tester. The agent has not run any of it. It covers [pose-actions.md](pose-actions.md).

## Setup

1. Close the game, then deploy with `dotnet build -c Release -p:DeployToGame=true`.
2. Open LOA's log at `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.
3. Load a campaign as an adventurer company with at least one companion in the party. For step 4 you also want a female companion.
4. Open the developer console with Alt + ~.

## Actions that play

| Step | Do | You should see |
| --- | --- | --- |
| 1 | `loa.fire_event loa:officers_quarrel`, then close the console | The window opens. The actor (your companion) stands aggressive with a furious face, then points at someone once and settles back into the aggressive stance. No assert or error box. |
| 2 | Close it, `campaign.set_player_trait Honor \| 1`, then fire `loa:officers_quarrel` again and choose "Remind them both of the oath..." | On the outcome page the actor kneels and stays down on one knee. If the figure kneels and then stands up, note it: the kneel has no continue loop in the tableau. |
| 3 | Look at the kneeling figure in the frame | The figure isn't cropped badly by the bottom edge, and faces the camera, not away from it. |
| 4 | Repeat steps 1 and 2 with a female companion as the actor (move the male companions out first, or recruit one) | The same point and kneel play on the female figure. |
| 5 | Enter a town while carrying an artifact, or `loa.give_artifact <id>` first, then `loa.fire_event loa:artifact_rival_claim` | The claimant stands aggressive with an angry face. |
| 6 | `campaign.set_skill_player Charm \| 0`, then choose "Face them down in front of the crowd" until the check fails (fire the event again if it passes) | On the failure page the claimant plays a taunt once, then stands confident with a mocking face. Note if the taunt looks like it needs a weapon in hand. |
| 7 | Search LOA.log for "action set" | No warnings from steps 1 to 6. |

## A name the game doesn't have

| Step | Do | You should see |
| --- | --- | --- |
| 8 | In the deployed `Modules\LOA\ModuleData\LOA\events\events.xml`, change `act_main_story_conspirator_kneel_down_1` to `act_not_a_real_action`. Save, then run `loa.reload` | No load error. The name is well formed, so only the game can tell it's unknown. |
| 9 | Repeat step 2 | The actor plays the "positive" reaction instead of kneeling. No assert or error box. LOA.log has a warning: `Action "act_not_a_real_action" isn't in this person's action set; playing reaction "positive" instead`. |
| 10 | Change it to `kneel` (not an act_ name), save, run `loa.reload` | LOA.log reports an error for that `<Pose>`: action must be a game action name. `loa:officers_quarrel` is skipped until it is fixed. |
| 11 | Redeploy (`dotnet build -c Release -p:DeployToGame=true`) to put the real file back | |

## Save and switch off

| Step | Do | You should see |
| --- | --- | --- |
| 12 | Save and load with the event window closed | The save loads as before. Nothing about poses is saved. |
| 13 | Turn off "Random events" (under "Events and stories") in the mod options, then play a few days | No random event window opens and the game plays on. |
