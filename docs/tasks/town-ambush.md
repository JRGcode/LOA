# Town ambush

`loa:night_ambush` (town at night): a Scouting or Roguery check, or a straight fight. A failed check opens a street fight
in the town centre, the player alone against 2 to 10 attackers: one more every 4 levels, one troop tier higher every 6 (up to 6), with the town culture's
soldiers joining as deserters from tier 3. Winning pays 30 per tier
plus a fiftieth of their kit. Losing takes 100 + 25 per level + twice that reward, up to what you carry, and leaves you
at a tenth of your health. No save changes.

## In-game check

1. In a town, `loa.fire_event loa:night_ambush` and choose to draw your weapon.
2. The town centre loads with you facing the bandits, who attack. No alley or quest changes follow.
3. Win: press the leave key, a message shows the gold and "The Lane Is Yours" follows.
4. Lose: the same with gold taken, wounded health and "Left in the Gutter". Retreating mid-fight counts as a loss.
5. Wounded, the event does not appear.
