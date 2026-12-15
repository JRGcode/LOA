# Integration

Where LOA hooks into the game: game model overrides, shared campaign behaviours and, rarely, Harmony patches in `Patches/`.

Prefer campaign events, then game models, then behaviours. A Harmony patch is the last resort: see "Harmony rules" in AGENTS.md. Model overrides wrap the model registered before LOA, not the vanilla default, so overhauls that replace the same model keep working.

## Changes to vanilla menus and dialogue

- **Tavern mercenaries** (C02, `Systems/Bands/BandsBehavior.cs`). When the session launches, LOA finds the vanilla `town_backstreet` / `recruit_mercenaries` option and wraps its `OnCondition`, so the option is hidden for adventurers while the lockdown and Bands are on. It also adds the dialogue line `loa_mercenary_closed` (text id `loa_mercenary_closed_camp` since C03, pointing to the camp) at priority 110, above vanilla's 100, for the tavern's mercenary leader. No Harmony patch is needed, because `GameMenuOption.OnCondition` is a public field. If the option is missing, for example because another mod replaced it, LOA logs a warning and leaves the tavern alone.
- **Camp menu** (C03, `Systems/Bands/CampMenu.cs`). LOA adds its own `loa_camp` game menu through `CampaignGameStarter`; it changes no vanilla menu. The C02 `loa_market` town option and menu are gone.
- **Camp hotkey** (C03, `Integration/CampHotkey.cs`). `SubModule.OnApplicationTick` checks for X while the map's scene layer has focus and no menu, battle or conversation is open, then opens `loa_camp` with `GameMenu.ActivateGameMenu`. No vanilla map hotkey uses X in 1.5.7.
- **Town menu: Buy provisions** (C04, `Systems/Provisions/ProvisionsBehavior.cs`). LOA adds `loa_town_buy_provisions` to the vanilla `town` menu. It shows only while provisions apply to the player.

- **Conversation: calling in a favour** (C22, `Systems/Intrigue/IntrigueDialogues.cs`). When a session launches, LOA adds its own player lines on vanilla's `hero_main_options` token: one entry line per dialogue whose `entry` is `lord`, `notable` or `any`, shown only while its `EntryIf` passes (for the shipped two, while the hero owes the player a usable favour). The dialogue's nodes are played through a fixed set of LOA lines (`loa_dlg_node`, `loa_dlg_end`, `loa_dlg_option_<n>`, `loa_dlg_leave`) that return to `lord_pretalk`. No vanilla line is changed or hidden.
- **Quest completed** (C21, `Systems/Intrigue/IntrigueBehavior.cs`). `CampaignEvents.OnQuestCompletedEvent`: a vanilla quest finished with success makes its giver, if a living lord or notable, owe the player a weak favour.

## Spawned quest parties (C06)

The PartySpawner (`Services/Spawning`, `Systems/Spawning/SpawnBehavior.cs`) creates bandit parties through `Adapters/CampaignParties.cs`, the same way vanilla quest parties are made in `CaravanAmbushIssueBehavior`: `BanditPartyComponent.CreateBanditParty`, `SetPartyUsedByQuest`, `IgnoreByOtherPartiesTill` and `Ai.SetDoNotMakeNewDecisions`, then LOA gives the move orders. No vanilla menu, model or patch is touched. Every spawned party's id starts with `loa_spawn_`, so after a load LOA can remove any it no longer owns.

## Contracts (C07)

- **Town menu: Contract board** (`Systems/Contracts/ContractBoardMenu.cs`). LOA adds `loa_town_contract_board` to the vanilla `town` menu. It shows only for adventurers while Contracts and Spawned quest parties are on. The board is a `MultiSelectionInquiry`; no vanilla screen is changed.
- **Camp menu**: a contracts header and `loa_camp_abandon_contract`, in LOA's own `loa_camp` menu.
- **Quest log**: each contract is a `LoaContractQuest : QuestBase` (save id 4), made and closed through `ContractJournal`. LOA's own saved state (`loa_contracts`) is the truth; after a load `Reconcile` reopens missing quests and cancels quests with no contract. No vanilla quest or issue is touched.

## Game models (C04)

- `LoaFoodConsumptionModel`: the adventurer's party eats no food items while provisions apply.
- `LoaPartyWageModel`: the adventurer's party's total wage gets one "Adventurer: no wages" line that cancels it.
- `LoaPartyMoraleModel`: while you have provisions, a "Provisions" line cancels the food-variety penalty. At zero, "Out of provisions" gives -30.

