# The Shuttered Workshop

A story (`chains/workshop.xml`, scenes in `events/workshop.xml`). Entering a town can, rarely, raise a rumour; asking to
see the books starts it. Trade 75, Charm 90 and Leadership 90 checks follow, then the deed: a workshop for 25% of the
game's price. Each scene waits until you are back in that town. A failed check, walking away or 30 days ends it.
It can come round again, at most every 150 days, and the journal says to check back in at the town. No save changes.

## In-game check

1. In a town, `loa.fire_event loa:workshop_rumour` and ask to see the books. The journal shows the story.
2. Stay or return after two days: The Books opens. Repeat for the creditor and the workers.
3. The deed's tooltip names the workshop and both prices. Sign: the gold is taken and the clan screen lists it.
4. Fail a check: the story ends. With no room for another workshop, the rumour never appears.
