# U01: the camp and bands screen (task notes)

## Goal

X opens a camp screen in the style of CK3's holding view. The camp is drawn as a scene: the Command tent in the middle, with building slots around it. Each building has its own art, plus a second picture shown while it is being built. Clicking a building or a slot opens a detail panel with its tiers, its effects now and at the next tier, the cost and time, and a Build or Upgrade button. Side tabs switch to the Bands and Purpose screens.

## Design

- Roadmap → UI polish, done early at the user's request. The roadmap resumes at C12 Artifacts.
- Camp upgrades and company purpose. The user decided these points after the design was written:
  - The central tent caps how many building slots the camp has. A building in a slot can be raised to its top tier at any time.
  - The tabs are Camp, Bands and Purpose.
  - The art is simple drawn PNG placeholders, listed in `docs/art-needed.md`.
  - X opens the screen wherever the map is showing. An action that can't be taken now is greyed out, with a hint saying why.
- A design doc comment records the slots rule and the layout.

## Game code checked (refs/1.5.7)

- `SandBox.GauntletUI.Map.GauntletMarriageOfferPopupView`: a window over the map, built as a `MapView` with its own layer, input restrictions and stopped time.
- `SandBox.View.Map.MapScreen`: `AddMapView<T>`, `GetMapView<T>`, `RemoveMapView`, `SceneLayer`, `Layers` and `IsInMenu`. Vanilla reads map keys from `SceneLayer.Input` even while a menu is open.
- `TaleWorlds.GauntletUI.ScreenLayer.IsFocusedOnInput`, so an X typed into a text box is ignored.
- Loading a PNG at run time: `TaleWorlds.Engine.Texture.CreateFromMemory`, `TaleWorlds.Engine.GauntletUI.EngineTexture` and `TaleWorlds.TwoDimension.Texture`.
- `TaleWorlds.GauntletUI.TextureProvider` and `TextureProviderFactory`, which finds providers by type name across the loaded assemblies. Also `TaleWorlds.GauntletUI.BaseTypes.TextureWidget.SetTextureProviderProperty`.
- `TaleWorlds.ModuleManager.ModuleHelper.GetModuleInfo`, for a module's folder.
- `GridWidget`, `ListPanel`, `ScrollablePanel`, `HintViewModel` and `CharacterImageIdentifierVM`, as before.

## As built

