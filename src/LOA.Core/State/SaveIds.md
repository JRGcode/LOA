# Save ids

LOA's save id base is **4731100** (`LoaSaveDefiner.BaseId`). Every saved class, struct, enum and container gets the base plus a number from this table.

Rules:

- Never change or reuse a number, even after its type is deleted. Mark deleted types as retired instead.
- Never change the base id. Old saves would stop loading.
- Add the row in the same change that adds the type.

| Number | Type | System | Added in | Status |
| --- | --- | --- | --- | --- |
| | *none yet* | | | |
