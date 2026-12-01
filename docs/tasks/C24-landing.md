# C24: Landing

Roadmap phase 9. Design: [Quests and story → Landing](https://claude.ai/artifact/3ovgWHk3h7XPifHwYzPm6k), and the Troops and rewards tab, where the recruitment lockdown ends "when the player founds or joins a realm and holds land".

Phase 9 has three parts:

- found a realm;
- abandon your realm;
- switch recruitment back on once landed.

The third part needs no new code. Everything that sets an adventurer apart already reads the saved adventurer flag (`AdventurerState`): the recruitment lockdown, provisions, adventurer wages, band shaping, the camp bonuses, the contract board and the map icons. So "landed" means that flag is cleared for the player's clan, and C24 decides when it is cleared and set again.

## Game code checked (refs/1.5.7)

- `KingdomManager.CreateKingdom(name, informalName, culture, founderClan, initialPolicies, ...)`. It leaves mercenary service, carries the founder's wars over and fires `KingdomCreatedEvent`. It is called as `GovernorCampaignBehavior` does, with `culture.DefaultPolicyList`.
- `KingdomCreationModel.GetAvailablePlayerKingdomCultures`, `Kingdom.ChangeKingdomName(name, informalName)` and `FactionHelper.IsKingdomNameApplicable`. `InformationManager.ShowTextInquiry(TextInquiryData)` names the realm, as the governor's dialogue does.
- `KingdomManager.AbdicateTheThrone(kingdom)`:
  - with an eligible clan, it passes the throne to that clan through `ChangeRulingClanAction` and an enforced `KingSelectionKingdomDecision`, and the player stays on as a vassal;
  - with none, it takes the clan out with `ApplyByLeaveKingdom` and destroys the kingdom.
- `ChangeKingdomAction.ApplyByLeaveKingdom` gives the leaving clan's settlements to the kingdom's leader. Also `ApplyByLeaveKingdomAsMercenary`.
- `ChangeOwnerOfSettlementAction.ApplyByGift` and `ApplyByDefault`. `loa.give_fief` uses `ApplyByDefault`, as `campaign.give_settlement_to_player` does; that command needs cheat mode.
- `CampaignEvents.KingdomCreatedEvent` and `OnSettlementOwnerChangedEvent` (settlement, openToClaim, new owner, old owner, capturer, detail).
- `Clan.Fiefs`, `Tier`, `Kingdom`, `IsUnderMercenaryService` and `Culture`, and `Kingdom.RulingClan`, `Leader`, `Culture`, `Fiefs`, `IsEliminated` and `UnresolvedDecisions`.
- `MobileParty.MapEvent`, `SiegeEvent` and `Hero.IsPrisoner`, the same checks as `DefaultKingdomCreationModel.IsPlayerKingdomAbdicationPossible`.

## Rules as built

**Found a realm.** This is a decision (`loa:found_realm`) in a new Realm group on the camp screen's Decisions tab.

- It shows while the player's clan is an adventurer and Landing is on.
- To take it, the player needs:
  - a town or castle;
  - clan tier 3;
  - 400 Prestige and 15,000 denars;
  - no oath as a vassal. A mercenary contract is fine, and founding ends it;
  - to be free, and not in a battle or siege.
- The `found_realm` effect founds a kingdom of the clan's culture. If that culture can't found one, it uses the player's culture, or else the first culture the game allows. The default name is "Realm of" plus the clan's name.
- Founding clears the adventurer flag. A box then asks for the realm's name, checked with the game's own name rule.
- The costs are separate `add_gold` and `add_prestige` effects, guarded by `can_found_realm`. Effects after a skipped one still run, so the guard has to be in the ValidIf.
- The cooldown is 30 days.

**Abandon your realm.** A decision (`loa:abandon_realm`) in the same group.

- It shows while the clan is landed and Landing is on.
- To take it, the player must be free, and not in a battle or siege. A ruler also needs no kingdom votes waiting.
- The `abandon_realm` effect:
  - a ruler abdicates first;
  - a clan still in a kingdom then leaves it;
  - each town and castle left goes to the ruler of a standing kingdom of its culture with the most fiefs, or else the ruler with the most fiefs.
- Then every regular man beyond his bands' full size leaves, but only while bands are on. The clan is an adventurer again.
- Artifacts, bands, companions and gold are kept.
- The cooldown is a year, so the two decisions can't be used to flip back and forth.

**Following the game** (`LandingBehavior`):

- **A kingdom made the vanilla way.** When the game creates a kingdom the player's adventurer clan rules (the governor's "found a kingdom" dialogue), the clan becomes landed at no LOA cost.
- **A vassal granted a fief.** An adventurer sworn to a kingdom as a vassal who is granted a town or castle is landed. Granted means by the king's decision, a gift, a barter or a plain change of owner.
- **An independent company or mercenary that takes a fief** stays an adventurer. A message points it to Found a realm.
- **On load.** An adventurer-flagged clan that rules a kingdom, or holds a fief as a vassal, becomes landed. This settles older saves.
- **The last fief lost.** When a landed clan loses its last town or castle, the event `loa:realm_lost` offers two options:
  - "Take to the road again", which runs `abandon_realm`;
  - "Hold on", which needs nothing.

