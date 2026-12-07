# Road contracts, town nights, companions and pets

## In-game checks

Enter the town you want to use as the posting town before running a contract command.

1. Open a Peasant Leader trait at each rank. Its tooltip should show the recruit damage reduction.
2. Run `loa.spawn_contract loa:escort_person 1` and choose to refuse cover when prompted. Leave the posting town and let the riders catch up. Save and reload during pursuit. Surrender should fail the contract and remove the traveller and hunters. On a second run, choose combat, win, and reach the destination with the traveller to collect the reward.
3. Wait overnight in a town and check that town-night dilemmas only appear there at night. Use `loa.fire_event` with `loa:night_mugging`, `loa:night_tavern_company`, and `loa:night_guard_questions` to check the individual scenes and skill odds.
4. Open Invite Companions in a town with an open companion slot. Check that the three candidates stand side by side and hovering each model shows their skills and fee. Leave and reopen the shortlist, then hire one. Check that the window returns focus to camp and that the fee is charged once.
5. Run `loa.spawn_contract loa:stop_village_raid 1`. Check the raid state and tracked party. Win before the deadline and check that the village returns to normal. Repeat and lose or wait out the deadline to check for the looted state. Cancel via the system switch and check that the village is restored.
6. In town, adopt a cat with a suggested name and a dog with a custom name on separate saves. Save and reload. Use Pet Cat or Pet Dog while injured and check the health, morale and seven-day cooldown. Fire `loa:pet_cat_trinket` and `loa:pet_cat_bird` to check the common artifact and morale results. Fire `loa:pet_dog_runs_off` to test search, waiting and departure.
7. Run `loa.spawn_contract loa:scholar_cultural_tour 1`. Check the quest marker and journal for three towns with different cultures. Bargain successfully at one stop and pay full price at another. Save and reload after each stop. Return after collecting all three and check the artifact rarity on an ordinary and an exceptional completion. Try tier three to check the longer route.

The Bannerlord 1.5.7 references checked for this work include `CampaignEvents.cs`, `CampaignTime.cs`, `Hero.cs`, `MapEvent.cs`, `MapEventSide.cs`, `QuestBase.cs`, `Settlement.cs`, `Village.cs`, `ChangeVillageStateAction.cs`, `IncreaseSettlementHealthAction.cs`, `CharacterTableauWidget.cs`, `EditableTextWidget.cs`, `HintViewModel.cs`, and `ScreenManager.cs`.

## Dilemma art

All five images were created with the built-in image generator and packaged as 760 Ã— 760 RGBA PNGs in `src/LOA.Core/_Module/LoaArt/event`. Each prompt requested an original square painterly game illustration in muted amber and slate, full bleed, without text, a frame or modern objects.

| Asset | Prompt subject |
| --- | --- |
| `town_night.png` | Moonlit medieval market alley, an alert town watchman with lantern and shadowed figures near an inn, quiet tension |
| `pets.png` | Small scruffy brown dog and gray tabby cat sitting by a medieval inn doorstep in warm hearth light |
| `traveller_bounty.png` | Armed medieval bounty hunters in travel-worn cloaks blocking a wooded road beside a stone mile marker |
| `village_raid.png` | Bandits at a farming village with a smoking thatched roof and villagers retreating over a bridge |
| `scholar_tour.png` | Medieval scholar beside a travel map, ink, and cultural keepsakes in candlelight |
