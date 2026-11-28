# C14: the Artifacts and Paths tabs (task notes)

> **Paths tab removed after testing.** The Artifacts tab stays. The Paths tab went with the Paths system, and can be restored from commit ec3918b.

## Goal

The U01 camp screen gets two new side tabs, **Artifacts** and **Paths**. The player can see, equip, store and repair artifacts, and see each path's level, set the focus and learn perks, without the console.

## Design

"Troops and rewards" → Artifacts and Paths (node `c29075d1-235b`), and the U01 camp screen laid out after CK3's holding screen. The user asked for C12, C13 and C14 together, with one combined in-game check.

## Game code checked (refs/1.5.7)

- Nothing new. The tabs reuse the U01 Gauntlet setup: `ViewModel`, `MBBindingList`, `HintViewModel`, `[DataSourceProperty]` and the `LoaArtWidget` PNG loader.
- **When the tabs' buttons work:** `Hero.MainHero.IsPrisoner`, `MobileParty.MainParty.MapEvent` and `MobileParty.MainParty.SiegeEvent`.

## Plan and as built

- **Prefab:** `_Module/GUI/Prefabs/LoaCampScreen.xml` has two more side tab buttons below Officers, and the two tab bodies.
  - **Artifacts:**
    - the left column shows the five **Carried** slots and the four **In camp** slots;
    - the middle lists **Every artifact you own**, coloured by rarity (grey-white, blue, violet, gold);
    - the right shows the chosen artifact: its rarity and slot, its bonuses ("While equipped"), durability, fame, **Equip**, **Store** and **Repair** with the gold price, and its story.
  - **Paths:**
    - the left lists the six paths with their level, an XP bar, the points to spend and a **Focus** tag;
    - the right shows the chosen path: its level line, **Make it your focus**, a **How it learns** hint, and its trees side by side;
    - each tree shows up to six perks in order with **Learn** buttons, and its trait under them.
  - Every button has a hint saying what it does, and greys out with the reason when it can't be used.
- **View model:** a new partial file, `UI/Camp/CampScreenVM.Personal.cs`, holds the two tabs and their row view models (`CampArtifactSlotVM`, `CampArtifactVM`, `CampArtifactDetailVM`, `CampPathVM`, `CampPathDetailVM`, `CampTreeVM`, `CampPerkVM`). Every button calls the same service calls the console commands use, and tells the player what happened.
- **The personal gate:** `CampScreenView.WhyPersonalBlocked`. The camp tabs are blocked in a town, but the two new tabs are the adventurer's own, so they work in a town too (repairs need one). Only captivity, a battle or a siege greys their buttons out.
- **Switches:** a tab whose system is off shows "switched off in Mod Options" in place of its body.
- **Art:** `LoaArt/ui/tab_artifacts.png` and `tab_paths.png` (64 × 64), `LoaArt/artifact/default.png` and `LoaArt/path/default.png` (96 × 96), all placeholders from `tools/art/draw_placeholders.py ui artifact path`. Artifacts, paths and trees take `art=` in XML. Listed in `docs/art-needed.md`.
- **Tests:** `tests/LOA.Tests/CampScreenPrefabTests.cs` now reads every `CampScreenVM*.cs` file and merges partial classes. So the prefab checks also cover the new tabs: every binding names a real property or command, no widget has both `IsVisible` and `IsHidden`, and every string has a `{=loa_...}` id. The tree width and XP bar helpers sit on game-derived view models, so they aren't unit tested.

## Differences from the design

- **The screen still opens only with the camp screen and Bands switches on.** It is the U01 camp screen, and those switches gate the whole window. With Bands off, the artifacts and paths are still reachable through the console. A separate character window could come later if wanted.

## In-game check

Combined with C12 and C13: `docs/tasks/C12-C14-in-game-check.md`.
