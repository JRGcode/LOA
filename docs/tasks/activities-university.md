# Activities: the university

Roadmap phase: Activities (before the modding release). Design: [Activities](https://claude.ai/artifact/3ovgWHk3h7XPifHwYzPm6k). The design names the hunt and leaves room for more outings; it has no university section yet, so this note records what was built. It works like the hunt, but it is held only in a kingdom's capital, played inside the town, and ends on a study meter with four tiers instead of a roll.

## What changed

- **Capital venue.** `venue="capital"` matches each kingdom's `InitialHomeSettlement` when that is a town, otherwise the nearest town of the kingdom's culture (vanilla Nord's home is a castle). Found from the map at load in `Adapters/CampaignActivities.Capitals()`, never hard-coded. `ActivityGround.IsCapital` and `Fits()` carry it into the filter.
- **Settlement arrival.** `arrive="settlement"` sends the party into the town instead of to a tent site. The town and castle menus get a first option, "Go to {ACTIVITY}", shown only while that run waits for that town (`ActivityService.AwaitsEntryTo`). It moves the party to the gate (or port), leaves the town the way vanilla's Leave option does, then calls `ArriveAtSettlement` and opens the window. The window cannot open inside a town menu, which is why the option leaves first.
- **Pursuit skills.** `<Pursuit skills="Steward Trade">` names the skills a course trains.
- **New effects.** `add_activity_skill_xp value="N"` gives the player N XP in each of the run's pursuit skills. `add_focus_points value="1" [scope]` gives unspent focus points (`IGameWorld.TryAddFocusPoints`, `HeroDeveloper.UnspentFocusPoints`).
- **New hero pick.** `noble_here`: an adult lord or lady of another clan in the town, or whose clan holds it or is seated there (`Clan.HomeSettlement`).
- **Meter tier marks.** On `result="meter"` the activity window draws a numbered diamond under the bar at each outcome's margin (1 for the lowest tier up), grey until the bar reaches it and gold after (`LoaArt/ui/tier_mark_off|on`). Town and castle titles read "{ACTIVITY} in {SETTLEMENT}".
- **Skill-check dilemmas.** Every dilemma option that raises the bar is now a `<Check>` against a skill (Steward, Charm, Athletics, Trade, Roguery, Tactics, Leadership) with university flavour: a win adds 10 to 22, a loss takes 2 to 12. Paying lowers the difficulty but the gold is spent either way. Each dilemma still has an option that costs nothing.
- **Time on the waiting page.** Between dilemmas the window shows the hours to the next one and about how long the term has left (`ActivityService.TimeLeft()`), plus Pause, Play and Fast forward buttons (Space toggles pause). Play and fast forward use the unstoppable time modes, since the held party never moves. Dilemmas come every 12 to 24 hours, so a term is several in-game days even at full speed.
- **Conclusion page.** It lists only what the ending gave, not each dilemma's gains and costs: one XP line per course skill (`IDescribedLines`) and gold with the coin icon. The headline is hidden when it repeats the verdict.
- **Cost.** 25,000 denars, a 60-day cooldown, 10 travel days and 25 site days (the term must fit before the run breaks up). The rewards are unchanged for now and due a bigger payoff.
- **Content.** `activities/university.xml` (4 phases, 3 difficulties, 6 courses, 5 outcomes at 80/60/40/20/fail), `events/university.xml` (course choice, 14 dilemmas, 5 endings), `artifacts/books.xml` (`loa:book`, trinket, not a random find), and the `loa:plan_university` camp decision.

Rewards by tier: highest honours (80+) gives a masterwork book, 1 focus point, 1500 XP in each course skill and double prestige and renown; distinction (60) a common book, 1000 XP and 1.5x; merit (40) 700 XP and the base reward; a pass (20) 400 XP; a fail 150 XP.

No new save ids: `ActivityRun.Site` already existed and is now set on entry.

Game code checked (refs/1.5.7): `Kingdom.InitialHomeSettlement`, `Clan.HomeSettlement`, `Settlement.GatePosition`/`PortPosition`, `MobileParty.SetMoveGoToSettlement`, `PlayerTownVisitCampaignBehavior` (the leave consequence), `CampaignGameStarter.AddGameMenuOption`, `HeroDeveloper.UnspentFocusPoints`.

## Art still needed

Events use scene pictures through `fallbackArt` until their own exist at `LOA/LoaArt/event/university_*`. The decision wants `LOA/LoaArt/decision/plan_university`, and the book uses the reliquary picture until `artifact/book` is drawn.

## Not done

- Courses are not tied to culture; every capital offers the same six.
- Only the player gains the course XP; a companion who attends gets XP only through the tutor dilemma.

## In-game check (human tester)

1. Start or load a campaign with LOA. Have at least 25,000 denars (`campaign.add_gold_to_hero 30000`).
2. Open the camp's Activities decisions. **Expect** "Enrol at a University". Choose it (or run `loa.plan_activity loa:university`; `loa.reset_activity_cooldown loa:university` repeats it). **Expect** the planning map to show only kingdom capitals (Pravend, Sargot, Lageta and so on, plus the nearest Nord town).
3. Pick one. **Expect** 25,000 denars to be paid, and the party to set off into that town, not to a tent.
4. Arrive. **Expect** the town menu's first option to read "Go to The University". Choose it. **Expect** the party outside the gate and the activity window open, titled "The University in <town>", with diamonds numbered 1 to 4 under the bar at 20, 40, 60 and 80%, grey at first.
5. Pick a course. Play through the dilemmas. **Expect** people from the town in some (a local lord or lady, a notable, a wanderer you can recruit, one of your companions), and each option that raises the bar to be a skill check: its tooltip shows the skill and chance, and a loss takes a little off. **Expect** each diamond to turn gold as the bar passes it.
6. Between dilemmas, **expect** a line such as "Next dilemma in 14 hours, about 6 days left" and Pause, Play and Fast forward buttons with the active one underlined. Press Pause (or Space) and **expect** time to stop; press Fast forward and **expect** the clock to race and the next dilemma to come sooner in real time.
7. At the end, **expect** the ending to match the bar: 80%+ gives a masterwork book (trinket), a focus point and XP in the course's skills, and lower tiers give less. **Expect** the conclusion page to list each reward once: one XP line per course skill, gold with a coin icon, and no lines from earlier dilemmas, with the tier name shown once. Check the book in the camp's artifacts and the focus point on the character screen.
8. Save while the window is up, reload, and **expect** the run to resume. Ride away mid-run and **expect** it to end cleanly.
9. Turn Activities off in Mod Options and **expect** the decision and the town option to disappear.
