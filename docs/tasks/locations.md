# Places worth visiting

`locations/capitals.xml` gives each realm's starting capital 30 XP in a trait, once per hero. Entering the town shows
`loa:location_visit`; choosing its option gives the XP and sets a story flag for that hero, so no save format changes.
It follows the events switch, and waits while trait bonuses are off. Schema: `schemas/Locations.xsd`.

Add your own in LOAEditor under World, Locations.

## In-game check

1. `loa.locations` lists all nine as not visited.
2. Ride into Zeonica. The acknowledgement opens; take it and check Arms Veteran gained 30 XP.
3. Leave and return: nothing. `loa.locations` shows it visited. Save, load and check again.
4. With an heir as the player, the same town offers it again.
