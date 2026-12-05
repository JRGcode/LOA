# LOA dilemma writing reference

Read the existing dilemmas here or draft your own in [New dilemma drafts](#new-dilemma-drafts). Each entry includes the opening text and all written choices, tooltips, and outcomes. Braces such as `{TRAVELER}` mark names or other details the game fills in.

The [modding guide](modding-guide.md#4-dilemmas-events) explains the XML format for putting a draft into the game.

- [Travel](#travel)
- [Camp](#camp)
- [Artifact encounters](#artifact-encounters)
- [Opportunities](#opportunities)
- [Contract challenges](#contract-challenges)
- [Oathbreaker](#oathbreaker)
- [Artifact commissions](#artifact-commissions)
- [Varek](#varek)
- [Realm loss](#realm-loss)
- [Rival adventurers](#rival-adventurers)
- [New dilemma drafts](#new-dilemma-drafts)

## Travel

[Game XML](../src/LOA.Content/ModuleData/LOA/events/events.xml)

### A Washed-Out Ford

`loa:washed_out_ford` · Trigger `daily`

Days of rain have swollen the river. The ford your guide swore by is now a brown torrent, and the bridge is half a day upstream.

- **Rope the men together and wade across.**
  - Check · Athletics · Difficulty 60
  - Success · Soaked and shivering, every man reaches the far bank.
  - Failure · The current takes two packhorses and bruises a dozen men.
- **Take the long way round to the bridge.**
  - Outcome · A slow, dry day of marching.
- **Send riders downstream. Every river has a shallower place.**
  - Outcome · An hour's search finds a gravel bar where the water barely reaches the knee.

### Snow in the Pass

`loa:snowbound_pass` · Trigger `daily`

Overnight the snow came down thick and silent. By dawn the track ahead is buried to the knee, and the men stamp their feet around dying fires.

- **Put every man to the shovels.**
  - Check · Leadership · Difficulty 50
  - Success · Hard work keeps them warm, and by noon the way is open.
  - Failure · The snow keeps falling faster than they can clear it. Frostbite takes its toll.
- **Wait it out and burn the spare provisions for warmth.**
  - Outcome · Two days by the fire. The men are grateful, if hungry.
- **Take a shovel and break the trail yourself, at the head of the column.**
  - Outcome · The men can hardly hang back while their captain digs. The pass is open by noon, and they talk of nothing else.

### The Wall of Sand

`loa:sandstorm` · Trigger `daily`

A brown wall rises on the horizon and swallows the sun. Your scouts ride back with their faces wrapped. It will be on you within the hour.

- **Find the lee of the dunes and wait.**
  - Check · Scouting · Difficulty 50
  - Success · Your scouts find a hollow, and the storm passes over.
  - Failure · The hollow fills with sand. You dig out the wagons, but not all the water skins.
- **March through it, eyes shut and hand on the man ahead.**
  - Outcome · You come out the other side, half-blind and coughing, but well ahead.

### Too Quiet a Road

`loa:roadside_ambush` · Trigger `daily`

The birds have stopped singing. Your outriders spot fresh hoofprints leading off the road into the trees, and a glint of steel where no steel should be.

- **Spring the trap on them.**
  - Outcome · You flush them out of hiding. Now they must fight you in the open.
- **Turn off the road and slip past.**
  - Check · Scouting · Difficulty 55
  - Success · You leave them waiting for a column that never comes.
  - Failure · They see you go and give chase.
- **Leave a cart of wine on the road, and take them while they drink.**
  - Outcome · By dusk they are singing. You come back with their horses and their silver, and not a man of yours hurt.

### Spoiled Stores

`loa:spoiled_stores` · Trigger `provisions_low`

The quartermaster opens the last barrels and steps back from the smell. Weevils in the flour, maggots in the salt pork. What is left will not last long.

- **Cut the rations and press on.**
  - Outcome · The men grumble, but they eat less.
- **Send foragers out into the countryside.**
  - Check · Scouting · Difficulty 45
  - Success · They come back with game, roots and a stolen goose.
  - Failure · They come back empty-handed and footsore.

### Lame Horses

`loa:lame_horses` · Trigger `daily`

Stones in the road have split hooves and bruised fetlocks. A third of your horses are limping, and the farrier shakes his head.

- **Stop and tend them properly.**
  - Check · Riding · Difficulty 40
  - Success · A lost day, but the horses will carry you on.
- **Trade the lame ones at the next farm, at a loss.**

## Camp

[Game XML](../src/LOA.Content/ModuleData/LOA/events/events.xml)

### A Stranger at the Fire

`loa:stranger_at_camp` · Trigger `daily`

A hooded traveller asks to share your fire. Over the stew, he talks of a Vlandian lord who swore an oath before the gods and broke it for gold. Men died for that broken word, and he says he can prove it.

- **Hear him out. A debt like that could be collected.**
  - Tooltip · Starts the story The Oathbreaker's Debt.
  - Outcome · He leans in close. There was a witness, he says, who saw the oath sworn and saw it broken.
- **Old grudges are not your business. Send him on his way.**
  - Outcome · He finishes his stew and goes without a word.

### Words Around the Fire

`loa:officers_quarrel` · Trigger `daily`

{RIVAL} and the men around them have been drinking, and someone has said something about cowardice. Knives are out by the time you arrive.

- **Step between them and talk them down.**
  - Check · Charm · Difficulty 50
  - Success · The knives go back in their sheaths. By morning they are laughing about it.
  - Failure · They hear you out, but the bad blood stays.
- **Have them both flogged. Discipline first.**
  - Outcome · No one draws a knife in your camp again, though they look at you differently.
- **Remind them both of the oath they swore to the company.**
  - Outcome · They know you keep your own word. Shamed, they shake hands in front of the whole camp.

### Caught in the Night

`loa:deserters_caught` · Trigger `daily`

The sentries drag three men before you at dawn. They were caught slipping away with their packs, and with a sack of the company's silver.

- **Hang them where the company can see.**
  - Outcome · No one else will try it soon.
- **Take back the silver and give them another chance.**
  - Outcome · They swear they will not run again, and the company sees a captain who forgives.
- **Let them go. A man who wants to leave is no use to you.**
  - Outcome · They are gone by noon, with the silver.
- **Ask why they ran, and pay off the debts that drove them to it.**
  - Outcome · Gambling debts to the quartermaster's cousin. You settle them, and the three would follow you into a fire now.

### Fever in the Tents

`loa:camp_fever` · Trigger `daily`

A sweating sickness has started among the men. Five are down already, and the ones nursing them are coughing.

- **Set up a sick tent and see to them yourself.**
  - Check · Medicine · Difficulty 50
  - Success · Your care breaks the fever before it spreads.
  - Failure · The fever runs through half the camp before it burns out.
- **Leave the sick behind with a few days' food.**
  - Outcome · The fever goes no further. Neither do the men you left.
- **Boil the water, burn the bedding and move the camp upwind.**
  - Outcome · It costs a day and a cartload of blankets, but the fever goes no further than the first five.

### A Challenge in the Ring

`loa:camp_wrestling` · Trigger `daily`

The men have marked out a ring in the dirt and are betting on bouts. Now they are chanting your name. The company champion, stripped to the waist, waits for you in the middle.

- **Step into the ring.**
  - Check · Athletics · Difficulty 65
  - Success · You put him on his back to a roar from the crowd.
  - Failure · You end up face down in the dirt. The men cheer anyway.
- **Put up a purse for the winner instead.**
- **Wave them off. A captain has better things to do.**
  - Outcome · They go back to betting on each other.
- **Throw your purse in the ring and bet on yourself.**
  - Check · Athletics · Difficulty 65
  - Success · You win the bout and the pot. The men will be talking about it for weeks.
  - Failure · You lose the bout and the purse, and the champion buys the drinks with your silver.

### A Favour Asked

`loa:follower_request` · Trigger `daily`

{FOLLOWER} comes to you privately. Their family's village is on the brink, they say. A loan, a small one, would see them through the winter.

- **Give the money, and call it a gift.**
- **Lend it, to be paid back from their wages.**
- **Refuse. Everyone has a family in trouble.**
  - Outcome · They nod stiffly and go.

## Artifact encounters

[Game XML](../src/LOA.Content/ModuleData/LOA/events/events.xml)

### A Name on the Blade

`loa:artifact_old_owner` · Trigger `settlement_entered`

An old soldier in the market stops dead at the sight of your gear. He knew the one who carried it before you, he says, and he tells you how they died. It is a good story, and a better one for the telling.

- **Buy him a drink and hear it all.**
- **Thank him and move on.**
  - Outcome · He watches you go, muttering the old owner's name.

### A Claim on Your Gear

`loa:artifact_rival_claim` · Trigger `settlement_entered`

{CLAIMANT} confronts you in the street before a crowd. The famed piece you carry was stolen from their family, they say, and they want it back, or satisfaction.

- **Face them down in front of the crowd.**
  - Check · Charm · Difficulty 55
  - Success · They back away. The crowd remembers who stood their ground.
  - Failure · The crowd takes their side. You leave to jeers.
- **Offer them gold for their trouble.**
- **Walk past without a word.**
  - Outcome · They shout after you, but do not follow.

### The Wandering Smith

`loa:wandering_smith` · Trigger `daily`

A travelling smith with a donkey and a portable forge asks to camp with you. Over supper he looks at your gear with a professional eye, and offers to fix what he can.

- **Pay him to work through the night.**
- **Work the bellows beside him and learn.**
  - Outcome · By morning your arms ache, and you understand steel a little better.
- **Let him sleep. You have no work for him.**
  - Outcome · He is gone before dawn.

## Opportunities

[Game XML](../src/LOA.Content/ModuleData/LOA/events/events.xml)

### A Merchant in Need

`loa:merchant_in_need` · Trigger `daily`

A merchant's cart has lost a wheel by the roadside, and his guards have run off. He offers good silver if you'll see him to the next town, or at least help him mend it.

- **Help him mend the wheel.**
  - Outcome · He pays you well and promises to speak well of you.
- **He's alone. Take what he has.**
  - Outcome · A fat purse, and a story that will follow you.
- **You have your own road. Ride on.**
  - Outcome · His curses follow you down the road.

### Dice in the Tavern

`loa:tavern_gambler` · Trigger `settlement_entered`

A sharp-eyed gambler is cleaning out every table in the tavern. He looks up as you come in and rattles the dice. A game, captain? Five hundred a throw.

- **Sit down and play.**
  - Check · Roguery · Difficulty 55
  - Success · The dice love you tonight.
  - Failure · His dice love him more.
- **Watch him closely. Those dice are loaded.**
  - Check · Roguery · Difficulty 60
  - Success · You catch him palming a die. The tavern throws him out and buys you drinks.
  - Failure · You can't catch him at it, and accusing him without proof would only make you look sore.
- **You don't gamble with strangers.**
  - Outcome · He shrugs and looks for another mark.

### Refugees on the Road

`loa:refugees_on_road` · Trigger `daily`

A column of families pushes past, carts piled high with what they could carry. Raiders burned their village, they say. A few of the young men look at your company with hungry eyes.

- **Share your food with them.**
  - Outcome · They bless your name, and word of it goes ahead of you.
- **Offer the young men a place in the company.**
  - Outcome · Some join you, angry and eager. The camp is livelier for it.
- **You can't help everyone. Keep moving.**
  - Outcome · They watch you go.

### Picking the Field

`loa:battlefield_spoils` · Trigger `battle_won`

The fighting is done. Your men move across the field, turning over the dead. One of them calls out: a fallen enemy captain still wears a heavy purse and a fine signet ring.

- **Take it all. To the victor.**
  - Outcome · The purse is heavy and the ring will sell.
- **Send the ring back to his family, with word of how he fell.**
  - Outcome · A small courtesy, but such things are remembered.
- **Leave the purse. Have the enemy wounded carried to your surgeons with your own.**
  - Outcome · It costs bandages and food, but the men you saved will tell their villages who spared them.

### A Grateful Patron

`loa:contract_bonus` · Trigger `settlement_entered`

Word of your work has spread. A messenger finds you with a sealed letter from a minor noble who heard of the job and would like to hire you, if your price is fair.

- **Name a high price and stick to it.**
  - Check · Trade · Difficulty 50
  - Success · They agree, and pay a retainer up front.
  - Failure · They find someone cheaper.
- **Accept a fair fee and a good word in court.**
  - Outcome · A modest sum, and your name passed around the right halls.

## Oathbreaker

[Game XML](../src/LOA.Content/ModuleData/LOA/events/events.xml)

### The Witness

`loa:ob_witness_talk` · Trigger `followup`

{WITNESS} goes pale at the name {OATHBREAKER}. Yes, they were there. They saw the oath sworn on the altar stone, and three days later they saw the gold change hands. They have kept quiet for years. Speaking now could cost them everything.

- **Promise to protect them if they speak.**
  - Check · Charm · Difficulty 50
  - Success · They will stand by it, they say, before any lord in Calradia.
  - Failure · They will tell you, but they will not put their name to it.
- **Pay for the details, and their silence after.**
- **Take what they'll give you and go.**
  - Outcome · Enough to confront a lord with. Perhaps.

### The Debt Called In

`loa:ob_confrontation` · Trigger `followup`

You tell {OATHBREAKER} what you know: the oath, the gold, the men who died. The lord's face gives nothing away, but the hand on the cup is white at the knuckles. 'And what,' they ask quietly, 'do you want for this?'

- **Your silence has a price. A steep one.**
  - Tooltip · The lord must find the gold. Keep the pressure on for a few days.
- **Nothing. You will answer for it, in steel.**
  - Tooltip · The lord will send their retinue after you. Beat it.
- **Nothing for myself. The truth will be told.**
  - Tooltip · Needs the witness to have sworn to it.
  - Outcome · You leave the hall with the lord's curses ringing behind you.

### A Purse in the Dark

`loa:ob_payment` · Trigger `followup`

A rider meets you at the edge of camp after nightfall, hood up, and drops a heavy purse at your feet. 'From {OATHBREAKER},' he says. 'With the message that this is the last of it.'

- **Take it. A debt is a debt.**
  - Outcome · The gold is real. So is the enemy you have made.
- **Tell him it's only the first instalment.**
  - Outcome · He rides off without a word. You'll want to watch your back.

## Artifact commissions

[Game XML](../src/LOA.Content/ModuleData/LOA/events/artifact_commissions.xml)

### A Road Cut Off

`loa:commission_pass` · Trigger `followup`

A letter from {TRAVELER} tells of a washed-out crossing. The guides know a dry route, but they want danger pay. The old trail upstream may still be passable.

- **Send 3,000 gold for the guides.**
  - Tooltip · Improves the expedition's chance of a higher-quality artifact.
  - Outcome · The guides lead the expedition around the flood with the supplies intact.
- **Trust {TRAVELER} to scout the old trail.**
  - Check · Scouting · Difficulty 85 · traveler
  - Tooltip · Success greatly improves the expedition's prospects. Failure worsens them.
  - Success · The old trail gets them through ahead of the other travelers.
  - Failure · A bank gives way above the trail. They escape, but lose supplies and time.
- **Tell them to wait for the waters to fall.**
  - Tooltip · Worsens the expedition's chance of a higher-quality artifact.
  - Outcome · By the time the ford opens, the best leads have gone cold.

### A Broker's Price

`loa:commission_bargain` · Trigger `followup`

{TRAVELER} has found a broker who keeps records of old estates. For a fee the broker will share the best leads. {TRAVELER} asks if you can suggest a better bargain.

- **Send the broker 5,000 gold.**
  - Tooltip · Improves the expedition's chance of a higher-quality artifact.
  - Outcome · The broker opens the ledger and marks the most promising estate.
- **Use your Trade skill to write a counteroffer.**
  - Check · Trade · Difficulty 100
  - Tooltip · Success greatly improves the expedition's prospects. Failure worsens them.
  - Success · The broker agrees to exchange records for introductions to your contacts.
  - Failure · The broker tears up the letter and turns the expedition away.
- **Ask {TRAVELER} to follow the public leads.**
  - Tooltip · Worsens the expedition's chance of a higher-quality artifact.
  - Outcome · The public records point to estates that have already been picked over.

### The Last Lead

`loa:commission_cache` · Trigger `followup`

{TRAVELER} hears of an old cache just off the road home. The crew has lost its nerve after a rockfall. The road is still clear, but only {TRAVELER} can persuade them to stay for one last search.

- **Ask {TRAVELER} to rally the crew for one last search.**
  - Check · Leadership · Difficulty 95 · traveler
  - Tooltip · Success greatly improves the expedition's prospects. Failure worsens them.
  - Success · The crew rallies and discovers the finest pieces in the cache.
  - Failure · The crew scatters before the search is complete. The last lead goes to waste.
- **Call the expedition home with what it has.**
  - Tooltip · Worsens the expedition's chance of a higher-quality artifact.
  - Outcome · The expedition packs what it has and leaves the cache to others.

### The Expedition Returns

`loa:commission_return` · Trigger `followup`

{TRAVELER} lays the expedition's find before you. A buyer has already made an offer.

{ARTIFACT} · {RARITY}

{DESCRIPTION}

{BONUSES}

- **Keep the artifact**
  - Outcome · {ARTIFACT} is stored in your collection.
- **Sell for {PRICE} gold**
  - Outcome · The buyer takes {ARTIFACT} and pays you {PRICE} gold.

## Varek

[Game XML](../src/LOA.Content/ModuleData/LOA/events/varek.xml)

### The Exile's Road

`loa:varek_intro` · Trigger `followup`

Varek wakes before dawn, as he has every day since he was a boy riding out of Tyal behind his father's cart. The men are already at the fire. They followed him for the pay, most of them, and a few for the story. To take back Tyal he will need more than a few. Old Jarl Haldvar in Varcheg once swore he owed Varek's father a life. It is time to find out what that oath is worth.

- **Swear it in front of the men: Tyal, or the grave.**
  - Tooltip · Your company's morale rises for a time.
  - Outcome · The men roar. One of them bangs his shield until the horses stamp.
- **Say nothing. Study the map and count the coin.**
  - Tooltip · You find a little more coin than you thought you had.
  - Outcome · By the time the fire is out, you know the road to Varcheg and what it will cost.

### Haldvar's Hall

`loa:varek_allies` · Trigger `followup`

Jarl Haldvar is older than you remember, and his hall is colder. He listens to your claim with his hands folded over his belly. 'Your father saved my life on the ice at Omor,' he says at last. 'I have not forgotten. But I am not the only one who has heard Tyal is weakly held. There is a company calling itself the Grey Wolves asking the same questions you are.'

- **Hold him to his oath. A life for a life.**
  - Tooltip · Haldvar's huscarls drill your men for two months: fewer of them die in battle.
  - Outcome · Haldvar sighs and nods. His huscarls will drill your men, and his name will open doors.
- **Offer him a share of Tyal's tolls once it's yours.**
  - Tooltip · Haldvar lends you gold against the claim.
  - Outcome · 'Tolls I understand,' Haldvar says, and sends for his steward.
- **Thank him, and ask nothing. You will do this yourself.**
  - Outcome · Haldvar looks almost relieved. He wishes you luck, and means it.

### The Grey Wolves

`loa:varek_rival_word` · Trigger `followup`

A shepherd flags you down on the road. Riders came through his valley yesterday, he says, asking after a Sturgian with an old axe and a claim on Tyal. Their captain wears a grey pelt and pays in silver. They are not far behind you.

- **Turn and meet them. Let them find what they're looking for.**
  - Tooltip · Beat the Grey Wolves before they give up the hunt.
  - Outcome · You give the shepherd a coin and set your men in order.
- **Find good ground and make them come to you.**
  - Tooltip · Your men rest and dig in: morale rises for a few days. Beat the Grey Wolves before they give up the hunt.

### The Price of Tyal

`loa:varek_choice` · Trigger `followup`

The Grey Wolves are scattered, and among their captain's things you find a letter. A merchant house in Varcheg has offered to buy the claim on Tyal, from whoever holds it, for more gold than your father ever saw. Your men watch you read it. Some of them have families. Some of them have only you.

- **Burn the letter. Tyal is not for sale. March on it.**
  - Tooltip · Travel to Tyal and make your claim at its gates. Great renown if you get there.
  - Outcome · The letter curls in the fire. Nobody says a word, but nobody leaves, either.
- **Sell it. A claim is just a word; gold feeds men.**
  - Tooltip · The chain ends: you gain a great deal of gold and lose some renown.
  - Outcome · You sign your father's name for the last time.

### The Gates of Tyal

`loa:varek_tyal_gates` · Trigger `followup`

Tyal looks smaller than it did when you were a boy. The gate where your father's cart rolled out is still there, the same crack in the lintel. The townsfolk come out to see the company with the old axe banner, and some of the old ones know it.

- **Ride to the square and name yourself, and your father.**
  - Outcome · An old woman calls your grandfather's name. Then another voice, and another.
- **Raise the banner over the gate and let them come to you.**
  - Outcome · By evening the square is full, and the town's lord has sent to ask what you want.

## Realm loss

[Game XML](../src/LOA.Content/ModuleData/LOA/events/landing.xml)

### Lands Lost

`loa:realm_lost` · Trigger `followup`

The last of your walls has fallen to other hands. Your steward has nothing left to steward, and your vassals have stopped writing. The men at the fire look at you and wait. Some of them remember the free company, and the road.

- **Take to the road again. A company needs no walls.**
  - Tooltip · Your clan is an adventurer company again: gives up any kingdom you still hold, and men not in a band leave.
  - Outcome · By morning the banners are furled and the wagons loaded. It feels like coming home.
- **Hold on. What was taken can be taken back.**
  - Tooltip · Your clan stays landed. You can still abandon your realm later from the Decisions tab.
  - Outcome · You send the men to sharpen their blades. There will be a reckoning.

## Rival adventurers

[Game XML](../src/LOA.Content/ModuleData/LOA/events/npc_adventurers.xml)

### Beaten to the Board

`loa:rival_took_contract` · Trigger `followup`

Word comes from {TOWN}: the work you were weighing on the contract board is gone. {RIVAL} and their company put their mark on it and rode out the same morning, by all accounts in very good spirits.

- **There is always more work.**
  - Tooltip · No effect.
  - Outcome · The boards will fill again. They always do.
- **Raise a cup to them. The roads are wide enough for two.**
  - Tooltip · +3 relation with {RIVAL}.
  - Outcome · You send word wishing them luck. If you ever need extra swords, they may remember it.
- **Remember the name. Next time, be faster.**
  - Tooltip · -5 relation with {RIVAL}. +3 party morale for 5 days.
  - Outcome · The men take it personally. They march a little harder for the next few days.

## Contract challenges

The relevant dilemma queues when you take a contract. The skill option grants 900 XP and +2 patron relation on success or costs 2 relation on failure. The other option leaves the contract terms alone.

[Game XML](../src/LOA.Content/ModuleData/LOA/events/contract-challenges.xml)

### The Wrong Seal

`loa:contract_challenge_criminal` · Trigger `followup`

One of {GIVER}'s runners has brought a wax seal taken from a customs clerk. The stamp is genuine. The name engraved on it belongs to a man who hanged last winter.

- **Work out whose seal the guards expect to see.**
  - Check · Roguery · Difficulty 85
  - Success · You spot the date scratched into the handle and send the runner back for the seal currently in use.
  - Failure · The runner burns the papers in sight of a lookout. Word reaches {GIVER}, and an armed party rides out after you.
- **Leave the seal and stick to the agreed plan.**

### A Map of Old Scars

`loa:contract_challenge_battle` · Trigger `followup`

{GIVER} has laid out a map with stones to mark the enemy. One village elder insists the stones are in the wrong places. He's the only one at the table who's seen the enemy move.

- **Hear the elder out and redraw the enemy's lines.**
  - Check · Tactics · Difficulty 75
  - Success · The elder remembers which side of the road the horsemen took. The positions fall into place once you turn the map around.
  - Failure · You build the plan around the wrong crossing. {GIVER} catches the mistake in front of everyone.
- **Take the original orders and ride.**

### Tracks in the Verge

`loa:contract_challenge_hunt` · Trigger `followup`

The trail marked for you in {TOWN} splits at a dry stream. There are fresh prints on both sides, but one set ends at the water's edge.

- **Read the tracks before calling your route.**
  - Check · Scouting · Difficulty 70
  - Success · The dry bank gives them away. They waded upstream before climbing out.
  - Failure · You follow the clearer prints and lose an afternoon at an empty camp. {GIVER} has to send a second guide.
- **Ride the route you were given.**

### A Merchant's Measure

`loa:contract_challenge_trade` · Trigger `followup`

At the weighhouse in {TOWN}, two merchants offer to handle your supplies. One quotes a better price, but none of the porters will touch his scales.

- **Test the merchants' weights and bargain from there.**
  - Check · Trade · Difficulty 70
  - Success · A thumb's worth of lead under the pan explains the low price. The other merchant backs your finding and agrees fair terms.
  - Failure · You challenge the honest merchant. The porters show you the false scale after the argument is over.
- **Keep to the original terms.**

### One Set of Orders

`loa:contract_challenge_escort` · Trigger `followup`

The people riding under your protection have heard three different marching orders. A veteran has already started saddling up, while the wagoners are still trying to find a place for the stragglers.

- **Get everyone together and put the route in your own words.**
  - Check · Leadership · Difficulty 75
  - Success · By the time you dismiss them, even the wagoners can repeat where the column stops if it gets scattered.
  - Failure · The argument turns into a roll call of old grievances. {GIVER} hears about the confusion before the column sets out.
- **Let each group keep to its assigned place.**

### The Courtesy Copy

`loa:contract_challenge_missive` · Trigger `followup`

Before you leave {TOWN}, {GIVER} asks to hear how you'll present the letter. Its recipient has taken offence at smaller things than a misplaced title.

- **Rehearse the introduction and ask about the recipient.**
  - Check · Charm · Difficulty 80
  - Success · You find a form of address that respects the office and leaves the family quarrel alone. {GIVER} smiles for the first time that morning.
  - Failure · You mention a title the recipient lost years ago. {GIVER} stops you before you can finish the sentence.
- **Let the seal speak for itself.**

### The Supply Track

`loa:contract_challenge_raid` · Trigger `followup`

A drover tells {GIVER} the enemy has shifted its supplies onto a track used by charcoal burners. The track describes a wide loop, and he can't say which part is still watched.

- **Walk the ground with the drover and check his account.**
  - Check · Scouting · Difficulty 90
  - Success · The ruts are fresh where the track climbs. From there you can see which turn the wagons took without going near the watchfires.
  - Failure · You follow the wrong branch and come back with a map of last month's route. {GIVER} is unimpressed.
- **Keep the route you were assigned.**

## New dilemma drafts

Copy this section for each dilemma you want to write.

### Working title

**When it happens and who is there**

**Opening text**

**Choices and outcomes**

- Choice 1
  - Outcome
  - Failure outcome, if the choice has a check
- Choice 2
  - Outcome

