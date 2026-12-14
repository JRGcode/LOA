# The hideout offer

`loa:hideout_offer` (`events/hideout.xml`): coming up to a bandit hideout has a 30% chance, at most every 15 days, of the
bandits offering a random artifact (25% famed, otherwise common) to be left alone. Taking it adds 15 crime rating with
the faction of the nearest town, fails a contract to clear that hideout, and ends the encounter. No save changes.

## In-game check

1. Ride to a hideout. If nothing appears, leave and come back another day, or `loa.fire_event loa:hideout_offer` there.
2. Take it: an artifact is in storage, crime rises, the hideout menu closes and the hideout is still on the map.
3. With a contract to clear it, taking the offer fails the contract.
4. Refuse: the hideout menu works as normal.
