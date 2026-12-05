# Road dilemmas, artifact forging and companion invitations

## Dilemmas

- **Terms at the Tavern** picks a recruitable independent wanderer in the visited town. The strongest of the wanderer's six combat skills sets the friendly contest. Winning recruits them for free. Paying uses the native hiring quote. Refusal costs 6 Prestige and 3 morale for four days. A failed contest costs only morale. Town, slot and fee are rechecked at recruitment.
- **A Captain's Perfume** is a four-choice story in the Stories journal. Pay for a bottle, carrier oil, heart notes and fixative. Premium purchases cost 2,600, 3,800, 5,200 and 6,800 denars. The count of premium ingredients determines one of five trinkets. Four premium picks give the Masterwork Fourfold Attar, with +6 party morale, +9% hero skill XP, +8% contract Prestige and +8% Prestige gain. The story records premium choices with short-lived flags and cleans them up on completion, abandonment or expiry.
- **Wax on Every Box** is a travelling merchant's 1,250-denar gamble. Trade success yields a Masterwork charm. Roguery success yields a Masterwork blade. Failure on either route yields a Common charm.
- **Search for a missing companion** rolls in mountain terrain and selects a healthy companion from the main party. The Scouting, Athletics and wait choices can rescue them, wound them, or wound troops. The companion stays alive and the wound uses normal Bannerlord recovery.
- **Twelve land dilemmas and three sea dilemmas** broaden the existing catalogue. Six land dilemmas require a different Calradian culture. Counting distinct events with fixed checks, all 18 base skills occur in at least three. Each War Sails skill occurs in all three optional sea dilemmas. They require a seagoing party and the registered DLC skills.

The [dilemma writing reference](../dilemmas.md#road-encounters-and-perfume) includes the new prose and checks.

## Artifact forging

The **Commission a smith** decision lists eligible artifacts when the player owns an intact pattern. A town smith quotes the native item and variant, price, and delivery time. The order charges only when the player confirms a specific design. **Collect the smith's work** remains visible while an order is pending and becomes available in the original town on its due day. Collection adds one native `EquipmentElement` to the main party inventory. Each artifact can be copied once. The original remains in the Artifacts inventory unless the player sells it separately.

| Artifact quality | Price in denars | Wait in campaign days |
| --- | ---: | ---: |
| Common | 5,000 | 7 |
| Masterwork | 20,000 | 14 |
| Famed | 45,000 | 21 |
| Illustrious | 90,000 | 28 |

Shipped recipes cover swords, body armour and helms, plus overrides for the named axe, bow and lance. The item variant is the best compatible native modifier within the quality cap for its rank. The order keeps its item ID, source instance, town, rank and due time across save/load. There is one open order per campaign.

## Invite companions

In a town, with an open companion slot, **Invite companions** puts three distinct archetypes from a pool of sixteen onto a shortlist. Each has three rolled skills. Profiles include engineers, medics, shield-and-throwing specialists, scouts, stewards, officers and traders. The inquiry shows their native portraits, roles, skills and fees. A new search can be made after 28 campaign days. [CK3's Invite Knights reference](https://ck3db.com/decisions/invite-knights-decision)

All three candidates enter the town as ordinary Bannerlord wanderers using unused native templates. The seven-day **Review the companion shortlist** decision reopens only the candidates still available in the original town. Hiring one closes the shortlist and leaves the others in the normal wanderer pool. Adjourning the inquiry leaves all three available to native systems. If a candidate moves or is already hired, the shortlist respects their new state.

## Implementation notes

- Authored content is in `events/road_encounters.xml`, `events/perfume.xml`, `chains/perfume.xml`, `artifacts/perfumes.xml`, `events/skill_and_culture_dilemmas.xml`, `events/naval_dilemmas.xml`, `decisions/artifact_forge.xml`, `decisions/companion_search.xml` and `companions/archetypes.xml`.
- `loa_artifact_forge` stores the pending order and used artifact instance IDs. `loa_companion_search` stores shortlist hero IDs, expiry and town. Vanilla saves the generated wanderers. Existing saves start with empty lists. The perfume chain uses the existing chain and flag keys.
- Pinned game references checked include `LordConversationsCampaignBehavior.cs`, `CompanionsCampaignBehavior.cs`, `HeroCreator.cs`, `HeroDeveloper.cs`, `Hero.cs`, `MobileParty.cs`, `ItemRoster.cs`, `EquipmentElement.cs`, `ItemModifierGroup.cs`, `DefaultSkills.cs` and `NavalDLC.CharacterDevelopment.NavalSkills`. Base equipment IDs were checked against the installed 1.5.7 item XML.
- The [LOA design artifact](https://claude.ai/artifact/3ovgWHk3h7XPifHwYzPm6k) was inaccessible during earlier work on this chat. The requested behavior and the local [artifact commissions brief](artifact-commissions.md) and [Decisions brief](decisions-and-leveled-traits.md) guided this batch.
- [Human test checklist](road-dilemmas-forging-and-companions-in-game-check.md)
