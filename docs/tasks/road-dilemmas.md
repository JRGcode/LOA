# Road dilemmas: a band for hire, and a kidnapping

Content in `events/road_dilemmas.xml`. New script pieces: the `recruitable_band` scope pick, `can_recruit_picked_band`,
`recruit_picked_band`, `escape_available`, `start_escape` and the `road_night` trigger. No save changes.

The escape reuses the installed StoryMode villa scene: the player starts at the captive's spot and leaves by the exit.

## In-game check

1. `loa.fire_event loa:road_band_offer` on the map. The text names a band, its men and price; the price matches the camp's.
   Hiring takes that gold and adds the men. With too little gold, hiring is greyed out with the price.
2. `loa.fire_event loa:battle_band_offer` for the after-battle version.
3. `loa.fire_event loa:road_kidnapping`, pick sneak. The scene should open after the window closes, with you inside,
   guards patrolling and the exit usable. Check you are not spotted the moment you arrive.
4. Reach the exit: the "Back at the Fire" event follows. Repeat and get caught: "Caught at the Fence" follows.
5. Wounded (health low), the sneak option is hidden and the other two still work.
6. Travel at night for a long while with events on: the kidnapping is rare and never fires in a town or at sea.
