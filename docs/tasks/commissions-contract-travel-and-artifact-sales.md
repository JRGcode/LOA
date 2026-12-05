# Commission requests, contract travel and artifact sales

The latest brief updates the existing artifact commission, contract, event and party-spawner systems. The linked design artifact was inaccessible. The local C07, C10 and artifact commission implementation notes describe the systems this work extends.

- Persist commission requests for one campaign week. Add a request source for conversations with tavern wanderers and include all shipped artifact types.
- Use the Artifact tab's right panel for the commission queue, beneath the existing artifact details.
- Give new contract map markers an entrance animation without restarting settled markers when the board refreshes.
- Scale selected dilemma ambushes to the player's force and configure them through XML.
- Spread intact artifact sale values by rarity and type. Use the same price for towns and commission returns.
- Add longer safe routes to selected contracts and account for the longer trip in the deadline.

## Implementation notes for Claude

Companion and family requests still use the scheduled offer. Talking to a wanderer in a town tavern adds a request for that hero, with at most three requests visible and one funded expedition at a time. Requests expire after `CampaignTime.DaysInWeek`. The Artifacts tab count and right-column cards use the existing art. On funding, a wanderer leaves their current town and returns there through the character-only settlement actions. The expedition temporarily uses the game's Special occupation to keep the wanderer out of the vanilla daily wanderer removal and restores their occupation on return. The new save key holds the request and its original deadline. A funded trip records its optional return town alongside the existing journey state.

The map uses the same badge and hitbox with a short overshoot on its Y coordinate. Entrance progress is retained by town through board refreshes.

The roadside Scouting failure and criminal Roguery failure use the same `spawn_party` effect with `matchPlayer`. The spawner matches the ready party count within the template's bounds and selects the nearest available troop tier. The criminal case prefers a patrol from an enemy town within 70 map units, with bandits as a fallback. The effect leaves war and peace decisions to the campaign.

Intact prices span 250–1,000, 10,000–25,000, 35,000–65,000 and 75,000–150,000 in rarity order. The existing type value selects a point in the band, clamped at 0.75 and 1.5. A broken item sells for half. The quote is shared by the Artifacts tab and expedition handover.

`longRoutes="true"` opts shipped caravan escort, transport, person escort, and their criminal variants into safe land routes. When there are more than four possible destinations, the selection can look beyond the nearest four. The longer search is limited to the next twelve towns by route distance. Transport and person escort still prefer their own faction for short jobs when possible. The accepted deadline and caravan lifetime both use the same extra travel time, up to 14 days. Existing active contracts keep their saved targets and deadlines.

Pinned Bannerlord 1.5.7 sources checked include `CampaignEvents.cs`, `ConversationManager.cs`, `LocationComplex.cs`, `CompanionsCampaignBehavior.cs`, `LeaveSettlementAction.cs`, `EnterSettlementAction.cs`, `TroopRoster.cs`, `MapDistanceModel.cs`, `DefaultMapDistanceModel.cs` and `MobileParty.cs` for the engagement order. [In-game checklist](commissions-contract-travel-and-artifact-sales-in-game-check.md)

## Verification

The Release build reported zero warnings. All 1,225 unit tests and 31 content XML files passed. The DLL, Artifacts prefab, and five updated content files matched the installed LOA module after deployment. The packaging target reported its existing generated-code warning. In-game verification is pending.
