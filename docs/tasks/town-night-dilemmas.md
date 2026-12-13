# Town night: moral dilemmas and more events

Content only, in `src/LOA.Content/ModuleData/LOA/events/town-night.xml`. No code or save changes.
The events use the existing `town_night` trigger and `loa:town_night` category, so the events on/off switch covers them.

## In-game check

Run each with `loa.fire_event <id>` while in a town. Note your gold, morale and traits before choosing.

| Id | Check |
| --- | --- |
| `loa:night_doorway_sleeper` | Paying for a bed raises Generosity and Mercy XP and adds morale. Emptying the bowl gives 8 gold, lowers both traits and costs morale |
| `loa:night_lost_purse` | Returning raises Honor. Keeping gives 150 gold and lowers Honor and Generosity |
| `loa:night_bread_thief` | Paying raises Generosity and Mercy. Calling the watch lowers Mercy |
| `loa:night_house_fire` | Both checks show odds. Success and failure each show their result text |
| `loa:night_company_brawl` | Paying costs 120 gold and raises morale. Leaving them lowers it |
| `loa:night_dice_game` | Gold moves as the result says. Cheating lowers Honor |

For every event:

- Each morale change appears in the party morale tooltip with its source name.
- With no gold, the paying options are disabled and at least one option can still be chosen.
- The town night picture shows (the events have no art of their own yet).
