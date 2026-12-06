# Family, remembrance, and age dilemmas

Phase 5 extends the C15 event pool. The family and age scenes roll on the daily trigger. Memories use Bannerlord's death callback and enter the saved event queue for the next campaign day. Existing illustrations serve as fallback art.

## Family

| Relative | Dilemmas |
|---|---|
| Mother | The Hearth Ledger, The Old Recipe |
| Father | An Unpaid Promise, A Sound Horse |
| Brother | The Second Share, The Second Place |
| Sister | A Place at the Table, The Spare Seal |
| Daughter | A Map in the Margin, A Door Left Open |
| Son | The First Knife, A Name in the Ledger |
| Grandson | Boots by the Door, The Missing Verse |
| Granddaughter | A Box of Seeds, The Blank Page |

The family scenes use the player's living relatives who are free. The records that mods or vanilla use for parents and children determine eligibility in Sandbox and Story Mode. Either shared parent counts for a sibling. A family scene can involve a child, or a household writing on the child's behalf.

## Remembrance and execution

| Death and relationship at the time | Dilemmas |
|---|---|
| Ordinary death, family at +100 | An Empty Place at the Table |
| Ordinary death, non-family at +100 | A Road You Knew Together |
| Execution, close family at any relation | What We Owe the Living, The Witness's Account |
| Execution, non-family at +75 or above | The Last Petition, The Word for It |
| Execution, non-family at −100 | The Toast That Waited, The Invoice You Kept |

Close family includes spouses, parents, siblings, children, grandparents, and grandchildren. Each qualifying death queues one memory. The relationship at the time of death determines the pool. Ordinary death memories cover deaths observed while events are enabled. Execution choices shift a Bannerlord personality trait by one level within its limits, using the game's trait XP thresholds and trait-change notification. Their other consequences still apply at the trait cap.

## Age

| Age | Dilemmas |
|---|---|
| 10–19 | Someone My Age, The First Wager |
| 20–29 | On Your Own Name, A Bed for the Winter |
| 30–39 | Two Appointments, Whose Trick Is That? |
| 40–49 | The Cost of a Good Name, The Old Company Roll |
| 50–59 | The Second Chair, Splinters in the Old Shield |
| 60–69 | An Ear for Weather, A Place by the Fire |
| 70–79 | The Nearest Gate, Tell It with Their Names |
| 80–89 | What the Box Can Hold, One More Muster |

## Game APIs checked in refs/1.5.7

- `Hero.cs` for age, parent, child, spouse, prisoner state, and hero lookup. Read both parents directly because `Hero.Siblings` uses the father's children when a father is present.
- `CampaignEvents.cs` and `KillCharacterAction.cs` for the callback order and the `Executed`, `ExecutionAfterMapEvent`, and `Lost` details. The callback runs when a marked death is applied, before leadership and spouse changes.
- `DefaultDiplomacyModel.cs` for effective relationship and the −100/+100 limits.
- `DefaultTraits.cs`, `TraitLevelingHelper.cs`, `DefaultCharacterDevelopmentModel.cs`, `Campaign.cs`, and `PropertyOwner.cs` for trait bounds, XP, and change notifications.
- `CampaignCheats.cs` and `SandBoxViewCheats.cs` for the human test commands.

Existing `loa_events` queue lines store the victim scope and the player hero who receives the memory. No save IDs were added. Queued memories wait for the events switch and a safe map state. Succession clears memories still addressed to the previous player character.

## In-game check

1. In Sandbox run `loa.fire_event loa:family_the_second_share` on a character with no brother. Expect a missing scope. Repeat after a mod adds a brother using the game's family links. Verify his name in the dialogue and the relation outcome. Repeat for a maternal half-sibling if available.
2. With cheats enabled, use `campaign.show_relation <hero>` and `campaign.add_hero_relation <hero> | <amount>` to prepare an eligible family member or non-relative at +100. Use `campaign.kill_hero <hero>` on a valid target outside a settlement in a disposable save. Inspect the queue with `loa.events`, save and load, then let one campaign day pass. Check that the right memory names the victim.
3. Use Bannerlord's prisoner execution on disposable saves with a non-relative at +75 and at −100. Check the distinct memory pools and use `loa.traits` before and after the choice to confirm the one-level shift. Try a close relative or observe an NPC execute one. Check that a neutral non-relative's execution queues nothing.
4. Preview execution dialogue and trait effects with `loa.fire_event loa:execution_the_toast_that_waited deceased=<hero_id>`. Preview an age scene with `loa.fire_event loa:age_the_second_chair`. That command bypasses eligibility. Use `campaign.add_player_age <years>` to cross a decade boundary in a disposable save and verify the corresponding daily scenes during normal play.
5. Disable random events while a memory is queued. After one day, confirm it stays queued. Re-enable events and let the map clear. Verify the memory opens once.