**Settings and commands:**

- A **Landing** switch in Mod Options, in the "Lands and realms" group. Turning it off:
  - hides the realm decisions;
  - stops the automatic landing;
  - leaves the flag as it is.
- Console commands:
  - `loa.landing` shows the status;
  - `loa.found_realm [force]` founds a realm without the costs. It needs a fief unless forced;
  - `loa.abandon_realm` gives up the realm now;
  - `loa.give_fief <settlement id>` gives the player a town or castle;
  - `loa.realm_lost` offers the realm_lost event.

**Saving.** There are no new save ids. The adventurer flag is already saved by `AdventurerBehavior` under `loa_adventurers`.

## Where the code differs from the design or fills a gap

These are noted on the design doc:

- The design says the adventurer flag lasts "while it holds no fiefs". As built, an independent company that takes a fief stays an adventurer until it founds a realm, because the Found a realm decision needs a fief in hand. A vassal granted a fief is landed at once.
- The design gives no costs. The values chosen are tier 3, 400 Prestige and 15,000 denars, with a 30-day cooldown to found and a year to abandon.
- Losing the last fief doesn't make the clan an adventurer on its own. The player chooses in `loa:realm_lost`.
- Abandoning keeps bands, artifacts and companions, and sends away only the men outside bands, so the company is the same size an adventurer could field.

## Files

- **Added:**
  - `Systems/Landing/IRealmWorld.cs`
  - `LandingService.cs`, `LandingScripts.cs` and `LandingBehavior.cs`
  - `Adapters/CampaignRealm.cs`
  - `Integration/Console/LoaLandingCommands.cs`
  - `events/landing.xml`
  - `tests/LOA.Tests/LandingTests.cs` (33 tests)
- **Changed:**
  - `ScriptContext` (`Landing`)
  - `LoaServices` (`LandingOrNull` and `UseRealm`)
  - the settings (`LandingEnabled`)
  - `SubModule`
  - `decisions.xml` (two decisions)
  - `schemas/shared/Scripting.xsd` (five conditions and two effects)
  - `docs/art-needed.md` (rows 114 to 116)

New conditions are `landing_enabled`, `fiefs_at_least`, `clan_tier_at_least`, `can_found_realm` and `can_abandon_realm`. New effects are `found_realm` and `abandon_realm`.

## Not done

- No art yet for the two decisions or the event. Each falls back to its default picture.
- The camp screen opens with X only while bands are on, which was already true. With bands off, use `loa.take_decision loa:abandon_realm`.
