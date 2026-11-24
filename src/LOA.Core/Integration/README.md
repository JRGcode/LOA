# Integration

Where LOA hooks into the game: game model overrides, shared campaign behaviours and, rarely, Harmony patches in `Patches/`.

Prefer campaign events, then game models, then behaviours. A Harmony patch is the last resort: see "Harmony rules" in AGENTS.md. Model overrides wrap the model registered before LOA, not the vanilla default, so overhauls that replace the same model keep working.

## Changes to vanilla menus and dialogue

- **Tavern mercenaries** (C02, `Systems/Bands/BandsBehavior.cs`). When the session launches, LOA finds the vanilla `town_backstreet` / `recruit_mercenaries` option and wraps its `OnCondition`, so the option is hidden for adventurers while the lockdown and Bands are on. It also adds the dialogue line `loa_mercenary_closed` (text id `loa_mercenary_closed_camp` since C03, pointing to the camp) at priority 110, above vanilla's 100, for the tavern's mercenary leader. No Harmony patch is needed, because `GameMenuOption.OnCondition` is a public field. If the option is missing, for example because another mod replaced it, LOA logs a warning and leaves the tavern alone.
- **Camp menu** (C03, `Systems/Bands/CampMenu.cs`). LOA adds its own `loa_camp` game menu through `CampaignGameStarter`; it changes no vanilla menu. The C02 `loa_market` town option and menu are gone.
- **Camp hotkey** (C03, `Integration/CampHotkey.cs`). `SubModule.OnApplicationTick` checks for X while the map's scene layer has focus and no menu, battle or conversation is open, then opens `loa_camp` with `GameMenu.ActivateGameMenu`. No vanilla map hotkey uses X in 1.5.7.
