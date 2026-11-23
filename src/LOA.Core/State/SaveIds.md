# Save ids

LOA's save id base is **4731100** (`LoaSaveDefiner.BaseId`). Every saved class, struct, enum and container gets the base plus a number from this table.

Rules:

- Never change or reuse a number, even after its type is deleted. Mark deleted types as retired instead.
- Never change the base id. Old saves would stop loading.
- Add the row in the same change that adds the type.

| Number | Type | System | Added in | Status |
| --- | --- | --- | --- | --- |
| | *none yet* | | | |

## Behaviour data keys

Campaign behaviours also save base-game types (strings, bools, `List<string>`) under string keys through `SyncData`. These need no save ids, but the keys follow the same rule: never rename or reuse one.

| Key | Type | Behaviour | Added in | Status |
| --- | --- | --- | --- | --- |
| `loa_adventurer_clans` | `List<string>` (clan string ids) | `AdventurerBehavior` | F03 | live |
| `loa_adventurer_initialized` | `bool` | `AdventurerBehavior` | F03 | live |
