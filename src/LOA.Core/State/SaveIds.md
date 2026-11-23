# Save ids

LOA's save id base is **4731100** (`LoaSaveDefiner.BaseId`). Every saved class, struct, enum and container gets the base plus a number from this table.

Rules:

- Never change or reuse a number, even after its type is deleted. Mark deleted types as retired instead.
- Never change the base id. Old saves would stop loading.
- Add the row in the same change that adds the type.

| Number | Type | System | Added in | Status |
| --- | --- | --- | --- | --- |
| 1 | `SavedModifier` (fields 1 to 7) | Modifiers | F04 | live |

Containers need no number, but list them here so nobody removes one an old save still uses.

| Container | System | Added in | Status |
| --- | --- | --- | --- |
| `List<SavedModifier>` | Modifiers | F04 | live |

## Behaviour data keys

Campaign behaviours also save base-game types (strings, bools, `List<string>`) under string keys through `SyncData`. These need no save ids, but the keys follow the same rule: never rename or reuse one.

| Key | Type | Behaviour | Added in | Status |
| --- | --- | --- | --- | --- |
| `loa_adventurer_clans` | `List<string>` (clan string ids) | `AdventurerBehavior` | F03 | live |
| `loa_adventurer_initialized` | `bool` | `AdventurerBehavior` | F03 | live |
| `loa_modifiers` | `List<SavedModifier>` | `ModifierBehavior` | F04 | live |
