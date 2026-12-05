# Task: F03 Adventurer state and recruitment lockdown

Roadmap phase 1, Foundation. Follows F02 (modifier service). Covers two Foundation items, adventurer state and the recruitment lockdown, and the lockdown's own switch.

## Goal
The player's clan is flagged as an adventurer and the flag is saved. While it is, the player can't recruit volunteers from notables or recruit prisoners, so gold and rewards become the only ways to grow an army. AI lords recruit as normal. A settings switch turns the lockdown off, or limits it to volunteers.

## Design
"Troops and rewards" → Vanilla systems removed or changed, and its implementation notes. "Architecture and modding" → the overhaul table (each system has an on/off switch).

Decisions made here:
- **Adventurer state** is a set of clan ids. Phase 1 adds only the player clan, on the first session of a campaign. The design calls the check `AdventurerState.IsAdventurer(clan)`.
- **Three settings modes** (on, off, volunteers only) become two MCM switches: "Recruitment lockdown" and "Also close prisoner recruitment". Lockdown on with prisoners off is the volunteers-only mode.
- **The recruit menu option is hidden**, as the design says ("remove the recruit menu options"). This is done with a `SettlementAccessModel` override, not a patch.
- **No Harmony backstop.** The design asks for a patch on the recruit screen's open call. Instead, `VolunteerModel.MaximumIndexHeroCanRecruitFromHero` returns -1 for adventurers, which locks every slot on the screen, and the AI uses the same check. This follows the rule to prefer models over patches. I'll leave a design-doc comment about it.

## Game code checked (refs/1.5.7)
- `ComponentInterfaces/VolunteerModel.cs`. `Helpers/HeroHelper.HeroCanRecruitFromHero` allows a slot when `index <= MaximumIndexHeroCanRecruitFromHero`, so -1 closes every slot. The AI does the same check in `RecruitmentCampaignBehavior` (line 536).
- `ComponentInterfaces/PrisonerRecruitmentCalculationModel.cs`. The party screen's recruitable counts come from `CalculateRecruitableNumber` (`PartyScreenData` lines 107 and 200; `PartyScreenLogic` line 814). The AI uses `ShouldPartyRecruitPrisoners` and `IsPrisonerRecruitable` (`RecruitPrisonersCampaignBehavior`).
- `ComponentInterfaces/SettlementAccessModel.cs` and `CampaignBehaviors/PlayerTownVisitCampaignBehavior.cs`. The town and village "Recruit troops" options ask `CanMainHeroDoSettlementAction(..., RecruitTroops, ...)`. Through `Helpers/MenuHelper.SetOptionProperties`, `false` with `disableOption=false` hides the option.
- `CampaignBehaviorBase.cs`, `IDataStore.cs` and `CampaignBehaviorDataStore.cs`. On load, a key that was never saved returns false and leaves the field as it was, so older saves load cleanly. `List<string>` is already a saveable container (`SaveableBasicTypeDefiner`), so no new save ids are needed.
- `Clan.PlayerClan`, `Hero.Clan`, `MobileParty.ActualClan`, and `MBObjectBase.StringId` (TaleWorlds.ObjectSystem, decompiled for this task).
- MCM 5.12.3: `AttributeGlobalSettings<T>`, `SettingPropertyBool`, `SettingPropertyGroup` (the package was decompiled to scratch, not to the repo).

## Files
- Add: `State/AdventurerState.cs`. A pure set of clan ids with `IsAdventurer`, `Set`, `Load` and `ToList`.
- Add: `Systems/Adventurer/AdventurerBehavior.cs`. Flags the player clan on the first session and saves the set under the key `loa_adventurer_clans`.
- Add: `Systems/Recruitment/RecruitmentLockdown.cs`. Pure rules: given the settings and the adventurer flag, it says whether volunteers or prisoners are closed.
- Add: `Services/ILoaSettings.cs` and `Integration/Settings/LoaMcmSettings.cs` (MCM), plus `Integration/Settings/McmSettingsSource.cs`, which falls back to the defaults if MCM can't be read.
- Add: `Integration/Models/LoaVolunteerModel.cs`, `LoaPrisonerRecruitmentModel.cs` and `LoaSettlementAccessModel.cs`. Each wraps the model registered before it.
- Add: `Integration/GameClans.cs`. The adapter from `Clan`, `Hero` and `PartyBase` to the adventurer check.
- Add: `Integration/Console/LoaRecruitmentCommands.cs` with `loa.lockdown` (status) and `loa.set_adventurer <true|false>`.
- Change: `LoaServices` (Settings, Adventurers), `SubModule` (register the models and the behaviour), `State/SaveIds.md` (record the behaviour key).
- Don't touch: the F02 modifier code, except to share `LoaServices`.

## Acceptance criteria
- [x] The player clan is an adventurer in a new campaign and in a loaded F02-era save, and the flag survives save and load
- [x] Adventurers see no "Recruit troops" option in towns or villages
- [x] Prisoners in an adventurer's party never become recruitable; AI lords still recruit both kinds
- [x] Turning the lockdown off reopens both; turning prisoners off reopens only prisoners
- [x] `loa.set_adventurer false` reopens recruitment, which shows the gate works
- [x] Unit tests cover AdventurerState and the lockdown rules
- [x] Every new player-facing string has a `{=loa_...}` id

## Out of scope
Tavern mercenaries (these get replaced by the LOA mercenary market later), bandits and minor factions joining through dialogue, vanilla quest troop rewards, party size, troop upgrades, NPC adventurer clans, and the content-pack loader.

## In-game check
Its in-game check doc was removed at the 1.0.0 release.
Status: done. The human tester ran all 14 steps on 2026-11-23 and all passed.