All three wrap BaseModel and use `Integration/Upkeep.cs` to decide whether they apply: the main party only, an adventurer clan, and the MCM switch on.

## Game models (C05)

- `LoaPartyHealingModel`: adds `party_healing` to the player party's daily healing for regulars and heroes (not prisoners), one tooltip line per source, and scales the chance a struck-down man dies by `battle_deaths`.
- `LoaMapVisibilityModel`: adds `map_sight` to the player party's spotting range, then caps it at the game's maximum seeing range.
- `LoaBattleRewardModel`: scales the player's share of plundered gold by `battle_gold` and the value of battle loot by `battle_loot`. Vanilla shows no tooltip for either, so the bonus is listed in the camp's upgrade and purpose hints and in `loa.camp_state` / `loa.bonuses`.

These apply to the main party only, and only carry a value while the camp's modifiers are in the modifier service (Camp switch on, an adventurer). All three wrap BaseModel.

## Personal stats from artifacts

- `LoaCharacterStatsModel`: adds `hero_hit_points` to the player hero's maximum hit points, one tooltip line per artifact in the character screen's hit point tooltip. Battles read the same number, so the hero has the extra hit points in the field.
- `LoaGenericXpModel`: multiplies the skill experience the player hero earns, in every skill, by `hero_skill_xp`. The game shows no tooltip for this multiplier, so the bonus shows on the camp screen's Artifacts tab and in `loa.bonuses`.
- `LoaCampaignShipDamageModel`: scales the damage the player's ships take, the hourly wear of the open sea and the damage a ram or blow does to the hull, by `ship_damage_taken`, and stretches the safe-sailing estimate to match. Other parties' ships are untouched. The naval troop stats are in `LoaAgentDamageModel`.
- `LoaPersuasionModel`: adds `hero_skill_charm` (flat Charm), `persuasion_chance` and `persuasion_critical_failure` (percent) to the game's persuasion arguments. The game shows no tooltip for these, so the bonuses show on the camp screen's Artifacts tab and in `loa.bonuses`.

Both apply to the player hero only and wrap BaseModel. They carry a value only while an equipped artifact gives the stat.

## Bands over vanilla's party rules (after C06)

Bands decide an adventurer's troops, so two vanilla party rules step aside while bands shape the player's party (`Upkeep.BandsShape`: the main party, an adventurer clan, Bands switched on).

- `LoaPartySizeLimitModel` wraps BaseModel. When the bands carry more men than vanilla's limit, one line, "Adventurer: your bands set the company's size", raises the limit to the men in the party. The party screen then shows no over-limit warning, and vanilla's over-limit morale penalty and desertion never start.
- `PartyScreenGuard` stops troop upgrades. No model can: the party screen offers an upgrade as soon as a troop has the experience. It is an `IGameStateManagerListener`, registered in `SubModule.OnGameInitializationFinished` (the campaign makes its state manager after `OnGameStart`). When the party screen's `PartyState` is pushed for the main party, it sets vanilla's own `PartyScreenLogic.IsTroopUpgradesDisabled` through its private setter, before the screen is built. Upgrade buttons then show vanilla's "Troop upgrades are currently disabled." Troops still earn experience. If the setter is missing in another game version, LOA logs a warning and upgrades stay vanilla. This is not a Harmony patch.

## Harmony patches

`Patches/LoaPatches.Apply()` runs once in `SubModule.OnGameInitializationFinished`, with Harmony id `loa`. It must not run at module load. Patching runs the target class's static constructor, and `CampaignUIHelper`'s constructor calls `GameTexts.FindText`, which is null until a game exists. Patching at load broke that class and crashed character creation. Each patch looks up its target with AccessTools first. If the target is missing, LOA logs it and switches that feature off.

| Patch | Target | Kind | Why no model or event | Feature lost if missing |
| --- | --- | --- | --- | --- |
| `MapFoodInfoPatch` | `MapInfoVM.UpdatePlayerInfo` | postfix | The map bar reads `MobileParty.Food` straight into a private field | The map bar shows food (0) instead of provisions |
| `PartyFoodTooltipPatch` | `CampaignUIHelper.GetPartyFoodTooltip` | postfix | A static UI helper builds the tooltip from food items | The vanilla food tooltip shows |
| `MapIncidentWindowPatch` | `MapState.StartIncident` | prefix (skips the original only when LOA's window took the incident) | Campaign.Tick hands a checked incident straight to the map screen; no event or model sits between | The game's own incident popup shows instead of LOA's window |
