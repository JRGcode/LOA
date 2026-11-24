# Integration

Where LOA hooks into the game: game model overrides, shared campaign behaviours and, rarely, Harmony patches in `Patches/`.

Prefer campaign events, then game models, then behaviours. A Harmony patch is the last resort: see "Harmony rules" in AGENTS.md. Model overrides wrap the model registered before LOA, not the vanilla default, so overhauls that replace the same model keep working.

## Changes to vanilla menus and dialogue

- **Tavern mercenaries** (C02, `Systems/Bands/BandsBehavior.cs`). When the session launches, LOA finds the vanilla `town_backstreet` / `recruit_mercenaries` option and wraps its `OnCondition`, so the option is hidden for adventurers while the lockdown and Bands are on. It also adds the dialogue line `loa_mercenary_closed` at priority 110, above vanilla's 100, for the tavern's mercenary leader. No Harmony patch is needed, because `GameMenuOption.OnCondition` is a public field. If the option is missing, for example because another mod replaced it, LOA logs a warning and leaves the tavern alone.
- **Mercenary market** (C02). LOA adds the `loa_market` option to the `town` menu, just after `recruit_volunteers`, and the `loa_market` menu behind it. Both are added through `CampaignGameStarter`.
