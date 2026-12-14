# Tournament contract

`loa:tournament_champion` (`contracts/tournament.xml`, type `win_tournament`): three stars, posted with a 20% daily chance
in a town when it or a neighbouring town is holding a tournament. Winning that tournament succeeds; anyone else winning
fails it; a tournament that ends without a result cancels it. No save changes.

## In-game check

1. Find a town with a tournament and run `loa.spawn_contract loa:tournament_champion` there or next door.
2. The board shows three stars and names the tournament's town. Accept it.
3. Win the tournament: the contract succeeds. On another, get knocked out: it fails once the winner is decided.
4. Accept one and leave the town alone: it fails or cancels once the tournament is gone.
