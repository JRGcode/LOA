# Vanilla incidents and band troops, and artifact tooltip names: in-game check

This check is for the human tester. The agent has not run any of it. It covers [incident-troops-and-artifact-tooltip.md](incident-troops-and-artifact-tooltip.md).

## Setup

1. Close the game and deploy with `dotnet build -c Release -p:DeployToGame=true`.
2. Load a game as an adventurer company with Bands on and at least 30 regular troops (`loa.give_band <id> [count]` adds bands).
3. In `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`, look for `Incident troop effects held while bands shape the party: 10 of 10 patched`. No `Patch target ... not found` lines should appear.
4. Open the developer console with Alt + ~.

## Incidents

| Step | Do | You should see |
| --- | --- | --- |
| 1 | `loa.fire_incident` | A list of the incident ids that can open here. Leave a village first if the list is short: most incidents need a place or a party size |
| 2 | `loa.bands`, and note each band's size | — |
| 3 | `loa.fire_incident incident_suitable_boy` after leaving a village (needs 30 or more regulars), then unpause | The vanilla incident opens with its usual text, options and hints, such as "1 troop gets killed" |
| 4 | Pick an option whose hint kills or removes a troop with no "% chance" in it | The result says "Your bands hold their ranks: the company's troops are unchanged." Any other effects of that option, such as relation, still apply |
| 5 | `loa.bands` | Every band is the same size as in step 2. The party screen shows no new or missing troops |
| 6 | With 5 or more mounted troops, try `incident_glanders_outbreak`, which demotes cavalry (the reported bug) | Pick its demote option. Every troop keeps its tier. That option only has a 25% chance, so with no result line, nothing was rolled: fire it again |
| 7 | Try an incident whose option wounds only, or touches prisoners | Wounds and prisoner changes still happen as in vanilla |
| 8 | Mod Options: switch Bands off, then repeat step 3 or 6 | The troop effects now apply as vanilla wrote them, with no held line |
| 9 | Save, load and fire an incident again | Same as step 4 |

## Artifact tooltip

| Step | Do | You should see |
| --- | --- | --- |
| 10 | `loa.fire_event loa:varek_sworn_oath` | Varek's oath event |
| 11 | Hover over the option that gives the charm | "Gain a masterwork charm", not "Gain loa:charm_masterwork" |
| 12 | Hover over options in any other event that gives or needs an artifact, such as the road encounter that sells a charm | Each names the artifact in words |
