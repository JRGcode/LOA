# Integration

Where LOA hooks into the game: game model overrides, shared campaign behaviours and, rarely, Harmony patches in `Patches/`.

Prefer campaign events, then game models, then behaviours. A Harmony patch is the last resort: see "Harmony rules" in AGENTS.md. Model overrides wrap the model registered before LOA, not the vanilla default, so overhauls that replace the same model keep working.
