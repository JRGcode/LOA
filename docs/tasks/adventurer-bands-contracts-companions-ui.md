# Adventurers, recruitment, contract challenges and camp UI

## Plan

- Share camp band eligibility and pricing with NPC adventurers. Check their population after losses and give newly generated companies localized names from culture-specific pools.
- Open a spouse's recruitable cultural bands at clan tier 3. Add a Sword Sisters recruitment charter gated by the founding captain, clan progression, Prestige and gold.
- Add contract acceptance effects that schedule XML-authored skill dilemmas. Reuse the event queue and remove unshown challenges when the contract ends.
- Use the modifier stack for companion slots, hit points and skill experience. Extend the existing game models.
- Reuse the event transition for the opening page and existing button brushes for a vertical camp sidebar.
- Cover the shared rules with focused tests, validate content, build, and document human checks.

The linked design artifact was inaccessible. The feature brief and the existing [camp recruitment](C03-camp-recruitment.md), [NPC adventurers](C25-npc-adventurers.md), [contract types](C10-contract-types.md), and [event](C15-events.md) briefs describe the base systems updated here.

## Implementation notes for Claude

### NPC adventurers

NPC companies use the shared tier 2–5 culture filter, base band capacity, company-size price factor and game recruitment cost for their own leader. They start with a band from the lowest available tier and refill existing bands with cash before buying more. They keep the AI's 500-denar reserve and 60-person hard limit. Named companies can still specify their own starting band composition. Old companies preserve the roster they already have.

The hourly check fills vacancies below a floor of four, reduced when the MCM cap is lower. Daily growth continues to the cap. Names come from `Nickname` entries in `adventurers.xml`. An explicit named company's name wins. The migration replaces the old default leader-derived name when an older company next updates its profile.

**Compatibility note.** Bannerlord 1.5.7's `RecruitmentCampaignBehavior.CheckRecruiting` buys directly from the tavern before it reaches `VolunteerModel`. The guarded Harmony prefix skips this pass for LOA companies while their bands and the recruitment lockdown are enabled. The separate `PartyTroopUpgradeModel` wrapper stops engine auto-upgrades. Both are scoped to LOA NPC companies.

### Band unlocks

Clan tier 3 and a living spouse of a different culture open that spouse's ordinary tier 2–5 recruitment list. This access follows the current marriage. It leaves tier 6 and reward-only bands to the usual unlocks. Bands purchased through a marriage can still be refilled after the marriage ends.

A campaign founded by a woman gets a tier 3 charter and a tier 4 veteran decision for the Sword Sisters. The decisions cost gold and Prestige and grant permanent band unlocks. The save records the founder at character creation. An older campaign without that record uses the captain present when it first loads this build.

### Contract challenges

Each shipped contract configures a follow-up event with `OnAccept` and `start_event`. Seven dilemmas cover the 18 templates. The checks use Roguery, Tactics, Scouting, Trade, Leadership or Charm. A win grants 900 XP and +2 patron relation. A loss costs 2 relation. An option carries on with the original terms. Queued challenges are scoped to the active contract, survive saves and are cleared if the job ends before the window opens.

### Companion bonuses

The modifier keys are `companion_limit`, `companion_hit_points`, `companion_skill_xp` and `companion_damage`. They affect the clan's hire limit, companion maximum health, skill XP and damage in live battles respectively. The Command tent and artifact XML supply examples. Equipped and camp bonuses combine through the modifier service. Artifacts keep the bonuses they rolled when granted.

### Camp sidebar and dilemma transitions

The sidebar uses the existing icons with a thin divider at the top of each row after the first. A short gold marker identifies the selected tab. The dividers belong to their rows, so hidden tabs leave no gap. The same 220 ms leftward slide used for a page turn now runs before the last page closes. The map stays paused with input captured until the panel leaves. Bannerlord 1.5.7's `MapScreen.RemoveMapView` finalizes the view, and `MapViewsContainer.ForeachReverse` ticks over a snapshot, so teardown can run once the slide finishes.

### Game API references

Checked Bannerlord 1.5.7's `RecruitmentCampaignBehavior.cs`, `PartyUpgraderCampaignBehavior.cs`, `PartyTroopUpgradeModel.cs`, `PartyBase.cs`, `MobileParty.cs`, `TroopRoster.cs`, `Hero.cs`, `Clan.cs`, `CampaignEvents.cs`, `CharacterCreationState.cs`, `TextObject.cs`, `DefaultClanTierModel.cs`, and the existing health, XP and damage model integration. `StackLayout.cs` skips hidden children when measuring and laying out the camp's vertical tab list.

## Verification

The Release solution build reported zero warnings. All 1,215 unit tests and all 31 content XML files passed. The deployment copied the LOA DLL, prefab and content into the Bannerlord install. SHA-256 checks matched the tested files to the installed files. The module packaging target emitted its existing generated-code CS0168 warning. The in-game checks are pending. [Human test checklist](adventurer-bands-contracts-companions-ui-in-game-check.md)

The sidebar and exit animation follow-up passed a clean Release build, 1,216 unit tests and validation of all 31 content XML files. The deployed DLL and both UI prefabs match the workspace files.
