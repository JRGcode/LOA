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
- [Trait decision dilemmas](#trait-decision-dilemmas)
- [Road encounters and perfume](#road-encounters-and-perfume)
- [Land skill and culture dilemmas](#land-skill-and-culture-dilemmas)
- [Naval dilemmas](#naval-dilemmas)
- [Culture town dilemmas](#culture-town-dilemmas)
- [Provisions and battle aftermath](#provisions-and-battle-aftermath)
- [Family, remembrance, and age](#family-remembrance-and-age)
- [A Sword for the Road](#a-sword-for-the-road)
- [In-game narrative check](#in-game-narrative-check)
- [New dilemma drafts](#new-dilemma-drafts)

## Travel

[Game XML](../src/LOA.Content/ModuleData/LOA/events/events.xml)

### A Washed-Out Ford

`loa:washed_out_ford` · Trigger `daily`

The guide stands at the water's edge with a stick in his hand, poking at the spot where he remembers the stepping stones. The river promptly takes the stick out of his grip. He clears his throat. The bridge is half a day away.

- **Rope the company together and try the ford.**
  - Check · Athletics · Difficulty 60
  - Success · They reach the other bank one rope at a time, soaked and shivering, but nobody is left behind.
  - Failure · The rope goes taut in the rushing water. Two packhorses are swept away and several men come out battered.
- **Use the bridge, however long it takes.**
  - Outcome · The company takes the long dry road and reaches the bridge without mishap.
- **Send riders to find a shallower crossing.**
  - Outcome · A rider returns to report a gravel bar an hour downstream. There is water scarcely to the knee.

### Snow in the Pass

`loa:snowbound_pass` · Trigger `daily`

Somebody has put a boot through the skin of snow over the track and disappeared up to the knee. The camp has to get its wagons and horses through that mess. At the far end of the line a man is trying to thaw a shovel handle over a fire.

- **Get every able hand digging.**
  - Check · Leadership · Difficulty 50
  - Success · The men work in their shirt sleeves despite the cold. The way is open by noon.
  - Failure · Snow fills the cutting almost as soon as the shovels clear it. Several men come back nursing frozen fingers.
- **Burn spare stores and wait for better weather.**
  - Outcome · Two days go by around the fires, with much gratitude for the warmth and less enthusiasm for the smaller meals.
- **Take a shovel yourself and break the trail at the head of the company.**
  - Outcome · The first man to take a second shovel joins you on the trail. By noon the rest have broken through, and your part in it becomes that day's story.

### The Wall of Sand

`loa:sandstorm` · Trigger `daily`

Your first warning is the scouts racing back with their coats wrapped around their heads. The second is the shadow. A wall of sand is rolling across the plain behind them and the sunlight is going out.

- **Find shelter behind the dunes.**
  - Check · Scouting · Difficulty 50
  - Success · Your scouts find a sheltered hollow. The company crouches there until the last of the storm moves past.
  - Failure · The hollow fills faster than expected. The men dig out their wagons and leave several water skins buried.
- **Close up the column and push through together.**
  - Outcome · At the other side the column has sore eyes and dry throats, but the road is clear ahead.

### Too Quiet a Road

`loa:roadside_ambush` · Trigger `daily`

The outrider puts two fingers to his lips. A bird should be singing in the hedgerow. He shows you the fresh horse tracks disappearing among the trees, then points to a little flash of metal.

- **Send your fighters around their rear and flush them out.**
  - Outcome · You catch them coming out of the trees on the wrong side of their own trap. They turn to fight in the open.
- **Find a way round without being seen.**
  - Check · Scouting · Difficulty 55
  - Success · Your scouts lead you around the ambush. Nobody among the waiting riders has seen the company disappear.
  - Failure · A rider on the slope sees the last wagon turn away. Shortly afterwards the band comes after you.
- **Put a wine cart where they can find it and take them while they drink.**
  - Outcome · By dusk they are singing. You come back with their horses and their silver, and not a man of yours hurt.

### Spoiled Stores

`loa:spoiled_stores` · Trigger `provisions_low`

"Captain, come and smell this." The quartermaster wishes he hadn't opened the last barrel. Maggots are moving on the salt pork, and flour in the next sack is crawling with weevils.

- **Cut everyone's ration until you can restock.**
  - Outcome · The sound grain goes further on smaller portions. The men can hear the ladle scrape the bottom of the pot.
  - Effects · 15% lower provisions use and −5 party morale for three days.
- **Send foragers out to find food.**
  - Check · Scouting · Difficulty 45
  - Success · They come back with game, roots and a stolen goose. Gain 5 provisions.
  - Failure · They come back empty-handed and footsore. Lose 3 party morale for two days.

### Lame Horses

`loa:lame_horses` · Trigger `daily`

The farrier lifts a cracked hoof into your hands so you can see exactly what days on stony ground have done to it. A third of the horses are limping now. The drivers are doing their best to keep the column moving.

- **Halt and let the farrier tend them.**
  - Check · Riding · Difficulty 40
  - Success · A lost day, but the horses will carry you on.
- **Sell the lame mounts at the next farm, even at a loss.**

## Camp

[Game XML](../src/LOA.Content/ModuleData/LOA/events/events.xml)

### A Stranger at the Fire

`loa:stranger_at_camp` · Trigger `daily`

The hooded traveller thanks you for the stew. After a while he asks if you're on speaking terms with any Vlandian lord. He can name one who swore a holy oath, took gold to break it and left good men dead. More importantly, he says he knows where to find proof.

- **"Come closer. Tell me the whole story."**
  - Tooltip · Starts the story The Oathbreaker's Debt.
  - Outcome · He leans in close. There was a witness, he says, who saw the oath sworn and saw it broken.
- **Send the stranger back to his own business.**
  - Outcome · He finishes his stew and goes without a word.

### Words Around the Fire

`loa:officers_quarrel` · Trigger `daily`

There is a knife on the table and {RIVAL} is standing over it. Someone has been talking about cowardice. A man at the fire is insisting he was talking about an entirely different fight, while the rest are getting up to clear the way.

- **Get between them and hear what happened.**
  - Check · Charm · Difficulty 50
  - Success · The knives go back in their sheaths. By morning they are laughing about it.
  - Failure · They hear you out, but the bad blood stays.
- **Have the two troublemakers flogged.**
  - Outcome · No one draws a knife in your camp again, though they look at you differently.
- **Remind them of the oath they took together.**
  - Outcome · They know you keep your own word. Shamed, they shake hands in front of the whole camp.

### Caught in the Night

`loa:deserters_caught` · Trigger `daily`

"Caught them before the horses got saddled." The sentry dumps a sack of company silver at your feet. Three men stand behind him in their travelling clothes. One will not take his eyes off the road.

- **Have them hanged before the assembled company.**
  - Outcome · No one else will try it soon.
- **Recover the silver and give them another chance.**
  - Outcome · They swear they will not run again, and the company sees a captain who forgives.
- **Let the three go.**
  - Outcome · They are gone by noon, with the silver.
- **Find out why they were running and pay off their debts.**
  - Outcome · Gambling debts to the quartermaster's cousin. You settle them, and the three would follow you into a fire now.

### Fever in the Tents

`loa:camp_fever` · Trigger `daily`

It is the fifth time someone has come for hot water today. The sick men are drenched with sweat and the soldier who brought the last bucket now has the same cough. Nobody is volunteering to take the next watch in that tent.

- **Put up a sick tent and tend them yourself.**
  - Check · Medicine · Difficulty 50
  - Success · Your sick tent begins to empty before the coughing spreads to the rest of the camp.
  - Failure · Every morning another group comes to the sick tent. Half the camp goes down before the fever burns itself out.
- **Leave the sick behind with food for a few days.**
  - Outcome · No more cases appear in the company after the sick are left at the roadside. One of the men left behind watches the last wagon go.
- **Boil the water, burn contaminated bedding and move upwind.**
  - Outcome · A cartload of bedding burns, and the tents are put up in cleaner air. The same five people are still sick, but nobody new joins them.

### A Challenge in the Ring

`loa:camp_wrestling` · Trigger `daily`

You are going past the practice ring when someone spots you and starts taking your name as a bet. The champion peels a shirt off, draws a line in the dirt with a boot and politely invites you to join him.

- **Step over the line.**
  - Check · Athletics · Difficulty 65
  - Success · The champion hits the dirt and immediately starts laughing. The crowd surges forward cheering.
  - Failure · You look up from the dirt to an arm offering to help you up. The men sound delighted either way.
- **Offer a purse for the winner.**
- **Let your people fight each other.**
  - Outcome · The crowd puts their wagers back down and goes on with the bouts.
- **Throw down silver and bet it on yourself.**
  - Check · Athletics · Difficulty 65
  - Success · You win the bout and gather the pot. The betting continues at the fire long after everyone is dressed again.
  - Failure · You lose the bout and watch the champion buy the company a round with your own wager.

### A Favour Asked

`loa:follower_request` · Trigger `daily`

{FOLLOWER} has waited until nobody else is at your table. A village at home is in trouble, they explain, and there is a family trying to get through the winter. They have been rehearsing the request and say the exact sum rather too quickly.

- **Give them the money as a gift.**
- **Advance it against their wages.**
- **"I'm sorry. I can't give everyone a loan."**
  - Outcome · They thank you rather formally and leave before you can say anything else.

## Artifact encounters

[Game XML](../src/LOA.Content/ModuleData/LOA/events/events.xml)

### A Name on the Blade

`loa:artifact_old_owner` · Trigger `settlement_entered`

An old soldier in the market grabs at your sleeve. He has just caught sight of a piece of your gear. He knew the person who wore it, or so he swears, and was apparently close enough to witness their death. He asks whether you have time for the story.

- **Buy him a drink and listen.**
- **Thank him for telling you and continue.**
  - Outcome · The old man keeps looking at the piece as you walk away. He says the former owner's name again to himself.

### A Claim on Your Gear

`loa:artifact_rival_claim` · Trigger `settlement_entered`

{CLAIMANT} comes straight at you in the street. "That belonged to my family!" A few people stop. The accusation concerns a famed piece you carry, and your accuser is very particular about how it was stolen and what you owe in return.

- **Stand your ground before the gathering crowd.**
  - Check · Charm · Difficulty 55
  - Success · Your accuser backs away in front of everyone. The bystanders have already started telling the story.
  - Failure · The crowd gathers around the claimant. You leave to several very well-informed shouts from people who never saw the original theft.
- **Offer payment for the family's loss.**
- **Ignore the accusation and walk on.**
  - Outcome · The person calls after you until you are too far down the street to hear.

### The Wandering Smith

`loa:wandering_smith` · Trigger `daily`

The travelling smith has hardly settled his donkey by the fire before taking an interest in your gear. He looks at several pieces in turn, giving little dissatisfied grunts. "I can do something about that lot, if you've enough light and coin."

- **Pay him for a night's repairs.**
- **Join him at the bellows and learn.**
  - Outcome · Your arms ache for the rest of the morning. You find yourself examining the way every blade in the camp was worked.
- **Give him a meal and let him rest.**
  - Outcome · The smith and the donkey are gone well before the morning fires are lit.

## Opportunities

[Game XML](../src/LOA.Content/ModuleData/LOA/events/events.xml)

### A Merchant in Need

`loa:merchant_in_need` · Trigger `daily`

The merchant stands in the road with the broken wheel in his hands. His guards have apparently made better use of their legs. "I'll pay you to get me to town. Or if you could just get the damned wheel back on..."

- **Get the wheel repaired and take the payment.**
  - Outcome · He pays generously, then makes you repeat the name of the company so he can tell people who helped him.
- **Seize the goods while he is undefended.**
  - Outcome · You ride off with a heavy purse and one loud witness to what happened.
- **Wish him luck and leave him to it.**
  - Outcome · The merchant's vocabulary improves considerably once you are back on the road.

### Dice in the Tavern

`loa:tavern_gambler` · Trigger `settlement_entered`

A gambler makes room for you at a table where three people have already emptied their purses. He rolls two dice over his knuckles. "Five hundred a throw. You're a captain, aren't you? Surely you've had worse odds than that."

- **Put five hundred down and play.**
  - Check · Roguery · Difficulty 55
  - Success · For once the dice give you just what you need.
  - Failure · His throw beats yours and he gathers the five hundred into his cup.
- **Watch his hands before making an accusation.**
  - Check · Roguery · Difficulty 60
  - Success · You catch him switching a die. The other customers throw him out and insist on buying you something to drink.
  - Failure · You watch every throw and see nothing you can prove. Accusing the man now would make you look like a sore loser.
- **Turn down the game.**
  - Outcome · He shrugs, rolls a die along the table and invites another player into your seat.

### Refugees on the Road

`loa:refugees_on_road` · Trigger `daily`

A wagon passes with a child's bed tied on top of it. The family behind says raiders burned their home and the others have lost theirs too. At the back of the procession some hungry young men slow down to stare at your armed company.

- **Share the company's food.**
  - Outcome · The families carry a share of the provisions on their wagons and bless your company as they leave.
- **Offer the willing young men a place in your ranks.**
  - Outcome · Several of the young men put down their bundles and fall in behind the baggage. At the next camp they seem considerably happier to be among armed people.
- **Keep your company on its own road.**
  - Outcome · The procession passes by. A few of the youngsters keep looking back.

### Picking the Field

`loa:battlefield_spoils` · Trigger `battle_won`

The fighting has stopped and the battlefield is full of people looking for something. A soldier calls you over to a dead enemy officer. There is a heavy purse at his belt and a fine signet on a hand already stiffening in the cold.

- **Take the purse and the signet.**
  - Outcome · The purse is full and the signet looks like work a buyer will pay well for.
- **Send the ring home to the officer's family with news of his death.**
  - Outcome · A messenger takes the ring and directions to the captain's family. The story of your courtesy will reach them with it.
- **Leave the purse and have the wounded enemies treated.**
  - Outcome · The enemy wounded are brought among your own patients. The surgeon needs more bandages and food, and the living prisoners know who made that decision.

### A Grateful Patron

`loa:contract_bonus` · Trigger `settlement_entered`

The messenger gives you a minor noble's sealed letter. Apparently your last job has been causing talk in several households, and one of them would like your company on its own business. The messenger stands ready to take a reply about your price.

- **Quote a high price and hold to it.**
  - Check · Trade · Difficulty 50
  - Success · The reply comes back accepting your price and offering a retainer straight away.
  - Failure · The next messenger is on his way to a cheaper company.
- **Agree to a fair fee and ask for an introduction at court.**
  - Outcome · The fee is modest. The noble sends word about you to several households that might have work.

## Oathbreaker

[Game XML](../src/LOA.Content/ModuleData/LOA/events/events.xml)

### I Was There

`loa:ob_witness_talk` · Trigger `followup`

At the name {OATHBREAKER}, {WITNESS} pushes their cup away.

"I was there. I saw the oath, and I saw the gold three days later."

They keep glancing toward the door. Years of keeping quiet have not made the prospect of telling the story any easier.

- **Promise them protection if they testify.**
  - Check · Charm · Difficulty 50
  - Success · They agree to tell the same account before a lord with your company standing behind them.
  - Failure · The witness tells you in confidence, then insists their name is never to appear in it.
- **Pay for the full details and their continued silence.**
- **Take whatever they will tell you.**
  - Outcome · It is enough of an account to confront the lord with, though you still wish you knew who would stand as witness.

### Name What You Want

`loa:ob_confrontation` · Trigger `followup`

{OATHBREAKER} lets you finish your account of the oath, the dead men and the gold. The lord has been turning a cup between both hands.

"Very well. You've come all this way. Name what you want."

- **"There is a price for my silence."**
  - Tooltip · The lord must find the gold. Keep the pressure on for a few days.
- **"You will answer for it with your life."**
  - Tooltip · The lord will send their retinue after you. Beat it.
- **"I want the truth told. Keep your money."**
  - Tooltip · Needs the witness to have sworn to it.
  - Outcome · You leave with the lord shouting abuse behind you. Now you have a story to tell anyone at court who will hear it.

### A Purse in the Dark

`loa:ob_payment` · Trigger `followup`

After nightfall a hooded rider finds the camp and drops a purse so heavily that everybody near the sentry turns. He looks at you and repeats the message exactly as he learned it. "From {OATHBREAKER}. This is the last of it."

- **Take the promised payment.**
  - Outcome · You count the promised gold. The rider watches every coin and waits to see if you have another demand.
- **"Tell your master this is a first installment."**
  - Outcome · The rider leaves without a reply, and you order the sentries to stay especially alert.

## Artifact commissions

[Game XML](../src/LOA.Content/ModuleData/LOA/events/artifact_commissions.xml)

### A Road Cut Off

`loa:commission_pass` · Trigger `followup`

The last page of {TRAVELER}'s letter is smeared. A crossing has been washed away, and the guides want danger pay for a route away from the flood. There is also an old trail a little way upriver, which nobody in the party has yet tried.

- **Send 3,000 gold and tell them to hire the guides.**
  - Tooltip · Improves the expedition's chance of a higher-quality artifact.
  - Outcome · The guides lead the expedition around the flood with the supplies intact.
- **Trust {TRAVELER} to scout the old trail.**
  - Check · Scouting · Difficulty 85 · traveler
  - Tooltip · Success greatly improves the expedition's prospects. Failure worsens them.
  - Success · The old trail gets them through ahead of the other travelers.
  - Failure · A bank gives way above the trail. They escape, but lose supplies and time.
- **Have them wait for the flood waters to fall.**
  - Tooltip · Worsens the expedition's chance of a higher-quality artifact.
  - Outcome · By the time the ford opens, the best leads have gone cold.

### A Broker's Price

`loa:commission_bargain` · Trigger `followup`

{TRAVELER} has sent a copy of a broker's terms. The man knows where the old estate records are kept and will part with his best leads for an extravagant fee. {TRAVELER} thinks he might listen to a more interesting offer from you.

- **Send the requested 5,000 gold.**
  - Tooltip · Improves the expedition's chance of a higher-quality artifact.
  - Outcome · The broker opens the ledger and marks the most promising estate.
- **Write a trade offer the broker might accept.**
  - Check · Trade · Difficulty 100
  - Tooltip · Success greatly improves the expedition's prospects. Failure worsens them.
  - Success · The broker agrees to exchange records for introductions to your contacts.
  - Failure · The broker tears up the letter and turns the expedition away.
- **Have {TRAVELER} use the public records.**
  - Tooltip · Worsens the expedition's chance of a higher-quality artifact.
  - Outcome · The public records point to estates that have already been picked over.

### The Last Lead

`loa:commission_cache` · Trigger `followup`

{TRAVELER}'s letter describes finding one last promising cache on the road home. A recent rockfall left the expedition frightened. "They are all packed," the letter says. {TRAVELER} would have to persuade them to stay for one more search.

- **Ask {TRAVELER} to give the crew a reason to keep digging.**
  - Check · Leadership · Difficulty 95 · traveler
  - Tooltip · Success greatly improves the expedition's prospects. Failure worsens them.
  - Success · The crew rallies and discovers the finest pieces in the cache.
  - Failure · The crew scatters before the search is complete. The last lead goes to waste.
- **Bring the expedition home with what it already has.**
  - Tooltip · Worsens the expedition's chance of a higher-quality artifact.
  - Outcome · The expedition packs what it has and leaves the cache to others.

### The Expedition Returns

`loa:commission_return` · Trigger `followup`

{TRAVELER} finally unwraps the expedition's prize. There is already a man interested in buying it. The expedition waits to see if you think the piece was worth all those miles.

{ARTIFACT} · {RARITY}

{DESCRIPTION}

{BONUSES}

- **Keep the piece.**
  - Outcome · {ARTIFACT} is stored in your collection.
- **Sell for {PRICE} gold**
  - Outcome · The buyer takes {ARTIFACT} and pays you {PRICE} gold.

## Varek

[Game XML](../src/LOA.Content/ModuleData/LOA/events/varek.xml)

### The Exile's Road

`loa:varek_intro` · Trigger `followup`

Before dawn, Varek is awake and counting voices around the company fire. He remembers another early morning, the wheels of his father's cart passing out through Tyal's gates for the last time. Men have given him a road back, some for his name and most for the silver he promised them.

He will need more of both to reclaim the town. There is an old jarl in Varcheg who owes his father a life. Time to ask Haldvar how well he remembers it.

- **Stand at the fire and swear to take Tyal or die trying.**
  - Tooltip · Your company's morale rises for a time.
  - Outcome · The men roar. One of them bangs his shield until the horses stamp.
- **Keep the thoughts to yourself and plan the journey to Varcheg.**
  - Tooltip · You find a little more coin than you thought you had.
  - Outcome · By the time the fire is out, you know the road to Varcheg and what it will cost.

### Haldvar's Hall

`loa:varek_allies` · Trigger `followup`

Jarl Haldvar has had a long time to grow old. His hall is still cold enough to see your breath.

"Omor," he says when you mention the oath. "Your father pulled me off the ice. I'd be a sorry man if I forgot it."

He settles back into the chair. "Well. Have you heard about the Grey Wolves? Another company has been asking every question about Tyal that you're asking."

- **"Then remember his life when I ask for your help."**
  - Tooltip · Haldvar's huscarls drill your men for two months: fewer of them die in battle.
  - Outcome · Haldvar sighs and nods. His huscarls will drill your men, and his name will open doors.
- **"Give me your help and I'll give you a share of Tyal's tolls."**
  - Tooltip · Haldvar lends you gold against the claim.
  - Outcome · 'Tolls I understand,' Haldvar says, and sends for his steward.
- **Ask the Varcheg elders to come and speak for your claim.**
  - Check · Charm · Difficulty 40
  - Tooltip · A Charm check. If it works, Varcheg's people warm to you, and a notable who speaks for you gains standing.
  - Success · By evening the elders are telling Haldvar what he owes your father. He laughs, and gives in.
  - Failure · The elders listen politely and go home. Haldvar gives you a bed for the night, and nothing more.
- **Thank Haldvar and settle the matter yourself.**
  - Outcome · Haldvar looks almost relieved. He wishes you luck, and means it.

### The Grey Wolves

`loa:varek_rival_word` · Trigger `followup`

A shepherd climbs down from the slope to wave you over. "Are you the Sturgian with the old axe? Some riders asked after you yesterday. Their captain had a grey pelt over the shoulder and plenty of silver for good answers." He points along the valley behind your column.

- **Turn the company to meet the riders.**
  - Tooltip · Beat the Grey Wolves before they give up the hunt.
  - Outcome · You give the shepherd a coin and set your men in order.
- **Find ground where you can choose how to fight them.**
  - Tooltip · Your men rest and dig in: morale rises for a few days. Beat the Grey Wolves before they give up the hunt.
- **Use the fence's information and strike their camp before dawn.**
  - Tooltip · Shown because the fence sold out the Grey Wolves. Fewer of your men die in battle for ten days.
  - Outcome · You know their camp, their sentries and their watchword. They don't know you're coming.
- **Take position at the ford the scout found.**
  - Tooltip · Needs the Grey Wolves' trail found. Your men see further across the map for ten days.
  - Outcome · From the ridge above the ford you will see them long before they see you.

### The Price of Tyal

`loa:varek_choice` · Trigger `followup`

Among the Grey Wolves captain's belongings lies a letter from a merchant house in Varcheg. It offers more gold than your father earned in a lifetime, to whoever will sell the claim on Tyal.

One of the men beside you sees the figure and calls for another to look at it. They start making guesses about what each man's share might be. You fold the letter.

- **Burn the offer and lead the company to Tyal.**
  - Tooltip · Travel to Tyal and make your claim at its gates. The town, and great renown, if you get there.
  - Outcome · The letter curls in the fire. Nobody says a word, but nobody leaves, either.
- **Sell the claim and take the merchants' gold.**
  - Tooltip · The chain ends: you gain a great deal of gold and lose some renown.
  - Outcome · You sign your father's name for the last time.

### The Gates of Tyal

`loa:varek_tyal_gates` · Trigger `followup`

The old cartway into Tyal still carries the crack in its lintel. You know the spot from the back of your father's cart and have pictured riding beneath it often enough on the road. People are coming out from their houses now. Someone points to the company banner with its old axe and calls over a neighbor.

- **Ride to the square and announce your father's name and your own.**
  - Outcome · An old woman calls your grandfather's name. Then another voice, and another.
- **Raise the company's banner where the whole town can see it.**
  - Outcome · By evening the square is full, and the town's lord has sent to ask what you want.
- **Hold up your grandfather's axe above the gate where he fell.**
  - Tooltip · Shown while Tyal's Due is equipped. Great prestige.
  - Outcome · The old ones know that axe. One of them weeps. The square goes quiet, then roars.
- **Buy a feast for the hungry townsfolk in your father's name.**
  - Tooltip · Shown while Tyal's loyalty is low. Costs 1500 denars: Tyal's loyalty and food rise.
  - Outcome · Roast oxen in the square, and ale until the barrels ring hollow. Nobody will forget whose name was toasted.

## Realm loss

[Game XML](../src/LOA.Content/ModuleData/LOA/events/landing.xml)

### Lands Lost

`loa:realm_lost` · Trigger `followup`

You receive the last report in camp. The remaining walls have been taken, and the stewards and vassals have stopped sending letters. After supper somebody begins packing a saddle bag in the old manner. Others look to the captain who led a company on the roads long before it held a town.

- **"Pack the wagons. We'll take to the road again."**
  - Tooltip · Your clan is an adventurer company again: gives up any kingdom you still hold, and men not in a band leave.
  - Outcome · By morning the banners are furled and the wagons loaded. It feels like coming home.
- **Gather the men. There is land to retake.**
  - Tooltip · Your clan stays landed. You can still abandon your realm later from the Decisions tab.
  - Outcome · You send the men to sharpen their blades. There will be a reckoning.

## Rival adventurers

[Game XML](../src/LOA.Content/ModuleData/LOA/events/npc_adventurers.xml)

### Beaten to the Board

`loa:rival_took_contract` · Trigger `followup`

The news from {TOWN} arrives with an irritating amount of good cheer. The job you had been weighing up on the board now carries {RIVAL}'s mark. Their company left that morning and, according to the messenger, bought the first round before they rode out.

- **Find another job.**
  - Tooltip · No effect.
  - Outcome · The boards will fill again. They always do.
- **Send them your good wishes.**
  - Tooltip · +3 relation with {RIVAL}.
  - Outcome · You send word wishing them luck. If you ever need extra swords, they may remember it.
- **Remember who beat the company to it.**
  - Tooltip · -5 relation with {RIVAL}. +3 party morale for 5 days.
  - Outcome · The men take it personally. They march a little harder for the next few days.

## Contract challenges

The relevant dilemma queues when you take a contract. The skill option grants 900 XP and +2 patron relation on success or costs 2 relation on failure. The other option leaves the contract terms alone.

[Game XML](../src/LOA.Content/ModuleData/LOA/events/contract-challenges.xml)

### The Wrong Seal

`loa:contract_challenge_criminal` · Trigger `followup`

One of {GIVER}'s runners puts down a customs seal. It is an excellent forgery except for a rather serious detail: the genuine stamp was made for a clerk who hanged last winter. "Will that do?" the runner asks, already reaching for his cloak.

- **Find out which seal the guards actually use.**
  - Check · Roguery · Difficulty 85
  - Success · You find an old date scratched into the handle. The runner goes away to fetch the seal that the living clerk still uses.
  - Failure · The runner burns the papers in sight of a lookout. Word reaches {GIVER}, and an armed party is already saddling up.
- **Stick to the original plan.**

### A Map of Old Scars

`loa:contract_challenge_battle` · Trigger `followup`

{GIVER} moves a stone on the map. The village elder shakes his head and puts it back. Everyone else at the table has started losing patience with the man, although he is the only one there who actually saw the enemy move.

- **Ask the elder to show you exactly what he saw.**
  - Check · Tactics · Difficulty 75
  - Success · The elder points out a bend that the map has neglected to show. Turned around, the enemy positions make sense at last.
  - Failure · You mark the wrong crossing and begin explaining your plan. {GIVER} corrects you before the elder can speak.
- **Take the orders and ride.**

### Tracks in the Verge

`loa:contract_challenge_hunt` · Trigger `followup`

The directions you received in {TOWN} end at a dry stream. There are fresh prints on each bank, but following one set brings you right to the water's edge with no obvious sign of anybody climbing out again.

- **Stop and read the tracks.**
  - Check · Scouting · Difficulty 70
  - Success · You find the fresh prints where the men climbed out above the stream. They had walked upstream to break their trail.
  - Failure · You spend the afternoon following the clearest tracks to an empty camp. {GIVER} has to send another guide.
- **Follow the assigned route.**

### A Merchant's Measure

`loa:contract_challenge_trade` · Trigger `followup`

"Don't put that sack on his scale," a porter whispers to you at the weighhouse in {TOWN}. Two merchants have offered to supply your company. One is considerably cheaper than the other, and none of the men will go near his weights.

- **Ask for a demonstration of the two sets of scales.**
  - Check · Trade · Difficulty 70
  - Success · A little weight of lead sits hidden under one pan. The other merchant shows the porters your discovery and bargains on the sound scales.
  - Failure · The porters finally show you the false scale after you've accused the wrong merchant. It is an uncomfortable finish to the negotiation.
- **Keep the terms you agreed on.**

### One Set of Orders

`loa:contract_challenge_escort` · Trigger `followup`

A veteran is saddling up. The wagoners insist they were told to stay until the second bell. A straggler has been sent to an entirely different part of town. People keep pointing to orders they received from three separate mouths.

- **Call them together and give everybody the same instructions.**
  - Check · Leadership · Difficulty 75
  - Success · Before the wagoners go back, you ask a few to repeat the route. Even the last straggler knows which halt to aim for.
  - Failure · Each group can remember some past disagreement. {GIVER} hears about the confusion before the company sets out.
- **Leave the groups in their assigned places.**

### The Courtesy Copy

`loa:contract_challenge_missive` · Trigger `followup`

At the gate of {TOWN}, {GIVER} takes the letter back from you for an instant. "Tell me how you're going to introduce yourself." The person you're carrying it to holds grudges over titles most people have never heard of.

- **Rehearse the introduction and ask about those titles.**
  - Check · Charm · Difficulty 80
  - Success · You find the wording that gives the office its due without mentioning the old family feud. {GIVER} approves the introduction.
  - Failure · The title you use was taken away from the recipient years ago. {GIVER} cuts you off at the very first words.
- **Trust the letter and its seal.**

### The Supply Track

`loa:contract_challenge_raid` · Trigger `followup`

The drover draws a loop through the hills for {GIVER} using a stick in the dust. Charcoal burners use the back track, and apparently enemy wagons have started doing the same. He can remember every turn of the road except the one where the guards still stand.

- **Walk the track with him and check the route.**
  - Check · Scouting · Difficulty 90
  - Success · The wagon wheels left fresh ruts on the climb. You see the turn they made without getting close enough to be spotted at the watchfires.
  - Failure · The trail you surveyed led to last month's supply route. {GIVER} is disappointed in what you bring back.
- **Keep to the route you were given.**

## Trait decision dilemmas

[Game XML](../src/LOA.Content/ModuleData/LOA/events/trait_decisions.xml) · [Writing rank gates and XP outcomes](modding-guide.md#43-leveled-traits-in-dilemmas)

### A Blunted Blade

`loa:decision_practice_at_arms` · Trigger `followup`

The quartermaster tosses you a practice sword. The company's best swordsman has given you an hour of his time. He draws a line with his boot in the mud and asks how you prefer to begin.

- **Take him at full speed.**
  - Check · OneHanded · Difficulty 65
  - Success · You finally catch the turn of his wrist. On the next pass his blade strikes nothing but air.
  - Failure · You spend more time fishing your sword out of the mud than holding it.
- **Have the apprentices demonstrate their worst guard.**
  - Outcome · You find a flaw all three share, and fix your own footwork while you show them theirs.
  - Trait gate · `loa:arms_veteran` · Rank 1
- **Study his technique from the fence.**
  - Outcome · You let another soldier take your place and study how the champion moves.

### The Last Milestone

`loa:decision_survey_old_roads` · Trigger `followup`

The old milestone is nearly horizontal. One guide swears the road followed the ridge, the other points beneath the hill. They will be arguing until supper unless somebody finds where the builders laid the roadbed.

- **Climb the ridge and look for the old roadbed.**
  - Check · Scouting · Difficulty 70
  - Success · A line of dressed stone leads you to a crossing firm enough for wagons.
  - Failure · The stonework leads to a quarry. You spend the rest of the morning retracing your steps.
- **Follow the drainage cuts the road builders left behind.**
  - Outcome · The drains give the road away where the paving is gone. You sketch the safest approach for the drivers.
  - Trait gate · `loa:roadwise` · Rank 1
- **Mark where the trail ends and turn around.**
  - Outcome · You leave a cairn so no one follows the broken track by mistake.

### Two Names on the Crate

`loa:decision_settle_market_dispute` · Trigger `followup`

"Mine," says the cooper. The dyer puts down a receipt with the same claim on it. The watchman has been tapping his staff on the gate stones and would like a much shorter argument than the one the merchants have planned.

- **Hear them both and ask who witnessed the sale.**
  - Check · Charm · Difficulty 70
  - Success · You find the porter who switched the marks. Both merchants leave with what they paid for.
  - Failure · The cooper walks out. The watch takes the crate until a magistrate can hear the case.
- **Set a price both would accept and let them trade for it.**
  - Outcome · The dyer takes the goods, the cooper takes his money, and the watchman sits back down.
  - Trait gate · `loa:silver_tongue` · Rank 1
- **Leave it to the town watch.**
  - Outcome · The watchman waves you on and sends for a clerk.

### The First Rank

`loa:decision_lead_vanguard` · Trigger `followup`

The lane is barely wide enough for a shield. When the sergeants run the first file through it, the men behind lose their footing and run into each other. The company has a choice about who should lead the next attempt.

- **Take the first shield yourself.**
  - Outcome · The men follow your pace. Once the first gap opens, the whole line knows when to push.
- **Have the sergeants rehearse the crossing with every file.**
  - Outcome · By evening even the least experienced file knows where to stand when the lane narrows.
- **Rotate the lead file on a hand signal.**
  - Outcome · Every file learns the pace. The strong make space for the wounded before anyone falls behind.
  - Trait gate · `loa:arms_veteran` · Rank 3

### A Book With Two Uses

`loa:decision_publish_company_chronicle` · Trigger `followup`

The clerk sets the company chronicle beside a pile of copied maps. There is apparently enough material here to interest the scouts and the sort of patrons who enjoy stories over dinner. The question is who should get the first books.

- **Put the maps in every scout's hands.**
  - Outcome · Soon every guide carries a copy, with corrections added at each new crossing.
- **Put the story in front of patrons.**
  - Outcome · The book passes between households. It always comes back to the company better known than before.
- **Print a short roadbook and circulate the full chronicle.**
  - Outcome · The scouts get a pocket guide. Patrons get the account with every crossing and skirmish intact.
  - Trait gate · `loa:roadwise` · Rank 3

### A Place at the Table

`loa:decision_convene_patron_council` · Trigger `followup`

The last patron takes a seat after dark. You have everyone's attention for the last few hours of lamplight, and a council that might agree to better pay for the company or give its name to people willing to hire it.

- **Get them to sign a fair schedule of rates.**
  - Outcome · The signed schedule takes some of the haggling out of future work.
- **Ask them to speak for your company to their peers.**
  - Outcome · Each puts their seal to a letter you can carry to the next commission.
- **Offer to be judged on both price and delivery.**
  - Outcome · They sign a modest increase and agree to mention the company whenever a hard job needs doing.
  - Trait gate · `loa:silver_tongue` · Rank 3

## Road encounters and perfume

[road_encounters.xml](../src/LOA.Content/ModuleData/LOA/events/road_encounters.xml) · [perfume.xml](../src/LOA.Content/ModuleData/LOA/events/perfume.xml)

### Terms at the Tavern

`loa:wanderer_duel` · Trigger `settlement_entered`

{CHALLENGER} has been showing off a practice weapon at the tavern. They have watched your company come in and are happy to offer you a bargain. Pay their usual hiring fee, or prove yourself in a contest on their terms and obtain their oath for nothing.

- **Accept their challenge.**
  - Check · OneHanded TwoHanded Polearm Bow Crossbow Throwing · Difficulty 55 minimum. Uses the opponent's strongest listed skill.
  - Success · The people watching call the contest in your favour. {CHALLENGER} puts the practice weapon away and asks when your company musters.
  - Failure · {CHALLENGER} wins and helps you up. You do not receive a second offer.
- **Offer a contest with practice swords.**
  - Outcome · {CHALLENGER} lowers the practice sword and gives the promised oath to your company.
- **Pay the usual fee.**
  - Outcome · {CHALLENGER} counts the hiring fee and carries their kit into your camp.
- **Refuse and leave them at the tavern.**
  - Outcome · Someone asks what a captain with so many men is afraid of. Your company hears the question repeated at supper.

### Wax on Every Box

`loa:mystery_wares` · Trigger `daily`

The hawker spreads three boxes across a mule's saddlebags, all wearing exactly the same wax seal. You may choose one for the same price as any of the others. When you reach for a lid, the hawker catches it. "After you pay, captain."

- **Judge the weight and packing of the boxes.**
  - Check · Trade · Difficulty 75
  - Success · The heavy little box contains silver worked with a good deal of care, wrapped in the remains of cloth.
  - Failure · The weight turns out to be the packing around a rather ordinary charm.
- **Mention the old customs mark and watch which box the hawker protects.**
  - Check · Roguery · Difficulty 95
  - Success · As soon as you mention the mark, the hawker checks the far saddlebag. Your choice contains a blade wrapped in an old military cloak.
  - Failure · The hawker denies ever having left the district. When you open your box, it contains a plain little charm.
- **Keep your money and let the hawker pass.**

### Search for {MISSING}

`loa:mountain_missing_companion` · Trigger `daily`

At the halt someone asks when {MISSING} last rode past the baggage. There was a fall of loose stone in the pass, and a rider heard a horse whinny from the scree. Now the cloud has closed in and you cannot see very far up the track.

- **Follow the new shale before you lose the trail.**
  - Check · Scouting · Difficulty 80
  - Success · You spot {MISSING} beneath the shale with their horse. There is an old path down by which you lead both to camp.
  - Failure · The trail leads to a drop. Going around it takes time, by which point {MISSING} has come limping back below you.
- **Lead a roped search party onto the slope.**
  - Check · Athletics · Difficulty 85
  - Success · A shout comes from beneath a ledge. You can lower the rope and draw {MISSING} up.
  - Failure · A boulder shifts and puts two searchers on the rocks. The others bring everyone back, with {MISSING} helping the last injured man.
- **Light fires for the missing companion and wait.**
  - Outcome · {MISSING} sees the light after dark and limps into camp with an injured leg.

### A Scent of the Road

`loa:scent_of_the_road` · Trigger `settlement_entered`

Your groom takes a discreet step backwards when you hand over the reins. "Captain, have you considered seeing a perfumer?" They recommend getting a bottle that seals before you go looking for anything to put in it.

- **Have a fine stoppered bottle made.**
  - Outcome · The stopper seats with a squeak. The oil will stay in even if your saddle rolls over.
- **Buy a plain bottle and check the cork.**
  - Outcome · It will do, provided you keep it upright.
- **Put it off until you've had a bath.**

### The Carrier Oil

`loa:perfume_oil` · Trigger `followup`

The perfumer holds two strips of linen out to you. You can smell the cooked nuts from the cheaper oil immediately. The pale one barely smells at all. "Your choice, captain. Whatever you add will have to live with that."

- **Buy the pale first pressing.**
  - Outcome · It sinks into the cloth without leaving a trace of its own.
- **Use the oil already in camp.**
  - Outcome · The perfume will have something else to compete with.
- **Stop the expense here.**

### The Heart of the Scent

`loa:perfume_heart` · Trigger `followup`

The cloth comes off the perfumer's bowls. One holds bruised herbs with a familiar, dry scent. The other is full of fresh petals that have scented the whole doorway. The perfumer waits for you to point.

- **Choose the orange blossoms and rose petals.**
  - Outcome · The petals come wrapped in a damp cloth, cool to the touch.
- **Use dried lavender and cedar.**
  - Outcome · A familiar scent, and there is plenty of it.
- **Put the bowls aside and leave.**

### What Remains at Dusk

`loa:perfume_fixative` · Trigger `followup`

The perfumer has been explaining why a scent disappears by supper. From a folded paper comes the tiniest grain of ambergris you've seen, at a price that makes the jar of local resin on the shelf look appealing.

- **Pay for the imported fixative and bottle the blend.**
  - Outcome · The perfumer shows you how little to use. It will last a long time.
- **Finish it with the local pine resin.**
  - Outcome · The resin is sharp at first. The warmth of your hand takes the edge off.
- **Give up on the unfinished scent.**

## Land skill and culture dilemmas

[skill_and_culture_dilemmas.xml](../src/LOA.Content/ModuleData/LOA/events/skill_and_culture_dilemmas.xml)

### The Bent Crank

`loa:vlandian_winches` · Trigger `daily`

The Vlandian crossbow crew has built a winch large enough to lift its heaviest pavise, and are remarkably proud of it. A new recruit goes to crank the handle. It folds beneath his weight. One of the crew turns to you. "Well. Have you a stronger idea?"

- **Test the weapon with its own spanning tool.**
  - Check · Crossbow · Difficulty 65
  - Success · The spanning hook fits the notch where their improvised lever slipped. The crew brings the recruits over to see the correct method.
  - Failure · The hook jumps and takes the string off with it. Somebody goes looking for a spare.
- **Brace the frame and move the pivot.**
  - Check · Engineering · Difficulty 75
  - Success · A new recruit winds the load up steadily with one hand after you move the pivot.
  - Failure · The timber splits along the grain and the carpenters pick through the useful pieces.
- **Stop the experiment and assign spares by squad.**
  - Check · Steward · Difficulty 85
  - Success · The arms keeper produces enough working equipment for the recruits to take turns.
  - Failure · A promising crate on the roll turns out empty when the quartermaster opens it.
- **Leave them to their experiment.**

### A Bow from Living Ash

`loa:battanian_ash_branch` · Trigger `daily`

Two Battanian hands have put a fresh ash stave over the dying fire and are arguing about whether to spend the last straight seasoned billets. They have a bent old bow to demonstrate their problem, and a rather optimistic idea of how much green wood bends.

- **Test the old stave under a light draw.**
  - Check · Bow · Difficulty 65
  - Success · A light draw exposes the twist. They set aside the bent part and save the straight half of the new wood.
  - Failure · The old stave breaks in your hands before the demonstration can begin.
- **Split the seasoned billet with one clean stroke.**
  - Check · TwoHanded · Difficulty 75
  - Success · The seasoned billet parts cleanly. Even the offcuts will make usable practice blades.
  - Failure · The old dry wood splinters through the middle.
- **Set the green piece aside and make a jig for it.**
  - Check · Crafting · Difficulty 85
  - Success · The green piece dries evenly in the jig, saving the wood along the intended grip.
  - Failure · The pressure of the new jig spoils the grain before it can dry.
- **Let the fletcher settle it.**

### Doors across the Ice

`loa:sturgian_river_doors` · Trigger `daily`

"Mind his leg!" The Sturgian drover has unhinged two doors from the wayhouse. The packer lies across one of them and is trying to help tie the ropes with stiff hands. The people by the frozen stream are losing daylight.

- **Cut a straight pull-bar from the nearest sapling.**
  - Check · TwoHanded · Difficulty 65
  - Success · The sapling makes a straight pull-bar. The improvised sled draws over the snow without jarring the injured man.
  - Failure · It splits as soon as the first group takes the strain.
- **Set the packer's leg before anyone pulls.**
  - Check · Medicine · Difficulty 75
  - Success · Once his leg is splinted, the packer manages to talk his friends through the crossing.
  - Failure · The sled tilts and the splint comes loose. The others have to carry him the last stretch.
- **Lash the doors in a wide sled and test the weight.**
  - Check · Engineering · Difficulty 85
  - Success · The two doors spread the weight evenly and carry even the heaviest kit over the crust.
  - Failure · One lashing works loose and a sack of rations goes into the stream.
- **Let the rescuers choose their own way across.**

### Three Troublesome Horses

`loa:khuzait_remount_line` · Trigger `daily`

The Khuzait rider points to three troublesome horses. One has been pulling against everybody's hands, another shies at any sound and the third simply refuses to ride beside the others. "They'll be fine once we teach them. Which one would you start with?"

- **Ride the nervous mare first and keep her on the turn.**
  - Check · Riding · Difficulty 65
  - Success · The men see where the mare is bracing as you keep her turning. She settles and they take up the reins again.
  - Failure · She catches the bit and sends the remount line scattering.
- **Demonstrate the drill from a calm horse before switching mounts.**
  - Check · Bow · Difficulty 75
  - Success · The young horses follow the drill from a calm mount and stop shying at the string.
  - Failure · An arrow hits a post behind the horses. A good part of the morning goes to rounding them up.
- **Split the outriders into pairs and stagger their practice.**
  - Check · Tactics · Difficulty 85
  - Success · The quieter horses give the timid ones something to follow. All the pairs make it round.
  - Failure · Two pairs meet head-on. Before they have sorted the horses out, the morning has gone.
- **Leave the riders to their remounts.**

### Something at the Bottom

`loa:aserai_cistern` · Trigger `daily`

Something clatters deep in the old Aserai cistern. The well keeper peers down, listening to water at the bottom. "Chain's gone. Cup might still be on it. If anybody knows how to get it back, I'd be delighted to hear it."

- **Count the skins and ration a draw before sending anyone down.**
  - Check · Steward · Difficulty 65
  - Success · The skins and their draw allowance will get everyone to the next well, with some left for the slowest hands.
  - Failure · Two supposedly full skins prove to be leaking into the sand.
- **Make a small windlass from the saddle frame.**
  - Check · Engineering · Difficulty 75
  - Success · The cup comes up steadily on the winding bar without the rope cutting itself on the stones.
  - Failure · The rope sticks between the stones. You never get it free without cutting it.
- **Cast a weighted line through the ring below.**
  - Check · Throwing · Difficulty 85
  - Success · Your second throw catches the ring. The keeper pulls the chain and cup into the light.
  - Failure · The weight knocks the ring loose, taking the borrowed line along with it.
- **Leave the keeper with the well.**

### The Last Watch Bell

`loa:imperial_watch` · Trigger `daily`

A retired Imperial corporal holds his old watch bell under one arm. He has chalked out the approach to a gate for your recruits, and is already yelling at someone whose feet have crossed. "Show me how you'd cover the flank, then."

- **Take the corporal's shield and work through the opening drill.**
  - Check · OneHanded · Difficulty 65
  - Success · At the third pass the corporal finally gives ground. The men try your change of footing after supper.
  - Failure · The corporal gets the shield rim under your chin. He brings you water and enjoys telling the recruits about it.
- **Set a spear across the approach and show the second rank where to stand.**
  - Check · Polearm · Difficulty 75
  - Success · The second rank comes into position without their spear shafts crossing.
  - Failure · Two men tangle their spears so badly they land on top of each other.
- **Post a reserve where it can watch both approaches.**
  - Check · Tactics · Difficulty 85
  - Success · The fresh file is in sight of both entrances and reaches either before the first file loses the gate.
  - Failure · The reserve never sees the signal. The corporal has to ring his own bell.
- **Leave the corporal to drill the men.**

### A Bent Tang

`loa:bent_tang` · Trigger `daily`

"Feels like it's trying to escape," complains the guard, demonstrating a sword that twists in their hand. The armourer has the grip in one hand and is getting ready to hammer the bent tang over the cook's poor little fire.

- **Strip the grip and work the tang over even heat.**
  - Check · Crafting · Difficulty 65
  - Success · The reworked grip sits straight. The armourer keeps the old fittings for another job.
  - Failure · The first rivets fail the fitting and you have to replace them before the sword stays true.
- **Try a replacement grip against a shield edge.**
  - Check · OneHanded · Difficulty 75
  - Success · The guard puts down the balanced sword with a grin. At last the wrist no longer has to compensate for the bend.
  - Failure · The leather tears at the first strike and the guard goes back to the armourer's bench.
- **Fit a practice haft and test the blade at full reach.**
  - Check · TwoHanded · Difficulty 85
  - Success · At full reach you see exactly where the tang flexes and needs work.
  - Failure · The practice haft breaks up and sends the pieces rolling under the wagons.
- **Leave the repair to the armourer.**

### Marks in the Reeds

`loa:reeds_targets` · Trigger `daily`

The rain has stopped. The targets haven't. A squall blew the practice marks deep into the reeds and the men can only see tatters of white cloth flying from the wet stalks. They would very much like to finish their practice before supper.

- **Shoot across the wind and let the next file correct from your first mark.**
  - Check · Bow · Difficulty 65
  - Success · The first shot gives the men their drift. They recover most of their arrows before the company leaves.
  - Failure · The cloth was farther into the reeds than you judged. The missing arrows are lost in the water and mud.
- **Have the crossbows wait for a gap in the reeds.**
  - Check · Crossbow · Difficulty 75
  - Success · The crossbowmen wait for the wind to open a gap. They finish each shot between gusts.
  - Failure · The soaked bowstring frays and has to be left out of the drill.
- **Judge the close marks with javelins from the bank.**
  - Check · Throwing · Difficulty 85
  - Success · A javelin pins the target cloth against a reed mat where everybody can see it.
  - Failure · The thrown shafts sink into mud too soft for anyone to stand on.
- **Let the men retrieve the marks.**

### The House with the Closed Shutters

`loa:quarantine_house` · Trigger `settlement_entered`

You can hear the cough from outside the house. The cook remembers it from a sickness in your camp last winter. A steward is busy trying to get clean linen past a watchman who does not want anyone getting near the shutters.

- **Separate the feverish and show the cook where to boil water.**
  - Check · Medicine · Difficulty 65
  - Success · The sick are separated and the worst get clean water and a quiet place through the night. The cook comes for broth the next morning.
  - Failure · You miscount the sick people in the house. One helper is too feeble to stand after returning from the last room.
- **Sort the sacks and issue separate rations at the door.**
  - Check · Steward · Difficulty 75
  - Success · Food can be collected safely at the door, and the stores retain enough for your own journey.
  - Failure · Damp linen spoils some of the flour that went into storage beside it.
- **Get the watch and the neighbours to agree on a single delivery point.**
  - Check · Charm · Difficulty 85
  - Success · A single delivery place gives the watch and households something they can agree on. A baker promises loaves for the evening.
  - Failure · The steward tries to enforce the arrangement before the neighbors have agreed and the argument resumes.
- **Let the town's people manage the deliveries.**

### A Litter under Fire

`loa:wounded_team` · Trigger `battle_won`

The teamster has been shouting from behind the cart since the fighting moved on. A loose horse is in the way, the rail is too low for the litter, and the helpers have been told to keep the injured leg still. Somebody asks you where to begin.

- **Bring the loose horse round by its good side.**
  - Check · Riding · Difficulty 65
  - Success · The horse takes your lead without struggling, and the teamster gets away on the cart.
  - Failure · The horse bolts through the loose traces and knocks down a helper.
- **Dress the wound before moving the teamster.**
  - Check · Medicine · Difficulty 75
  - Success · The wound has stopped bleeding by the time the cart has been made ready.
  - Failure · The teamster lives. Other injured people have had to wait for the men you kept attending him.
- **Use long shafts to lift the cart rail and slide a litter underneath.**
  - Check · Polearm · Difficulty 85
  - Success · The shafts lift the rail high enough to carry the litter through without jarring the bad leg.
  - Failure · A pole bends and one of the carriers twists an ankle.
- **Leave the rescue to the hands already there.**

### The Second File

`loa:shield_files` · Trigger `daily`

The rear rank has yet to loose a single bolt. Whenever the front file turns with its shields, somebody's head is right in the way. The sergeant stops the drill and asks you to watch the turn this time.

- **Set the front file's pace with spear shafts laid on the ground.**
  - Check · Polearm · Difficulty 65
  - Success · With fixed marks both ranks take their step together, and the turn begins to work.
  - Failure · The front men concentrate on the ground and never see the next signal.
- **Give the rear file its own turn and leave room for a reserve.**
  - Check · Tactics · Difficulty 75
  - Success · The gap stays clear for the reserve while the line turns.
  - Failure · The two rear movements collide in the gap meant for the reserve.
- **Hold the rear file's shots until a shield is lifted on signal.**
  - Check · Crossbow · Difficulty 85
  - Success · The shield signal releases a clean volley into the forward marks. At last the sergeant runs the drill at speed.
  - Failure · A bolt strikes the wrong shield and puts an abrupt end to the exercise.
- **Let the sergeant finish his own drill.**

### The Stone in the Harness

`loa:stone_in_harness` · Trigger `daily`

A loose stone has cut the harness of a cart on a slope. One wheel swings over a rut and the horse is straining against the shaft. The carter has told everyone to keep out of the way, although he would dearly like someone to get the cart upright.

- **Throw a knotted rope over the pin, from clear of the wheel.**
  - Check · Throwing · Difficulty 65
  - Success · The rope catches the pin and the company brings the shaft back into line.
  - Failure · The knot pulls through. You lose the first rope fraying it against the rut.
- **Lead the team out one horse at a time.**
  - Check · Riding · Difficulty 75
  - Success · Each horse comes away easily when the other is no longer pulling against it.
  - Failure · One animal jerks the shaft loose and knocks a carrier down.
- **Punch a new hole and stitch the good leather back onto the ring.**
  - Check · Crafting · Difficulty 85
  - Success · The new stitch holds, with enough length remaining to tighten it at the next halt.
  - Failure · The old leather tears at your new seam. You have to cut up a spare strap.
- **Leave the carter and his helpers to it.**

## Naval dilemmas

[naval_dilemmas.xml](../src/LOA.Content/ModuleData/LOA/events/naval_dilemmas.xml)

### The Current under the Bow

`loa:current_under_bow` · Trigger `daily`

The helmsman has turned away from land twice. Each time the bow swings back toward it. Beyond the oars, the water looks almost smooth, although little bits of driftwood streak sideways across your wake.

- **Go to the bow and call out the change of current.**
  - Check · Mariner · Difficulty 65
  - Success · A patch of water is moving differently across the bow, and your call gets the oars free before it catches them.
  - Failure · You see the turn too late and two oars tangle in the current.
- **Have the crew move the heavy lashings before the next turn.**
  - Check · Boatswain · Difficulty 75
  - Success · The even cargo lets the hull turn without the deck sliding beneath the rowers.
  - Failure · A cask comes loose as the men move the weight and rolls over the lee rail.
- **Plot a wider turn using the height of the coast.**
  - Check · Shipmaster · Difficulty 85
  - Success · You use the coast to judge the turn and get clear of the worst set of the current.
  - Failure · The wider course costs the supplies for the next meal.
- **Let the watch deal with the current.**

### Cargo to Port

`loa:shifting_cargo` · Trigger `daily`

A barrel thunders somewhere below deck. The ship rolls again, the sound comes closer to the stairs and somebody at the hatch asks who is going down after it. The lantern goes out in the same gust that drives spray across the deck.

- **Take a line down and stop the barrel yourself.**
  - Check · Mariner · Difficulty 65
  - Success · Two hands reach you in the dark and the three of you wedge the barrel against a beam.
  - Failure · The barrel slips loose and catches one of the men across the shins.
- **Put the fresh watch to securing the load.**
  - Check · Boatswain · Difficulty 75
  - Success · The watch gets everything tied down and goes back to its bunks before the weather turns.
  - Failure · One crate comes loose while the men are moving it, spilling grain.
- **Turn until the ship gives them a level deck.**
  - Check · Shipmaster · Difficulty 85
  - Success · The new heading holds the deck steady while the crew makes everything fast.
  - Failure · The swell catches the ship broadside for too long. The men come off the watch exhausted.
- **Let the watch secure the cargo.**

### A Bell in the Fog

`loa:watch_in_fog` · Trigger `daily`

Ding. A pause long enough for the lookout to ask whether anybody else heard it. Ding. Much closer this time. The fog has hidden the coast and every ship around you. Somebody must take the next watch before that bell reaches the oars.

- **Take the rail watch and track the bell.**
  - Check · Mariner · Difficulty 65
  - Success · A boat comes out of the mist well clear of the oars. Its crew calls their thanks as it passes.
  - Failure · The last-minute warning sends the watch stumbling across the benches. One man takes a bad fall.
- **Set two listening stations with frequent relief.**
  - Check · Boatswain · Difficulty 75
  - Success · Both listening posts agree where the boat is before it comes into view.
  - Failure · Each group hears a different reflection of the bell. The watch spends a miserable hour arguing about which one to follow.
- **Use the lead line to follow a short course.**
  - Check · Shipmaster · Difficulty 85
  - Success · The soundings match the chart and give you enough room to let the unseen boat pass.
  - Failure · The short course takes longer than expected and the cook opens the reserve sacks.
- **Trust the watch to see you through.**

## Culture town dilemmas

Every town culture has three arrival dilemmas and three waiting dilemmas. See the [game XML](../src/LOA.Content/ModuleData/LOA/events/culture_towns.xml) for titles by culture, dialogue, options and outcomes.

## Provisions and battle aftermath

Low provisions, defeat and victory each have five possible dilemmas. The [game XML](../src/LOA.Content/ModuleData/LOA/events/provisions_and_battle.xml) has each choice\'s costs and rewards and the full dialogue and effects for the new options.

## Family, remembrance, and age

Two dilemmas for each of eight living relatives and each decade from the teens through the eighties. The remembrance pool includes two ordinary death scenes and six execution memories with choices that move personality traits.

## A Sword for the Road

A merchant seeks a sword for his son from a smith with skill 150 or higher. Choose four parts, then hear his appraisal and decide whether to sell or keep the work.

## In-game narrative check

Use a disposable campaign or a copy of a save. Events fired from the console apply their usual gameplay effects when a choice is selected.

1. Run `loa.reload` to refresh the content. With the campaign map free, fire `loa.fire_event loa:town_aserai_broken_water_seal`, `loa.fire_event loa:hard_lesson`, and `loa.fire_event loa:night_bread_thief` in turn. Close the console after each command.
2. Check that the new introductions and choice text fit the dilemma window, quoted dialogue is readable, and the same skill odds, requirements and outcome tooltips are displayed. Try different choices from a copy of the same save and compare the reported effects.
3. Fire `loa.fire_event loa:age_one_more_muster` and check its Leadership success and failure text. From a ship, fire `loa.fire_event loa:squall_line` and compare the two seamanship choices.
4. Start the Varek narrative or the sibling chain normally and check that their scenes, follow-ups, and ending text still advance the story as before. Speak with a lord who owes a favour and check the new dialogue and its existing costs.
5. Visit a capital with a location vignette, adopt a pet, and open the artifact commission screen. Check dynamic names, displayed prices, and the options in longer scenes.

### Other camp narrative content

1. Open `loa.camp_screen` and review Decisions, Purpose, Stories and Intrigue. Check that the decision descriptions fit the details panel and that their price, requirements, repeat limits and listed effects remain as before. In a suitable town, taking `loa:commission_company_ballad` should still spend 2,200 denars and grant 55 Prestige.
2. Use `loa.purpose_prompt` to read the first-choice prompt and inspect all six company purposes. Verify that the contract preferences and bonuses still match each selection, and that switching an existing purpose displays its applicable fee and waiting period.
3. With a suitable living lord or notable, use `loa.give_favour <hero id or name>` and then speak to them, or use `loa.play_dialogue loa:favour_lord <hero id or name>`. Check the distinct minor and major replies and their existing favour requirements. Try companion and noble courtship when their requirements are met.
4. Begin `loa.start_chain loa:oathbreaker` in a disposable campaign or progress the Varek, sibling, or workshop story normally. Check that the Stories tab's journal descriptions, objective wording, whereabouts and time limits stay readable and still lead to the same scenes and endings.
5. Visit a capital to see its vignette and verify the corresponding trait reward. To inspect the Intrigue report, use `loa.reveal_secret <hero id or name>` on a living lord or notable who has a secret. Check that names substitute correctly, the report fits its card, and exposure and leverage retain the same effects and favour duration.

### Contracts and artifact lore

1. In a town, open `loa.contract_board` and inspect several offers. Check that the briefs and outcome previews fit their panels, with the correct destinations, quantities, time limits and rewards.
2. Use `loa.spawn_contract loa:clear_the_road 1` or `loa.spawn_contract loa:supply_run 1`. Open `loa.contracts` to record the active contract's id, payment and Prestige. On separate copies of the save, use `loa.contract_end <id> success`, `loa.contract_end <id> fail` and `loa.contract_end <id> cancel` to check the completion messages, payments and contract state.
3. Use `loa.give_artifact loa:oak_standard`, `loa.give_artifact loa:ferryman_lantern`, `loa.give_artifact loa:late_riser`, `loa.give_artifact loa:helm_common` and `loa.give_artifact loa:blade_illustrious`. Open the Artifacts tab through `loa.camp_screen` to check that the descriptions and stories are readable and that generated names and rarity lore display correctly. Compare the bonuses for each artifact with `loa.artifacts`.

Human in-game verification is pending.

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

