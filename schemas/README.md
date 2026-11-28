# Schemas

One XSD per content file type. A content file is checked against the schema named after its root element: a file whose root is `<Events>` is validated against `Events.xsd`.

- A content file with no matching schema fails the XML check, so add the schema before the first file of a new type.
- A new element or attribute needs a schema change first.
- Pieces shared by several schemas live in `shared/` and are pulled in with `xs:include`. `shared/Scripting.xsd` holds the `<Condition>`, `<All>`, `<Any>`, `<Not>` and `<Effect>` elements that events, decisions and contracts reuse.
- Schemas use no target namespace. Ids carry their namespace in the value instead, e.g. `id="loa:varek"`.

Current schemas:

| Schema | Root | For |
| --- | --- | --- |
| `LoaPack.xsd` | `<LoaPack>` | A pack's `pack.xml` manifest: its id and API version |
| `Scripts.xsd` | `<Scripts>` | Named scripted conditions and effects that other content reuses |
| `Bands.xsd` | `<Bands>` | Band templates: the troop bands the camp recruits and rewards hand out |
| `Camp.xsd` | `<Camp>` | Camp upgrades and their tiers, and the company purposes |
| `Spawns.xsd` | `<Spawns>` | Spawn templates: the parties contracts, events and schemes put on the map, their troops, size and behaviour |
| `Contracts.xsd` | `<Contracts>` | Contracts town notables post on the board: their type, spawn, time and pay by tier |
| `Rewards.xsd` | `<Rewards>` | Reward tables: the weighted rewards a pick of three draws from when a contract pays out |
| `Artifacts.xsd` | `<Artifacts>` | Artifact types (a slot and the bonuses a generated artifact rolls), artifacts by rarity or as named uniques, and the culture word lists generated names use |
| `Paths.xsd` | `<Paths>` | Paths of growth: their attribute, the activities that give them XP, and their trees of up to six perks and a trait |

Check all content with:

```powershell
dotnet run --project tools/LOA.XmlCheck -- src/LOA.Content
```

Content packs use the same schemas, so a schema change is a change to the modding API.
