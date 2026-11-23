# Schemas

One XSD per content file type. A content file is checked against the schema named after its root element: a file whose root is `<Events>` is validated against `Events.xsd`.

- A content file with no matching schema fails the XML check, so add the schema before the first file of a new type.
- A new element or attribute needs a schema change first.
- Schemas use no target namespace. Ids carry their namespace in the value instead, e.g. `id="loa:varek"`.

Check all content with:

```powershell
dotnet run --project tools/LOA.XmlCheck -- src/LOA.Content
```

Content packs use the same schemas, so a schema change is a change to the modding API.
