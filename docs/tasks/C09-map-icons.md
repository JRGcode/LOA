# C09: contract icons on the map (task notes)

## Goal

Towns with contract work show a big icon above them on the campaign map. The icon sits apart from the town's nameplate, in the spirit of Crusader Kings 3's map icons, and its symbol shows the kind of work. Hovering over it shows the offer. Clicking it moves the camera to the town.

## Decisions (user)

- **Timing:** now, not later.
- **Style:** separate from the nameplate and much bigger.
- **Art:** placeholder vanilla sprites for now. Every piece that needs real art is listed in `docs/art-needed.md`.

## Game code checked (refs/1.5.7)

- **Map views:**
  - `SandBox.View.Map.MapView` and `SandboxView`. The hooks are `protected internal virtual`: `CreateLayout`, `OnMapScreenUpdate`, `OnFinalize` and `OnMapConversationStart/Over`. `Layer` has a protected setter;
  - `MapScreen.AddMapView<T>()`, which builds the view through `SandBoxViewCreator` and calls `CreateLayout`. Also `GetMapView<T>()`, `MapCameraView.Camera` and `FastMoveCameraToPosition(CampaignVec2)`.
- **The pattern followed:** `SandBox.GauntletUI.Map.GauntletMapBasicView.GauntletNameplateLayer`, the layer vanilla's nameplates and trackers draw on. LOA loads its movie there.
- **Placing icons:** `TaleWorlds.Engine.MBWindowManager.WorldToScreenInsideUsableArea(camera, Vec3, ref x, ref y, ref w)`, where `w < 0` means off screen. Also `Settlement.GatePosition` and `CampaignVec2.AsVec3()`.
- **Gauntlet:**
  - `GauntletLayer.LoadMovie` and `ReleaseMovie`;
  - `Widget.ScaledPositionXOffset/YOffset`, bound the way `Native/GUI/Prefabs/GamepadCursor.xml` binds them;
  - `ScreenManager.Scale`;
  - a plain `Widget` with an `ItemTemplate`, as `SandBox/GUI/Prefabs/BoardGame.xml` uses.
- **Screens:** `TaleWorlds.ScreenSystem.ScreenManager.OnPushScreen`, which fires after the pushed screen is initialised.
- **Hints:** `MBInformationManager.ShowHint` and `HideInformations`.
- **Sprites:** every placeholder is in Native's `ui_group1` category, which is `AlwaysLoad` (`NativeSpriteData.xml`).

## How it works

- **No Harmony.** `SubModule.OnSubModuleLoad` subscribes `ScreenManager.OnPushScreen`. When a `MapScreen` is pushed, `ContractMapIconsView.AttachTo` adds the view once.
- **The plain logic:** `ContractMapMarkers.Build` (in `Systems/Contracts`) gives one marker per town with an offer, using its first offer whose content is loaded. `Changed` decides when the list needs rebuilding. Both are unit tested.
- **The view:**
  - It matches the markers to the offers every 0.5 s;
  - it places each icon every frame, 45 units left of the town's gate and 170 above it, scaled by the UI scale;
  - it hides icons that are off screen and during map conversations.
- **When icons show:** only for an adventurer, while contracts and the spawner are on and **Mod Options → Contracts → Contract icons on the map** is on.
- **Failures:** any error is logged once and switches the icons off for the session. The map keeps working.
- **Content:** a new optional `icon=""` attribute on `<Contract>` takes a sprite name. Without it, the type's default is used (`ContractTemplate.DefaultIcon`). The XSD type is `SpriteName`.
- **Art pass (after the U01 tests):** the icons now use LOA's own PNGs under `LoaArt/contracts`, drawn by `LoaArtWidget` (the camp screen's PNG loader). A new optional `art=""` attribute on `<Contract>` names the work symbol, a path under the Modules folder without `.png`. Without it, the type's default is used (`ContractTemplate.DefaultArt`). The `icon=""` sprite is now only a fallback, drawn when the PNG is missing. The badge swaps for `badge_hover` while the cursor is over it (`ContractMapIconVM.IsHovered`), a tail under it points at the town, and a row of stars shows the offer's tier (`ContractMarker.Tier`, at most 5). The art path check is shared with the camp (`ContentArt.Read`).
- **Texts:** `loa_contract_map_icon_title`, `loa_contract_map_icon_go`, `loa_settings_contract_icons` and `loa_settings_contract_icons_hint`.

## Save ids

None. The icons are drawn from saved offers.

## Limits and known gaps

- **Fixed size.** The icons don't shrink or grow with map zoom. They also don't fade when the camera is far away.
- **Icons can overlap.** Icons over nearby towns can overlap. There is no clustering.
- **The lift is a guess.** The offset above the gate needs tuning in game so the icon clears the nameplate.
- **Build side effect (fixed after C09).** A plain `dotnet build` used to copy the module into the game's `Modules/LOA` folder, because each BuildResources copy target checks only that `GameFolder` exists. `Directory.Build.targets` now clears `GameFolder` unless `-p:DeployToGame=true`.
