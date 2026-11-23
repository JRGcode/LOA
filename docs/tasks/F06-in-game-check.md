# F06 in-game check: content-pack loader

For the human tester. The agent has not run any of this; it builds, and the unit tests pass, including loading LOA's content and the test pack from disk.

## Setup

1. Deploy: `dotnet build -c Release -p:DeployToGame=true`
2. Copy the test pack into the game's Modules folder. Run this from the repo root; it reads your game folder from `Directory.Build.user.props`, and is safe to run again:

   ```powershell
   $game = ([xml](Get-Content Directory.Build.user.props)).Project.PropertyGroup.GameFolder; $dest = Join-Path $game 'Modules\LOA.TestPack'; New-Item -ItemType Directory -Force $dest | Out-Null; Copy-Item -Recurse -Force tests\LOA.TestPack\* $dest; Get-ChildItem -Recurse $dest | Select-Object -ExpandProperty FullName
   ```

   It should list `SubModule.xml`, `ModuleData\LOA\pack.xml` and the two files in `ModuleData\LOA\scripts`.

3. In the launcher, tick LOA, its dependencies and **LOA Test Pack**. The test pack must load after LOA.
4. Open LOA's log, `C:\ProgramData\Mount and Blade II Bannerlord\logs\LOA.log`.

The test pack (`tests/LOA.TestPack/ModuleData/LOA`) has two files that load in path order:

- `scripts/a_definitions.xml` adds `loa_testpack:rich` (1000 gold), `loa_testpack:rich_adventurer` (LOA's `loa:is_adventurer` and `rich`), `loa_testpack:reward` (250 gold) and `loa_testpack:to_remove`.
- `scripts/b_overrides.xml` merges a 3-day +5% party speed bonus into `reward`, removes `to_remove`, and replaces LOA's `loa:is_adventurer` so that anyone with 5000 gold also counts.

## Checks

Open the developer console (Alt + ~). The LOA commands do not need cheat mode.

| Step | Do | You should see |
| --- | --- | --- |
| 1 | Start a new campaign, then read the log | `Pack loa (module LOA, API 1): 1 file(s), 1 definition(s)` then `Pack loa_testpack (module LOA.TestPack, API 1): 2 file(s), 7 definition(s)`. Three `Override:` lines: `loa_testpack:reward ... merged by loa_testpack`, `loa_testpack:to_remove ... removed by loa_testpack`, `loa:is_adventurer (from loa) replaced by loa_testpack`. The summary ends `0 error(s), 0 warning(s)` |
| 2 | `loa.packs` | `loa` listed before `loa_testpack`. Scripted conditions: `loa:is_adventurer from loa_testpack`, `loa_testpack:rich`, `loa_testpack:rich_adventurer`. Scripted effects: only `loa_testpack:reward`. The same three overrides |
| 3 | `loa.effect add_gold value=-100000`, then `loa.condition scripted id=loa_testpack:rich` | `FAIL: loa_testpack:rich: ... has 0 gold, needs 1000` |
| 4 | `loa.effect add_gold value=1200`, then `loa.condition scripted id=loa_testpack:rich_adventurer` | `PASS` (you are an adventurer and have 1200 gold) |
| 5 | `loa.set_adventurer false`, then `loa.condition scripted id=loa_testpack:rich_adventurer` | `FAIL: loa_testpack:rich_adventurer: loa:is_adventurer: none of these held: ...'s clan ... is not an adventurer company; ... has 1200 gold, needs 5000` (the test pack's replacement) |
| 6 | `loa.effect add_gold value=5000`, then the same condition again, then `loa.set_adventurer true` | `PASS`: the test pack's replacement counts the 5000 gold |
| 7 | `loa.effect scripted id=loa_testpack:reward` | `DONE: loa_testpack:reward [done: ... gold ...; done: added ...]`. Gold goes up by 250 and party speed shows **Test pack reward +5%** |
| 8 | `loa.effect scripted id=loa_testpack:to_remove` | `SKIPPED: there is no scripted effect "loa_testpack:to_remove"` |
| 9 | Break the pack: in the copy under your game folder (`Mount & Blade II Bannerlord\Modules\LOA.TestPack\ModuleData\LOA\scripts\a_definitions.xml`), change `gold_at_least` to `gold_at_lest` and save. Then `loa.reload` | The summary shows errors, and lines with the file and line number: `unknown condition type "gold_at_lest"`, then `there is no scripted condition "loa_testpack:rich"` where `rich_adventurer` uses it. `loa.packs` still lists the other definitions |
| 10 | Undo the change, `loa.reload` | `0 error(s), 0 warning(s)` again |
| 11 | In Mod Options → Life of Adventure, switch off **Load content packs from other modules**, then `loa.reload` and `loa.packs` | Only the `loa` pack. `loa:is_adventurer from loa`. The log notes that other modules' packs are switched off |
| 12 | Switch it back on, `loa.reload` | The test pack is back, with its three overrides |
| 13 | Save, reload the save | The log shows the same pack lines as step 1. F06 adds nothing to the save |
| 14 | Untick LOA Test Pack in the launcher and load the save | Only the `loa` pack loads, with no errors |

The step 7 bonus runs out after 3 days. `loa.remove_modifiers` clears it sooner, since console scripts use the source `loa:console_script`.

## Known limits of this slice

- Scripted conditions and effects are the only content type so far. Events, decisions, contracts and the rest get their registries in their own phases.
- Compat profiles, `setting="calradia"` filtering and the example-pack tutorial are later work.
- Packs are read when a campaign starts and on `loa.reload`, not at the main menu.

## Report back

Note any step that differed, with the LOA log and, for a crash, the game's crash report folder. When you are done, remove the test pack from the game (from the repo root):

```powershell
$game = ([xml](Get-Content Directory.Build.user.props)).Project.PropertyGroup.GameFolder; Remove-Item -Recurse -Force (Join-Path $game 'Modules\LOA.TestPack')
```