- **Slots.**
  - A new stat, `camp_slots`. `CampService` reads the camp's slot count from the modifier service, so the tooltip names the Command tent as the source.
  - A camp starts with 1 slot. The Command tent (`central="true"`) takes no slot. Its tiers give camp_slots of 1, 2 and 3, for 2, 3 and 4 slots in all. Four slots for six buildings, so the player has to choose (the user's call after the second in-game test).
  - Starting a new building when every slot is full fails with "No free building slot". Slots never block raising a building that already has one.
  - A camp with no central building, such as one where a pack removes it, has no limit.
  - Old saves with more buildings than slots keep them all.
- **Art.**
  - `<Upgrade art="LOA/LoaArt/camp/war_chest">` names a PNG: the module id, then a path inside that module, without ".png". While a tier is under way, `_building` is added to the path.
  - `UI/Camp/LoaArt.cs` holds three classes:
    - `LoaArtCache` loads each file once and logs a missing file once.
    - `LoaArtTextureProvider` hands the texture to Gauntlet.
    - `LoaArtWidget` is used in the prefab as `<LoaArtWidget ImagePath="@Art" />`.
- **Layout.** `Systems/Camp/CampScene.cs` uses no game types, so unit tests can reach it. It sets:
  - the 1100 x 680 scene, the tent's place and six slot centres;
  - what each slot shows: buildings first, then free slots, then locked slots, each with the tent tier that opens it.
  - More than six slots is logged, and the extra slots aren't drawn.
- **View models.** `UI/Camp/CampScreenVM.cs` holds:
  - the screen, its tabs and its header;
  - `CampBuildingVM`, `CampSlotVM`, `CampTierVM` and `CampOptionVM`;
  - `CampDetailVM`, with panels for a building, a free slot and a locked slot;
  - the band, recruit and purpose rows.
  - Every action goes through `Act`, which refuses while the screen is blocked and then rebuilds the screen.
- **Prefab.** `_Module/GUI/Prefabs/LoaCampScreen.xml` is a 1760 x 900 window. Every size in it is fixed. It holds:
  - the header plate, gold, slots and a blocked line;
  - three side tabs;
  - the camp scene and its detail panel;
  - the Bands tab, with bands on the left and recruits on the right;
  - the Purpose tab, with purpose cards in a 3-column grid.
- **X key.**
  - `Integration/CampHotkey.cs` opens the screen from the map, or from any map menu such as a town or village.
  - `CampScreenView.WhyBlocked()` greys out the actions while another menu is open. The camp menu itself doesn't count.
- **Placeholders.** `tools/art/draw_placeholders.py` draws every PNG.

- **Band growth (unit cap).** Added after the first in-game test, at the user's request.
  - The unit cap is how many times its base size a band can grow to. A band of 10 horsemen under a unit cap of 10 can grow to 100.
  - A new stat, `band_unit_cap`: a base of 2 (`BandService.BaseUnitCap`), plus +2, +4 and +8 from Barracks tents levels 1 to 3, so at most 10. The Grow hint names each source.
  - **Grow** charges a fee and raises the band's full size by its base size. No men join: the new places are filled with the normal refill, for gold or provisions.
  - The fee is half the recruit price for each man of the band's full size now, × the company factor, then a new `band_grow_cost` stat. So each step costs more than the last. Growing also raises the company factor, as the full size counts toward it.
  - Growing works wherever refilling does: on the camp screen's Bands tab and with `loa.grow_band <number>`. The old camp side menu has no Grow option yet.
- **Fixes after the first in-game test.**
  - Every building showed the same picture. Each loaded texture now gets its own name, as vanilla's `AvatarThumbnailCache` does: the renderer keys materials by name.
  - The Command tent took no clicks. The full-size slot layer was drawn over it, so the tent now comes after the slots in the prefab.
  - The Purpose tab was empty. The grid needed `LayoutImp="GridLayout"`.
- **Changes after the second in-game test.**
  - **The backdrop drew blue.** The engine's `Texture.CreateFromMemory` draws 24-bit RGB PNGs with red and blue swapped; 32-bit PNGs draw right. The new backdrop was 24-bit. `UI/Camp/PngRgba.cs` (plain .NET, no game types) now turns any 8-bit 24-bit PNG into 32-bit RGBA before loading, and logs that it did. Other PNGs load as they are.
  - **Four slots at most** (see Slots above).
  - **One panel behind the scene and the detail.** Both now sit on the map bar's own fill (`MapBar\mapbar_left_canvas`, the panel behind the health and gold), inside vanilla's gold `Frame1.Border` trim, as the barter screen uses. A thin gold line splits the scene from the detail. The ui_mapbar sprites are loaded whenever the map is up, and the screen only opens from the map.
  - **The building panel's layout.** The picture is bigger (240 x 174) at the top left, with the level, the tier diamonds and any build under way beside it. The description goes under the picture, then the effects now and at the next level, stacked with no gap. The cost, days and button sit on one row at the bottom. The level line no longer repeats the name: it reads "Not built" or "Level 2 of 3".
- **Changes after the third in-game test.**
  - **The window is vanilla's default panel.** The window uses `Frame1Brush` (Native `Main.xml`: `Frame1_canvas` inside the stone `Frame1_frame`), as 25 vanilla screens do. The stretched map bar sprite behind the scene and the detail is gone; they sit on a dark shade over the window's panel, still inside the gold `Frame1.Border` trim.
  - **Building names float over the art.** The black boxes behind the name plates are gone. The name and level sit beside the label icon in outlined, glowing text, from LOA's first brush file, `_Module/GUI/Brushes/LoaCamp.xml` (the game loads every module's `GUI/Brushes`).
  - **The detail picture sits inside its frame.** It is drawn 212 x 154 on a dark backing inside the 240 x 174 frame, so it can't spill past the frame's edge.
  - **The Purpose tab was still empty.** The `GridWidget` drew nothing: it sets its layout in code. The purposes are now rows in a scrolling list, as the band lists are, each with its name, what it gives and a Choose button.
  - **The Bands tab says less.** The header reads "Your bands 2/3"; the capacity's sources and the company factor moved into its hint. Above the list: the provisions in store with vanilla's food icon on the left (its hint has the days left and what uses them), and **Refill all** with its price on the right. Band names lose their "#1".
  - **A band row**, after the user's mock-up: up and down arrows left of the portrait grow or shrink the band by one base size (the **Grow by X men** button is gone; the fee and cap are in the up arrow's hint). The portrait shows the size level against the unit cap, such as "1/2", with the full size line in its hint. The name and strength, then a scroll box of the bonuses that bear on bands, each with its icon, value and stat, green if it helps and red if it hurts, its source in the hint. On the right, **Disband**, with **Refill** and its price under it, and the provisions refill beside that.
  - **Shrinking a band** (`BandService.Shrink`) takes one base size off its full size, never below the base size. Men above the new size leave the party, but men outside any band stay, and a short later band of the same troop keeps the men it can take. The growth fee is not paid back. `CampMenu.ShrinkBand` runs it and says how many men left.
  - **The bonus list** (`BandBonuses.For`) is every modifier on the band unit cap, refill prices, growth fees, daily healing and battle deaths, from the modifier service, so it matches the tooltips. There are no per-troop-type stats (such as a troop's hit points) yet, so every band shows the same company-wide list.
  - **The company can be renamed.** A **Rename** button beside the title opens vanilla's text box, as the clan screen's rename does. The name is checked (`CompanyName`: trimmed, 1 to 40 letters, no braces or angle brackets) and set as the main party's custom name (`PartyBase.SetCustomName`), which the game saves and shows on the map. The title then shows the name alone.

## Changes after the fourth in-game test

- **Clicking a level shows its bonus.** The tier diamonds in the detail panel are buttons. Clicking one shows that level's bonuses under a header that says which it is: "Level 2 (built)", "At level 2" (the next one) or "At level 3 (after level 2)". The level on show is underlined in gold. The current level is the filled diamond and stays under "Now", so it isn't repeated. The cost and **Build** are always for the next level. Choosing another building goes back to its next level (`CampMath.ViewedTier`).
- **Purpose cards.** Each purpose is a card 168 high: a 120 x 120 icon on the left, the name and description, a divider, then a **Bonus** column (one line per bonus, green; every purpose now has bonuses of its own) beside a **Favours** column (the contracts it favours). **Choose** is on the right, and the current purpose has a gold frame. Purposes take an `art=` attribute (schema and parser, shared with buildings as `ReadArt`), and a missing icon falls back to `LoaArt/purpose/default`. LOA's six purposes have placeholder medallions.
- **Prompt to choose a purpose.** `Integration/PurposePrompt` asks once per loaded game, 3 seconds after the open map first shows with nothing over it, while the camp applies and no purpose is chosen. **Choose now** opens the camp screen on its Purpose tab (`CampScreenView.TryOpen(showPurpose: true)`); **Later** waits for the next load. It is vanilla's inquiry popup (`InformationManager.ShowInquiry`), not a map notice, because map notices are written into the save (`CampaignInformationManager._mapNotices`, refs/1.5.7) and this needs nothing saved. `loa.purpose_prompt` shows it now.
- **Placeholder art script.** `tools/art/draw_placeholders.py` takes groups (`camp`, `ui`, `purpose`) and only writes missing files unless given `--force`, so painted art is safe.
- **Design.** Building attachments and officer posts with aptitude were drafted in the design doc (Troops and rewards → Camp), then built as drafted. See the next section.

## Attachments and officers (after the fourth in-game test)

Built as the design doc drafts them (Troops and rewards → Camp → Attachments, Camp officers).

- **Attachments.**
  - Each building can carry one-level add-ons, written as `<Attachment>` inside its `<Upgrade>` (`gold`, `days`, `name`, `description`, `art`, and optionally `purpose=` and `officer=`). LOA ships 11, two or three per building.
  - A building holds as many attachments as its tier. The central tent holds none.
  - An attachment is built through the camp's one build queue, so it waits for a tier build and the other way round. It is paid up front and cancelled for a full refund, as a tier is.
  - **Take down** removes a built one for half its price back and frees its slot.
  - An attachment with `purpose=` can only be started under that purpose. Under another purpose it stays built but idle: its bonus stops, and it shows dimmed.
  - Its bonus goes through the modifier service as `loa_camp:attachment:<id>`, under the attachment's name.
- **Officer posts.**
  - `<Officer>` in camp.xml: `skill`, an optional `second_skill`, `traits` (a `-` in front counts a trait against), and `<Modifier stat min max [kind]>`. LOA ships 8 posts.
  - A post is opened by an attachment that names it (`officer=`), by a building reaching a tier (`upgrade=` with `tier=`, as the chronicler is by the command tent's tier 2), or is always open when nothing opens it.
  - **Aptitude** (`OfficerAptitude`), 0 to 100:
    - the main skill / 5, up to 60;
    - the second skill / 10, up to 20;
    - 5 points for each trait level, from -20 to 20.

    It is shown in five steps: Terrible below 20, then Poor, Average, Good, and Excellent from 80.
  - The bonus runs in a straight line from `min` at aptitude 0 to `max` at 100. It shows in tooltips as "Paymaster: Ulric" (source `loa_camp:officer:<id>`).
  - One hero holds one post. Appointing them elsewhere empties their old post, and appointing someone new replaces the holder.
  - Each hour, a hero who has left the party, been captured or died leaves their post, with a message.
  - Taking down a post's last opener empties it. A post whose attachment is idle under the wrong purpose keeps its holder, but gives no bonus and can't be refilled until the purpose comes back.
  - Heroes are read through `IPartyHeroes` (game side: `Adapters/CampaignPartyHeroes`): the main party's heroes other than the player, not prisoners. Skills come from `Hero.GetSkillValue` and traits from `Hero.GetTraitLevel` (`DefaultSkills` and `DefaultTraits`, refs/1.5.7).
- **New stats and the models that read them.**
  - `ransom_value` is read by `LoaRansomValueModel` (wraps the registered `RansomValueCalculationModel`). It applies to prisoners the player sells.
  - `troop_battle_xp` is read by `LoaCombatXpModel` (wraps `CombatXpModel.GetXpFromHit`). It applies to troops in the main party only, not heroes.
  - `party_morale` is a flat line in `LoaPartyMoraleModel`.
  - `contract_prestige` raises the Prestige a contract pays, and `contract_gold` its pay.
  - Each kind of contract also has its own pay and Prestige stat, added on top of the general one: `contract_gold_beat_parties`, `_deliver`, `_escort`, `_missive` and the same four for `contract_prestige_`. `ContractService` reads both (`StatKeys.ContractGoldOf` and `ContractPrestigeOf`).
  - Scholars, Legitimists and Brigands no longer wait on later contracts. Scholars give +10% troop battle XP and +15% party healing; Legitimists +10% Prestige gain and +20% missive pay; Brigands +20% delivery pay and +15% ransom value.
  - `provisions_price` lowers the town price of provisions (`ProvisionRules.TownPrice`, which never goes below 2).
  - The physician uses the existing `battle_deaths`, and the huntsman uses `provisions_terrain_cost`.
- **The screen.**
  - **The Camp tab.** The level view shows one level at a time: the level built now, or the level whose diamond was clicked ("Level 2 (next)", "Level 3 (after level 2)"). `CampMath.ViewedTier` picks it, and falls back to the built level (at least 1).
  - Under the description is one attachment place per level. A built or building attachment shows its icon (red wash when idle, gold bar while under way, gold line when on show). An open place shows a gold "+", and a place a later level opens shows a lock. Clicking a built one shows its picture, status, description, effects, the purpose it needs and the post it opens, with **Take down** or **Stop building**. Clicking it again goes back to the level view.
  - Clicking "+" or a lock opens the attachment picker (`CampAttachmentOptionVM` rows): a 520-wide panel that slides out from under the detail panel's left edge, over the right of the scene (`LoaSlideWidget`, which eases its X offset each frame). Each card shows the icon, name, cost and days, what it gives, any purpose or post, and **Build**, or "Built", "Built, idle" or "Under way". Build starts it at once and closes the picker. The X, clicking the place again, or choosing anything else closes it.
  - The level and attachment views take no clicks themselves (`DoNotAcceptEvents`). Before, they covered the level diamonds and the attachment places, which is why those couldn't be clicked.
  - Small boxes (buildings, attachment places, picker cards, officer rows, purpose cards) use a square `WhiteFrame_9` line. The big panels and the picture frame keep `frame_9` with an 18-pixel extend, so its line sits on the box's edge.
  - **The Officers tab** (fourth side tab) lists every post with its icon, holder and bonus, or why it is closed. Clicking a post opens it on the right, with:
    - its description, its range at aptitude 0 to 100, and what aptitude is made of;
    - **Dismiss** for the holder;
    - the heroes in the party, best aptitude first, each with a portrait, their aptitude and step, the bonus they would give, the post they hold now, and **Appoint**.

    Hovering over a hero shows how their aptitude adds up.
- **Placeholder art.** `attachment/` (11 tiles and a default, 96 x 96), `officer/` (8 medallions and a default, 96 x 96) and `ui/tab_officers.png`, from `tools/art/draw_placeholders.py attachment officer ui`. A missing file falls back to the default.

## Switch and command

- Mod Options → Life of Adventure → Bands → **Camp officers** (on by default). Off stops every officer bonus; who holds each post is kept for when it is switched back on. Attachments follow the camp's own switch.
- `loa.officers` lists every post: open or closed, its holder and aptitude, and who could hold it.
- `loa.assign_officer <post> <hero id or name>` and `loa.remove_officer <post>`.
- `loa.build_attachment <id>` starts building one, paying as the screen does. `loa.take_down_attachment <id>` takes one down for half its price. `loa.set_attachment <id> [0|1]` builds or removes one for free.
- `loa.camp_state` now lists the attachments built (and which are idle) and the officers.
- Mod Options → Life of Adventure → Bands → **Camp screen** (on by default). With it off:
  - X opens the camp menu, as before.
  - The menu option is hidden.
  - `loa.camp_screen` refuses.
- `loa.camp_screen` opens the screen.
- `loa.purpose_prompt` shows the prompt to choose a purpose, and says whether it would come up by itself.
- `loa.grow_band <number>` grows a band. `loa.bands` now shows the unit cap and each band's base and max size.

## Save ids

- After the fourth test, three new `CampBehavior` keys, recorded in `State/SaveIds.md`:
  - `loa_camp_attachments`;
  - `loa_camp_build_attachment`;
  - `loa_camp_officers`.

  Saves from before load with no attachments, no attachment build and no officers. No id was changed or reused.
- None new after the fourth in-game test: the purpose prompt keeps its "asked" flag in memory only.
- None new after the third in-game test: the company name is the party's custom name, which the game saves (`PartyBase.CustomName`, its own save id 216).
- `SavedBand` field 7, `_baseSize`: the band's size when it was made, one step of growth. Saves from before U01 load it as 0, which means the full size, so old bands start at level 1. Recorded in `State/SaveIds.md`. No other id changed.
- Slots are worked out from tiers already saved.

## Tests

All 635 tests pass. Added for attachments and officers:

- **`CampOfficerTests` (28 tests):**
  - aptitude parts, caps, reversed traits and steps;
  - how a post's bonus scales;
  - attachment slots by tier, the build queue, a 0-day attachment and gold, the take-down refund, and purpose locks and idling;
  - posts opened by nothing, by an attachment or by a tier, and emptied when the opener is taken down or kept while it idles;
  - the bonus's source name, one post per hero, unknown and away heroes, dismissing, the candidate order, heroes who leave, and the Officers switch;
  - saving, old saves, and bad saved entries.
- **`CampOfficerDefinitionTests` (6 tests):** attachments and officers loading, their errors and warnings.
- **`ProvisionTownPriceTests` (2 tests):** the price floor and the `provisions_price` modifier.
- **`ShippedCampTests`:** LOA's 11 attachments and 8 posts load, every one has its art file, every purpose and post they name exists, and every post has something to open it.

Added before that, after the fourth test: `CampStateTests.TheDetailPanelShowsTheClickedLevel` (7 cases) and `TheCompanyIsAskedForAPurposeOnlyWhenItHasNone` (3 cases); `CampDefinitionTests.APurposesIconIsReadAndABadPathIsDroppedWithAWarning`. The new ones before that:

- **`CampSlotTests` (7 tests):**
  - the central building;
  - the first slot;
  - raising a building already in a slot;
  - the slots the tent gives;
  - a camp with no central building;
  - old saves over the limit;
  - the tooltip source.
- **`CampSceneTests` (8 tests):**
  - the slot order and the tier that unlocks each slot;
  - the most slots a camp can have;
  - where each slot is placed;
  - buildings not yet in a slot;
  - the `_building` art;
  - a camp with no central building;
  - more slots than the scene holds.
- **`BandGrowthTests` (10 tests):**
  - the unit cap, its base and its floor of 1;
  - a band of 10 under a cap of 10 grows to 100 and no further;
  - the fee, and the refill that fills the new places;
  - each step costs more, and the company factor counts the grown band;
  - not enough gold, `band_grow_cost` modifiers, and an unknown band;
  - a grown band through a save, a band from an old save, and SavedBand's seven field ids.
- **`PngRgbaTests` (5 tests):** a 24-bit PNG (each row with a different filter) becomes RGBA with the same pixels; an RGBA PNG and bad data come back unchanged; every shipped camp PNG reaches the engine as RGBA with its colours unchanged.
- **`CampSceneTests`** adds one: the shipped camp has at most 4 slots, fewer than its buildings.
- **`BandShrinkTests` (14 tests):** a band at its base size can't shrink; shrinking 30 to 20 sends 10 men away and costs nothing; a short band sends no one away; men outside any band stay; a short later band of the same troop keeps the men it can take; a missing band fails; the bonus list's order, values, icons and good or bad; an empty list; company names trimmed and checked.
- **`CampScreenPrefabTests` (5 tests):**
  - every prefab binding names a real member of the view model in scope;
  - every DataSource scope is known;
  - every `Loa.*` brush the prefab names is in `LoaCamp.xml`;
  - no widget binds both IsHidden and IsVisible (they are one property, so one binding would be lost);
  - every text has a `{=loa_` id.

The build has 0 warnings and the XML check finds 0 errors. The screen itself can only be checked in game. Its in-game check doc was removed at the 1.0.0 release.

## Differences and follow-ups

- The design says a band keeps a fixed full size. Growth changes that: a design doc comment records it.
- Not included: a Grow option in the old camp side menu, used when the camp screen is switched off.
- Not included: tearing a building down to free its slot. Worth adding if slots feel tight.
- The biggest in-game risk is whether Gauntlet finds `LoaArtTextureProvider`. If it doesn't, the art draws nothing and the log says so. Nothing crashes.
- The band bonus list is company-wide until troops get stats of their own. A design doc comment records it.
- The bonus box is a scroll box inside each row of the band list's scroll box. If the inner one doesn't scroll in game, the list still shows its first four lines.
- The art is placeholder. Rows 20 to 39 in `docs/art-needed.md` list what needs drawing. The contract map icons need an art pass too (rows 17 to 19a), which first needs them moved to PNG files (a separate task).
- The purpose prompt comes back on every load until a purpose is chosen. If that nags, it could wait a few days of game time between asks, which would need a saved day.
- Attachments and officers differ from the design doc in a few places, each with a comment on the doc:
  - the huntsman lowers the extra cost of rough ground (`provisions_terrain_cost`), as LOA has no forage stat;
  - "camp mood" is party morale;
  - climbing gear covers all rough ground, not only mountains;
  - ransom value and contract Prestige have no game tooltip to show their sources in, so they show on the camp screen and in `loa.bonuses`;
  - the spymaster, artisan and forge from CK3 are not built;
  - a post whose attachment idles keeps its holder but gives no bonus.
- The brief asked for the picker to slide in from the right of the building panel. The camp window has no room to the right of that panel, so it slides out leftwards over the scene instead. A design doc comment records it.
- The empty "+" place is text, and the locked place reuses the locked slot icon. `docs/art-needed.md` lists both.
- `troop_battle_xp` raises the experience troops in the main party get from hits (`CombatXpModel.GetXpFromHit`). Whether simulated battles go through that call is worth checking in game: watch troop experience after an auto-resolved fight with a master-at-arms.
