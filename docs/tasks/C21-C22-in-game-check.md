# C21, C22 in-game check: Intrigue

This check is for the human tester. The agent has not run any of it. The notes are in [C21-C22-intrigue.md](C21-C22-intrigue.md).

## Setup

1. Close the launcher, then deploy with `dotnet build -c Release -p:DeployToGame=true`.
2. Open LOA's log at `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`. Intrigue lines start with `[Intrigue]`.
3. Start a new sandbox campaign as an adventurer, or load a save from before this change.
4. Open the developer console with Alt + ~. Unpause the map between steps so the daily tick runs.
5. Pick a lord to test with, for example the ruler of the nearest town. In the commands below, `<lord>` is their name or string id, and `<notable>` is a notable in a town you can reach.

## Checks

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Press X to open the camp screen | An eighth rail button with a sealed-letter icon. Its tooltip says "Intrigue" |
| 2 | Click it | "0 secret(s) known, 0 favour(s) owed". Both columns show their empty text |
| 3 | `loa.give_favour <lord>` | "<lord> owes you a favour." in the message log. The Intrigue tab lists them as "A favour", "Ready to call in" |
| 4 | Ride to the lord and talk to them | Among your lines: "About that favour you owe me..." |
| 5 | Choose it | They answer "I have not forgotten...". The options are "[Favour] Only your friendship...", "[Favour] My men want paying..." (greyed out with a reason if they have under 2000 denars) and "Nothing yet...". "Clear my name" is missing, because you have no crime with their realm |
| 6 | Choose "Nothing yet..." | The conversation goes back to the lord's usual options. ("Let us speak of something else." at the bottom of the list does the same.) `loa.intrigue` still lists the favour |
| 7 | Talk again, open the favour line and choose "[Favour] Only your friendship..." | Relation with the lord goes up by 15. The favour is gone: "About that favour..." no longer shows, and the Intrigue tab has no favour for them |
| 8 | Commit a crime in that realm (for example, attack one of its villagers) so your crime rating there is above 0, then `loa.give_favour <lord>` and talk to them | "[Favour] My name has been blackened..." now shows. Choosing it sets your crime rating with that realm to 0 |
| 9 | `loa.give_favour <lord> strong`, then call it in with any favour option | `loa.intrigue` and the Intrigue tab show "Leverage" and "Resting: 84 day(s)". The favour line doesn't show when you talk to them. Leverage is never spent |
| 10 | `loa.give_favour <notable>` and talk to them | The notable's version shows: "Clear my name" (only with crime), "speak for me" (relation +20) and 1000 denars |
| 11 | Do one of a notable's own quests (from "Is there any work?") to success | A message says they owe you a favour |
| 12 | `loa.reveal_secret <lord>`, trying other lords until one says it was revealed | A message: "You learn a secret of <lord>: <secret>". The Intrigue tab lists the secret with the lord's portrait, the secret's name in purple and its text |
| 13 | Hover over Expose and over Hold it over them | Expose shows the renown and relation it costs them. Hold says whether it gives a favour called in once or leverage every 84 days |
| 14 | Press Hold it over them | The secret leaves the list and the lord is listed under favours: "Leverage" for a strong secret, "A favour" for a weak one |
| 15 | Reveal another lord's secret, then press Expose | A message "You expose ...". Their clan's renown drops (the clan screen) and their relation with you drops. The secret leaves the list |
| 16 | Appoint a companion with Roguery as Spymaster on the Officers tab (needs the command tent's second tier) | The post shows the spymaster medallion (an eye in a mask) and a bonus "Daily chance to learn a secret" of 1 to 10, higher with more Roguery. Over days or weeks, "You learn a secret of ..." messages appear |
| 17 | `loa.play_dialogue loa:favour_lord <lord>` with a favour owed, then close the console | The same dialogue plays in the event window. Choosing a "[Favour]" option there spends the favour too |
| 18 | Save, quit to the menu and load | `loa.intrigue` lists the same secrets and favours, with the same rest days |
| 19 | In Mod Options, turn Intrigue off | The Intrigue rail button is gone. No favour line shows in conversation. Quests no longer give favours. The game plays on normally |

Report anything that differs, with the step number and the log lines around it.
