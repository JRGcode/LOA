# Favour, artifact, and contract board checks

Use the updated LOA module on Bannerlord 1.5.7. Open the camp screen with X and the developer console with Alt + ~. Use a disposable save for the crime and expiry checks.

The Release build passed with zero warnings, all 1,199 tests passed, and 29 content XML files validated. The deployed DLL and both changed prefabs match the workspace files. The deploy target emitted one warning from generated MSBuild code. The campaign checks below are pending.

## Minor favour expiry

1. Run `loa.give_favour <notable id>` and `loa.give_favour <different hero id> major`. Open **Intrigue → Favours owed to you**. The minor card shows **60 days left** in its top-right corner. The major card has its usual readiness or cooldown text.
2. Advance one full campaign day. Reopen Intrigue and run `loa.intrigue`. Both the card and the console report 59 days for the minor favour. Save and reload. The same countdown persists.
3. Advance to day 60 after earning the favour. Its card disappears and the hero's favour dialogue is unavailable. The major favour is still listed. Run `loa.give_favour <notable id>` again and confirm that the new minor favour gets 60 days.
4. On an older save with an outstanding minor favour, the first load with this build starts a 60-day window. Save and reload after a day to confirm the new expiry persists.

## Artifact bonus lines

1. Open a four-bonus artifact, such as an illustrious blade, in the **Artifacts** tab. Under **While equipped**, each bonus occupies its own line. Hover over the artifact and check that its tooltip uses the same layout.
2. Choose a modded artifact with enough bonuses to overflow the detail panel, if available. The list scrolls without covering durability, the action buttons, or the item's story.

## Criminal contract acceptance

1. Before accepting a criminal offer, record your ratings with `campaign.print_criminal_ratings` in a cheat-enabled disposable save. Open a board with **Smuggle the Goods**, **Gang War**, or **Spirit Away**, and read the notice in the offer description. Previewing the offer leaves the ratings as they were.
2. Accept the offer. Bannerlord reports an increase for the faction that governs the town where the offer was posted. The base increase is 5, adjusted by the game's crime rules. If the destination is in another faction, its rating does not increase from accepting the contract.
3. Accept an ordinary contract from the same board. It leaves the ratings as they were. Save and reload with the criminal job active and compare the ratings immediately. The acceptance penalty is applied once.

## Contract board icons

1. Find a board with different work types, such as a transport and a fight. Check the icon beside each quest name in the list. Select the offers in turn and check that the larger icon beside the selected title changes with the selection.
2. Compare the symbols with the corresponding contract art or type symbol on the map. At a smaller UI scale, check that the title, giver's portrait, and tier stars fit and the whole row still selects the offer. A content pack whose PNG is missing uses the configured sprite fallback.
