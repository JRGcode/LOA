# Decisions and leveled traits

The Decisions tab will show compact Major and Minor lists with a separate detail panel. Existing decisions, including succession and cultural restorations, keep their IDs and gameplay. The Camp Traits tab will show the current captain's progress and current and next bonuses.

The referenced Wiki pages were inaccessible during planning. The [CK3 Database decision index](https://ck3db.com/decisions) and its [Hunter trait entry](https://ck3db.com/traits/lifestyle_hunter) document the reference mechanics. The [LOA design artifact](https://claude.ai/artifact/3ovgWHk3h7XPifHwYzPm6k) was also inaccessible. Local starting points are [C23](C23-traits.md) and [Claude's succession and restoration brief](testing-notes-batch-6.md).

## Trait-linked decisions

| LOA decision | Inspiration | Proposed play |
| --- | --- | --- |
| Practice at Arms (minor) | [Train for a Tournament](https://ck3db.com/decisions/train-for-a-tournament) | 600 denars, 21-day cooldown. One Handed check for 12 Arms Veteran XP, or rank I opens a coaching route for 8 XP. |
| Survey the Old Roads (minor) | [Create Travel Itinerary](https://ck3db.com/decisions/create-travel-itinerary) | 2 provisions, 21-day cooldown. Scouting check for 12 Roadwise XP, or rank I opens a route that grants 8 XP and temporary travel speed. |
| Settle a Market Dispute (minor) | [Local Arbitration](https://ck3db.com/decisions/local-arbitration) | In a town, 21-day cooldown. Charm check for 12 Silver Tongue XP, or rank I opens a bargain for 8 XP and Prestige. |
| Lead the Vanguard (major) | [Master the Art of Command](https://ck3db.com/decisions/master-the-art-of-command) | Arms Veteran II, clan tier 3, 20 healthy troops, 3,000 denars and 100 Prestige, 90-day cooldown. Choose a 21-day captain or infantry bonus. Rank III adds a casualties-reduction option. |
| Publish the Company Chronicle (major) | [The Travels of…](https://ck3db.com/decisions/seasoned-visitor-decision) | Once, Roadwise II, clan tier 3, 10,000 denars and 300 Prestige. Permanent field guide or contract Prestige bonus. Rank III adds a combined option. |
| Convene the Patron Council (major) | [Found Salon](https://ck3db.com/decisions/found-salon) | Once, Silver Tongue II, clan tier 3, in a town, 8,000 denars and 250 Prestige. Permanent contract pay or Prestige bonus. Rank III adds a smaller bonus to both. |

The three minor decisions have a guaranteed character branch at rank I. Each major decision offers two baseline outcomes and an additional rank III outcome. Options describe their consequences in the existing dilemma tooltip. The three minor checks award XP on success. Ordinary dilemmas and contract successes can advance traits independently.

## Other decision adaptations

- **Forage Beyond Camp** grants 6 provisions when outside a settlement with fewer than 10 provisions and at least five healthy troops, every 14 days. [Gather Provisions](https://ck3db.com/decisions/gather-provisions)
- **Sponsor a Company Salon** grants one companion slot and +8% contract Prestige as a clan-tier-4 investment. [Found Salon](https://ck3db.com/decisions/found-salon)
- **Offer the Dispossessed a Banner** expands roster capacity by two and reduces refill costs by 8%, with 8% more provisions use. Requires Bands, clan tier 3 and Roguery 100. [Levy the Outcasts](https://ck3db.com/decisions/levy-the-outcasts)
- **Commission a Company Ballad** trades 2,200 denars for 55 Prestige in a town. [Commission Epic](https://ck3db.com/decisions/commission-epic)
- **Hire a Local Guide** trades 900 denars for +4% campaign movement speed for seven days. [Recruit Terrain Specialist](https://ck3db.com/decisions/recruit-terrain-specialist)

## Trait progression

| Trait | Matching contract success | Rank I · 30 XP | Rank II · 90 XP | Rank III · 180 XP |
| --- | --- | --- | --- | --- |
| Arms Veteran | Combat, hideout, war | +4 personal hit points | +8 | +12 |
| Roadwise | Caravan escorts, transport, escort person | +1% party speed | +2% | +3% |
| Silver Tongue | Goods deliveries and missives | +3% contract pay | +6% | +9% |

Every four qualifying completions award 30 XP and reset that trait's milestone counter. Counts start with this update. Each rank replaces the previous rank's modifier. A Washed-Out Ford, A Challenge in the Ring and A Tale by the Fire offer 8 XP on their relevant success paths. Gold paid by existing accepted contracts stays at its quoted rate.

## Implementation and compatibility

- Decisions use a scrollable list with collapsible Major and Minor groups. Locked decisions remain inspectable. The detail panel uses checkbox sprites and dims unmet requirements. Gold, Prestige, and provisions are displayed with resource icons. Recruitment effects use the band's authored name or the live troop's localized name.
- Traits and Company Purpose use the compact list and detail layout. Traits show stars up to the track's maximum rank, and Company Purpose marks the current choice. The existing confirmation dialog still applies the change.
- Decisions accept `major="true"`. Existing succession, culture restorations and legacy decision IDs are retained and labeled major. `ShowIf` controls visibility. `ValidIf` and cooldowns control eligibility. Cost is derived from negative gold, Prestige and provision effects.
- `LoaServices` exposes the same data to scripts, the camp screen and the modifier service. The new `loa_leveled_traits` key stores XP and milestone counts by hero ID. Existing saves start with empty tracks. Heirs keep their own progress and the camp's decisions and permanent rewards. The Trait bonuses switch pauses XP, rank gates and leveled modifiers.
- Bannerlord 1.5.7 references checked in `CampaignEvents.cs`, `ChangePlayerCharacterAction.cs` and `RichTextWidget.cs`, plus the existing `CampaignWorld` adapter and combat, contract and movement modifier consumers. Succession refresh runs after the main hero changes. No Harmony patch or new saveable type was required.
- [Human test checklist](decisions-and-leveled-traits-in-game-check.md) and [dilemma authoring examples](../modding-guide.md#43-leveled-traits-in-dilemmas).

## Camp sidebar artwork

The existing armillary icon and the heir and Khuzait restoration illustrations were present in the workspace and missing from the installed module. The two updated menu icons were generated with the built-in ImageGen tool and rasterized to transparent 64 × 64 PNGs for the existing 56 × 56 sidebar slot.

- [Decisions icon](../../src/LOA.Core/_Module/LoaArt/ui/tab_decisions.png). Prompt used a large ivory quill and folded decree sealed with red wax, centered in a dark bronze octagonal medallion. Realistic hand-painted oil texture, warm brass rim, bold shapes legible at 56 px, transparent outside the medallion, front-on, no extra objects, lettering or glow.
- [Stories icon](../../src/LOA.Core/_Module/LoaArt/ui/tab_stories.png). Prompt used a large open leather camp journal with broad amber pages and a teal ribbon, centered in a dark bronze octagonal medallion. Realistic hand-painted oil texture, warm brass rim, bold shapes legible at 56 px, transparent outside the medallion, front-on, no extra objects, lettering or glow.
