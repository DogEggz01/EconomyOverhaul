*Disclaimer: This mod is made with ChatGPT 6.0 Astra and Opus 5.5*
### Good time mod will cause market to overproduce under this mod!
## Mod goal
- Make Sailwind's economy bigger and more robost, and add risk when trading by adding cargo water damage, price intransparency, NPC trader competition and loans.
- Early game will likely be harder with less price info, more NPC trader to compete, and lack of rain cover on small boat. but do provide you leverage option so you can take the risk to progress.
- This mod didn't solve the late game economy problem that is money too easy to come by, in fact it might be more severe since Larger economy = more goods to sell.
- Feature list:
  - Goods are separated into 4 category, have differnt price curve and mission reward.
  - Cargo mission gets more variety, some need to you transport alot, some need you fast. Difffernt rep and gold reward.
  - Increase all port's production and demand, separate port into 4 levels, and make it grows overtime(no visual change)
  - Dynamic demand events, creating more variety and profitable trade route, but NPC trader will compete with you. 
  - Visible trading ship trading in the world, increase the sense of competition and make world more alive.
  - Establish your own trade office. Hire your own visible trader to earn for you on map, build your own pier that act as shipyard, along with other QoL upgrade.
  - Tradebook QoL change: allow bulk trading, loading into/selling from cart service
  - Ship renting, Cargo loaning and Ship/house loaning system, replace the not-working vanilla reputation price discount.
  - Water damage and Fragile goods system, provide more decision for cargo placement and shipment.
  - Canvas tarp for covering goods from rain, wood poles for tying canvas or fending your ship to help you deal with water damage and fragile goods.
  - Wood plank for repairing boat on voyage, Wood pallet to help you level your cargo from bilge water and for easier cargo storage
  - Reputation plays a bigger role, it will affect price availability, interest rate and credit limit and currency exchange rate.
  - Currency exchange rate now affect by actual import/export between region, instead of random flucutation. Weaker currency need to pay more to buy same goods.
## Install and uninstall
- This mod can be add mid-save, it will run initialization when it detect it's your first time installing this mod. Your market stituation will be changed.
- In configurator, there is a button for uninstall the mod, it will wipe the modded market, remove all item and mechanic added by this mod and stop progressing market.
- After clicking the uninstall button in Configurator, you can save and quit game. Next time you load into save it will be vanilla market.(price report date need time to recover)
## Recommend mod
- Shipwright and Transportation: For unlocking player trade fleet function
  - https://github.com/DogEggz01/ShipwrightTransportation/releases/latest
- Keevi Fixes: For fixing mooring line, also comes with other QoL changes
  - https://github.com/KeeviDev/SailwindKeeviFixes/releases/latest
- Postal Expansion: For rep grind 
  - https://github.com/DogEggz01/PostalExpansion/releases/latest
## Mod Compatibility
- Economy Event, Better NPC ship: No conflict, coexsit
- Dangerous Water: Loaned Cargo taken by pirate won't need to pay interest
- Deft Hand: Make compatible with wood pole use
- Talkative NPC: Make compatible with tavern sailor changes
- Better Port: Compatible with newly added island.
- Age of Exploration: Compatible with newly added island.
- Tamarack Island: compatible with newly added island.
- Scramble sea: Visible trader still show up, background speed depends on map size
- Sail Damage: Rental Ship will charge for repairing sails
- Ship Shuffle: Rental ship will work normally.
- Flying Colors: Add ability to assign a trader fleet flag so all your trader fly it.
# Full Feature
## Port Capacity and Port production
- All ports is separate into 4 tiers. Each tier have differenct port capacity, which affect their cargo hold capacity, production speed and demands.
- Bigger the Port Capacity, more trade goods will be available, production/consumption will be faster.
- Tiers assigned as following:
  - T1 Port (200 capacity): Gold Rock City, Fort Aestrin, Dragon Cliffs
  - T2 Port (150 capacity): Oasis, Happy Bay, Kicia Bay, Chronos
  - T3 Port (100 capacity): All other port
  - T4 Port (50 capacity): Al'ankh Academy, Alchemist Island, Albacore Town, Aestra Abbey, Sanctuary, Serphant island, On'na
  - For reference, Vanilla 3 main cities is at 100 capacity, all other port is 50 capacity)
- Background trader would contribute to port capacity, thus every port will grow in capacity overtime.
  - The maximum port capacity they can grow is double the default amount
- All port got their production/demand value redo. Production/consumption is overall much MUCH faster than vanilla. There will be more available goods around, and port consume trade good faster.
- For port that doesn't have tavern or cart service, it will now gain it after reaching certain port capacity
  - T4 port: get cart service at 75 capacity, get tavern at 100 capacity
  - T3 port: get tavern at 150 capacity.
  - Kicia bay: Get tavern at 225 capacity.
## Cargo Mission Change
<img width="3840" height="2160" alt="20D829~1" src="https://github.com/user-attachments/assets/5b1b9d7f-e553-4e9e-9baa-c023f3ea9ff2" />

- Cargo mission now separate into 4 category Staples, Consumer Goods, Industrial, Luxury
  - Staples got very high cargo quantity, more rep but not many gold reward.
  - Consumer goods high cargo quantity, little bit more rep, still not many gold.
  - Industrial got normal cargo quantity and rep reward, but more gold than vanilla.
  - Luxury got less cargo quantity, much higher gold reward but little less rep reward.
- All Cargo mission now reward Port Capacity, amount depends on cargo category. It will be shown in mission UI.
- Industrial mission good now unlock at rep 1, luxury mission good unlock at rep 2. They will have shorter delivery time.
- After rep 3, each category unlock their special modifier.
  - Staple: Bulk mission. Cargo quantity double. Gold, Rep reward double, and port capacity reward increased.
  - Consumer goods: Pristine mission. If cargo is undamage by water(require 0 water damage), Gold and Rep reward double. See below for water damage mechanics.
  - Industrial: Rush mission. Shorter delivery time. Double gold and port capacity reward increased.
  - Luxury: Pristine and rush mission. Can be stack if you're lucky. Same reward as above.
- At Rep 3, there will be 50% chance to apply mission modifier to mission. At rep 4 it's guarantee to have 1 mission in each category to have mission modifier.
  - Each category will only have 1 modified mission present.
  - Since luxury category have 2 modifier, they will get at 2 mission with modifier, or if it stack, 1 stack mission.
- Fragile cargo mission (see below for fragile cargo) will receive another x2 reward bonus. Tools have 50% chance to spawn as fragile mission cargo.
  - Tools from trade good is never fragile.
- Cargo mission can now be assign to every port, if the route is profitable enough.
- Add sorting function, you can now sort with highest profit per miles, highest raw gold reward and highest reputation
- Gold reward is now sorted by actual value, so Emerald dragon don't always show as best profit.
- Add regional filtering, you can filter to show certain region's mission
- Add Mission cargo quantity selection. You can adjust the quanitity on mission UI, the reward will be adjust accordingly.
  - Mission with modifier cannot change quantity.
## Dynamic demand event
<img width="3840" height="2160" alt="2055B7~1" src="https://github.com/user-attachments/assets/d6cd7eb1-4666-4b58-aa23-87264cf41192" />
<img width="3840" height="2160" alt="207EA9~1" src="https://github.com/user-attachments/assets/fde7aba9-68da-496c-b578-20155284f5c3" />

- There will always be 5 dynamic demand event in game. Each with a pair of demanding port and producing port
- Demanding port and producing port is picked randomly, only island that won't get pick is chronos and safforn
- Demanding port will have large deficit of certain good, it's corresponding producing port will have a surplus of this good.
- Demanding port and producing port won't nessassry be in same region. It could be in differnt region.
- Tavern sailor will now tell you about these event, if you treat him things.
- You won't get repeat info from tavern sailor, unless you already know all 5 of it and there isn't new one popping up yet.
- Background Trader will prioritize to complete these event when they know about it and when they can reach both destination.
- Event will be consider complete when the deficit is less than -20% of port capacity. A new event will spawn on the next day.
- An opening event is deemed expired after 30 days, and a new event will be created next day. The demand/surplus it create will stay, but trader will no longer prioritize it, it will only be moved by profit again.
- Event will try to cycle all availble port and goods atleast once before choosing port that already get the event once.
- You can check the event's you've heard in Logbook's event page, which will share with economic event mod if you have it installed.
## Trader, price infomation and tavern rumor change
<img width="3840" height="2160" alt="2013AD~1" src="https://github.com/user-attachments/assets/e0fa8b57-7506-4ddc-8852-d3d549af2f87" />

- Background trader amount is increase to accommodate for increase production/demand, and it's no longer background, you can see it sailing in the world.
- Visible trader can be toggle off in configurator, it will have performance impact, even if there is no visble trader nearby.
  - Current NPC trade fleet
    - Small local trader: Al'ankh 8, other region 7, FFL 2. Move at 5 knots. Stop at port for 2.5h.
      - Regional small boat, 5 Default rigging and 2 special rigging.
      - Dhow: Topsail gaff sloop.
      - Cog: Caravel.
      - Kakam: Single square longship.
    - Medium Local trader: Each region 1 (Al'ankh got 2). Move at 5.5 knots. Stop at port for 5h.
      - Sanbuq: Single big lateen
      - Brig: Carrack without jibs and stays
      - Junk: Junk gaff schooner.
    - Heavy local trader: Aestrin only, 2 boat. Used for transporting heavy cargo. Move at 4 knots. Stop at port for 24h. 
      - Brig, 3 masts Schooner with dirty sail.
    - FFL-EA trader: it trade between FFL and EA, only 1. Move at 6 knots. Stop at port for 6.5h. 
      - Junk, All junk square, blue lantern.
    - Happy Bay trader: It trade between Happy bay and Aestrin/EA region/Oasis/Mirage Mountain. Move at 6.5 knots. Stop at port for 7h. 
      - Brig with junk sail. Carry EA lantern.
    - Regional long range trader: Each region 3, always trade to/back to home region. Move at 7 knots. Stop at port for 8h.
      - All use regional medium default rigging.
    - Independent long range trader: total 9. Trade as they like. Move at 8 knots. Stop at port for 12h.
      - All 9 ship have it's own rigging.
      - Sanbuq: Topsail cutter, Double Fin sail, high gaff schooner.
      - Brig: Brigantine, Snow, Polacre
      - Junk: Ketch cutter, Xebec, Junk carrack.
    - Chronos Trader: Trade between 3 main city and Chronos. Move at 8.5 knots. Stop at port for 48h.
      - Regional big ship. Aestrin Chronos trader use brig with fully rigged sail plan.
    - Total 53 boat, compare to vanilla's 36 boat
- All trader speed is faster, but wait in port longer.
- On trader's deck they will show the one cargo they carry the most, so you can take a guess what they are shipping.
- Between traders there is no collision, but they will collide with player ship.
- Trader behave differently according to your local reputation
  - Rep 0-3: Don't yield way unless in narrow waterway. Curse you when you hit them (even if it's them hit you)
  - Rep 4-6: Trader will greet you, steer clear of your way, but still curse you when you hit them.
  - Rep 7-10: Trader will praise and look highly on you, stop to let you pass or even back away. Apologize when you hit them. When you enter port, the trader park near the trade office will move to anchorage to let you moor close to trade office.
- They use simplified physic, so they will still sail in iron with their square blow back and move differently on water than normal ship
- Their speed will be affect by wind strength and directions.
- Tavern sailor now will prioritize to tell you latest depart ship with more precise time and ship infos. 
- Price infomation you can receive now tied to reputation
  - Rep 0: no price info
  - Rep 1: Only get info from 2 of the small local traders
  - Rep 2: Get infos from 4 small local trader, medium/heavy trader and FFL-EA trader.
  - Rep 3: Get infos from all small local trader, Regional long range trader, Happy bay trader.
  - Rep 4: Get infos from independant trader. When you reach rank 4 at 1 region, it gives you 3 boat's infos. So you need to reach rep 4 at 3 regions to get all 9.
  - Rep 5: Get infos from Chronos trader.
- Every port now will collect all the price it recieve during the day, and update it one time at midnight
  - It means both you and trader will get a slightly delayed price, aside from the reputation limit.
## Trade good category, distribution and price change
- All trade good's produce number is redistribute. This mod try to stay as close to vanilla as possible, keep the regional/port special trade good identity.
- Trade goods category mentioned in cargo mission UI will decide their consumption numbers for each tier of port.
  - For example: Grains and Rice are Staples. It have very big demands everywhere. On the other hand Silk belongs to luxury goods, the demands will be biggest in T1 and T2 city. T3 and T4 city will care less.
- Add production chain logic to increase certain demand for port that produce certain goods.
  - For example: Tools need iron, copper, lumber and rubber. Thus Tool producing port will have increased need for these things. Sculpture need marble, wine need sulfur, sausage need meats, meats need salt...etc.
- Add local/foreign goods category. Low tier town prefer to consume local food, while bigger port will demand more foreign food.
- Add Mining port demand alcohol. Miners need alcohol to numb their feelings to work in mine/quarry.
- Each trade goods category also affect their price curve.
  - Staples: Lower price range, more stable price, you can sell/buy alot of goods and price don't move too much, unless there are severe deficiet or overstock, profit is limited.
    - Grain, Rice, Meat, Common fishes, fruit, water belongs to this
  - Consumer goods: Smaller stable price range, price will incease/drop faster than Staples price curve, got a higher profit margin than Staples.
    - Alcohol, Cheese, Orange, Special fish(Tuna, eels, northfish), Goods, Medicine, Nails, Salt, textile material belongs to here
  - Industrial goods: Liner price curve, predictable price change
    - Metals, tools, logs, lumber, sulfur, rubber belongs here
  - Luxury: Similar to vanilla price curve, overall most profitable, but price will drop sharply when the demand is not strong. Biggest price range.
    - Non essential food and item, gold, gems, silver
## Trade book change
<img width="3840" height="2160" alt="202610~4" src="https://github.com/user-attachments/assets/e87dc733-4e40-4c01-9aaf-59a5adb54cff" />

- You can access to trade book start at rep 0 now.
- Add Bulk trade QoL option. The price will be calcualated as you buy it 1 by 1
  - Press Alt and hover over buy/sell/loan will do 5 cargo at a time
  - press Ctrl do 10 cargos, shift do 20 cargos.
- Change how trade good spawn so bulk trading can work
- Add a toggle option in trade book to make bought/loaned cargo directly goes into cart, you will need to hire cart service first
  - Cart Transportation fee will be 10x if using this function
- Same toggle option can be used to sell cargo directly from cart also, but transportation fee will be 20x.
- Trade reciept will now show detail at selling day. Where you buy the cargo, how much profit you earn, and how much profit loss from cargo damage/loan(see later readme)
## Establish Trade office
<img width="3840" height="2160" alt="20DAA3~1" src="https://github.com/user-attachments/assets/f06930f4-6917-474e-be98-77daf2c2c824" />
<img width="3840" height="2160" alt="202612~1" src="https://github.com/user-attachments/assets/aac53e7a-d07e-4609-93cf-32c5430c8eed" />

- Unlock after rep 6.
- Once you bought the house, there will be a option to pay 10% additional to turn it into trade office.
- A table will be added and mission scroll on top of it. This is your access to Trade office feature.
- In Trade office UI, you can pick upgrade to invest in, unlocking various feature
- Treasury: Basis of your operation. All what your office earn and spend will be taken from here (upgrade take from your own money)
  - Provide free exchange currency service.
  - Shared within region. For example GRC treasury and Oasis Treasury will access to same one.
- Clerk: Hire a clerk to manage office for you. You need this to unlock all future update. You need to pay clerk salary
  - Clerk will provide you Tavern Sailor's info when you click him/her.
  - Clerk take salary from treasury, you cannot access to Office UI if you default it's salary. After 30 days of default clerk will quit
  - With player model mod, you can customlized your clerk apperance. Without the mod it will assign random one for you.
  - You can move clerk to any position you like, even outside of office. Press Q/E to rotate the clerk.
- Cart Contract: Cart service become free in office's port. Include the service from trade book. There will be a new cart guy show up beside your office.
- Local office cooperation: Add trade book to your office
  - Everything this port produce will be 10% cheaper if you buy from here (it still spawn at other office's spawning area). 
  - You cannot sell back the goods you bought here to local port.
  - You can buy all unsealable crate here with a higher price, even if it is not produce locally, but there is a 10 crate/day limit.
    - Good sold in this way will have their stock number be Dark Blue
  - You cannot loaned in office tradebook. 
- Unique Item purchase: Allow you to purchase item in office with a 10% increase price. Access from office UI. Require Local office cooperation.
  - 3 category: vaniila unique item, regional varient and modded item.
  - Vanilla unique item like big lamp, blue lantern, big spyglass, potions, totems, plant
  - Regional varient: Buy regional furniture, navigation tools and knifes
  - Modded Item: Most of the modded item should be here.
- Crew recruitment: Require Crew mod. You can hire crew here, it will be a different pool from other office.
- Office Wharf: Your own pier beside office with shipyard function, and storage/transport/assign ship to trader function if Shipwright and Transportation mod installed.
  - Only available in non captial office.
  - All the office trade book's cargo will now spawn at office wharf instead, you can also place your cargo here and it can be sold from office tradebook or original office trade book.
  - The pier also act as shipyard, there will be a wharfmaster spawn on the pier, you can click the shipyard document to enter shipyard.
  - Cleaning, repairing, painting ship and shipyard fee is free in office wharf. If Shipwright and Transportation is installed, storage fee is also free.
  - You can customlized how wharfmaster looks, just like clerk, but cannot move it's position.
- Port Development: Only available in main city. You can use money to increase port capacity in the region. This is meant to be a money sink.
## Trade fleet and council (Require Shipwright and Transportation mod 0.2.4 or higher.)
<img width="3840" height="2160" alt="20E92C~1" src="https://github.com/user-attachments/assets/b25d9301-74f0-4775-a9af-65fce01c166a" />

- Trader fleet and Council chamber are both office upgrade, which let you have your own trader trading in the world, and promote them into councilor to provide you benefits.
- Councilor chamber can only be upgrade in main city.
- Stored ship in Shipwright can now be assigned a trader to start working for you. It will become new visible trader on map.
  - There will be a short freeze when new trader is created (game adding new ship).
- You can assign a trader fleet flag in trader tab in office UI if you have Flying colors mod.
- You will be promt to select from 1 of the 3 traders. Each have their own origin and personality, which gives different effect.
### Opinion system
- Trader got it's own opinion toward you, affect by trade profitability, the contract with you, random events and personality trait.
- Trader will change behavior toward you depends on the opinion. There are 5 level: Loyal, Happy, Neutral, Unsatisfied, Angry
  - Loyal and happy will yield berth to you, yield waterway when met you on sea, and have friendly dialogue
  - Neutral will not yield nor delibrately bump into you. He's here for work.
  - Unsatisfied will act rudely. He really own him money.
  - Angry trader will stop trading and stop talking to you. He demand a better contract or he will left with the ship you gave him.
### Contract, trader's fund and random event 
<img width="3840" height="2160" alt="20E1F4~1" src="https://github.com/user-attachments/assets/8b2cce75-fdfb-4edc-be55-b382168060ce" />
<img width="3840" height="2160" alt="20409E~1" src="https://github.com/user-attachments/assets/c57e020c-fd52-4fde-9e2c-25c907f984eb" />

- You need to negotiate contract with the trader. Contract period is fixed 30 days. If you change contract for fire trader before contract end, you will affect other trader's opinion.
- There is 2 slider to control: Trade share and Wage
  - Trade share is your cut from trader's trading profit.
  - Wage is the basic salary you paid for trader.
- For trade route, only the destination and port stopping time following the NPC visible trader. Each hull now have it's own speed and cargo capacity.
  - Aestrin ships tend to take more cargo but be a bit slower and require higher cost to run.
  - Emerald Ships are fastes amoung it's size but take less cargo weight.
  - Al'ankh ships is your average joe, aside from Baghlah which is the ship that can take most cargo weight but slower.
- Trader needs to pay for all the maintaince cost for ship himself, so try to adjust wage and trade share to make both of you profitable.
- Following is the cost that paid by trader
  - Crew Wage: A fix cost depend on ship size
  - Supplies: Food, water, sail cloth... The longer the trip, the more this cost.
  - Upkeep: Ship repairing and maintaince. Repairing cost of the ship.
  - Harbour due: Paid everytime a trader stop in port.
- Trader comes with his own starting fund and will trade from that money.  If he trade loss, you don't get money and trader take the loss all by himself.
- If he runs out of money he will take money from office treasury to continued. If your treasury runs dried he will stop trading and blaming on you.
- During trader's trip he will met random event, everyday there is a chance to trigger one, and once it's trigger the rest of the trip cannot trigger another event again
- Good and bad event's probability is equal
  - Good events gives trader cost discount, faster sailing, fresh price or straight up money 
  - Bad events increase cost, stay in port longer, sail slower or even steal your cut from the trade.
### Trader level, origin, personality
- Trader will gain level overtime, depend on his profit. Higher level makes trader's origin ability more powerful
- Personality is not affected by trader level. It will give bonus as well as penalty
- [Full list of origin and personality effect is here](https://github.com/DogEggz01/EconomyOverhaul/blob/main/Trader%20Origin%20and%20Personalities.md)
### Council Chamber
<img width="3840" height="2160" alt="2072E3~1" src="https://github.com/user-attachments/assets/d5f63a9b-924f-4794-bf8b-0f2fea08d433" />

- After unlock this office upgrade, you will open up 5 position in your chamber. Assign trader to work here, they will provide you bonus that only apply to you.
  - Chancellor of Trade: Sell cargo for 5% more in this region
  - Grand Treasurer: Buy things for 5% less in this region
  - Office speaker: Gain 10% more reputation in this region
  - Master Shipwright: 50% slower ship wearing in this region
  - Port Warden: All port in region grow their port capacity faster.(This one applies to all trader, including not from your office)
- Aside from a fixed salary of 20 gold per day(in local currency), they also take 1% of office's trade share.
- Unlike trader, their bonus is also depends on opinion, so managing their opinion is more important.
- Office treasury amount, average opinion of traders, your reputation, how profitable the office is will affect their opinion, as long as other councilor's personality.
- Firing a councilor required to pay severance. Fire a angry councilor need to pay even more, so choose your councilor wisely!
## Taking Loan
<img width="3840" height="2160" alt="208E48~1" src="https://github.com/user-attachments/assets/9866c668-7421-4560-92a7-5f5f60a0a645" />

- 2 Loan added, Respondentia Loan (Cargo loan) and Bottomry Loan (Ship Loan)
- This system is used to replace the Reputation discount in vanilla. Since it don't work on trade book purchase anyway.
  - There is still retail discount (buying things from vendors), raise with your reputation.
  - This WILL make buying trade good from vendor cheaper, but it's respawn time is increase to 10 real life min.
- Add bankruptcy button in trade book. It will reset your currency and reputation in that region to 0, all your debt and loan will be clear at that region.
  - For Bottomry loan, your pledged ship will be taken away.
  - If you still renting ship, you need to return the rented ship first.
- Add Loan tab in Log menu. It record your current loan amount in each region, and each region's credit limit and interest rate.
  - Under loan tab there is also a bankruptcy button that will bankrupt you in all region. I'm not sure when you will need it but i will leave it here.
- Repaying loan now give you small amount of rep. It's a percentage of current reputation needed, so you always have some progress.
## Respondentia Loan (Cargo loan)
<img width="3840" height="2160" alt="2075C5~1" src="https://github.com/user-attachments/assets/63a67915-b383-4826-a224-0398a3cbc1c8" />

- Unlock at local rep level 1.
- Loan button added in trade book UI, you can buy trade goods without spending your money, instead you spend your credit to get the cargo.
- Interest will be paid, along with the principal, when you sell the loaned cargo. There is no time limit when you need to sell the cargo.
- Higher the reputation, the more credit you can get, and lower the interest rate.
  - Each region will have separate credit limit and interest rate, according to your reputation.
- If your profit can cover both principal and interest, you will recive the local currency
- If your profit cannot cover all, the debit amount will be taken from the currency you loan.
- If you don't have enough money in loan currecny to pay back the debt, it will goes to negative money. While under debt you cannot do any action that will spend money until you make it positive again.
  - You will also receive reputation penalty, depends on your debt amount. 
- If your ship sink, your Respondentia loan will be canceled, but your local reputation will reduce by 2. And there will be a 7 day cooldown that you cannot take loan again.
  - If you have dangerous water mod, your loaned good seize by pirate will be count as sinking.
- Dangerous water compatibility: If you cargo got seized by pirates, you don't need to pay back loan, as historical.
- Following condition will force you to payback loan right away in loaning currency
  - Cargo despawned from you leaving too far away
  - You open the sealed cargo
  - You sacrifice the cargo to the cat
## Bottomry Loan (Ship Loan)
<img width="3840" height="2160" alt="202610~3" src="https://github.com/user-attachments/assets/34b2d279-dc58-4e80-b6e3-6f6c38cde257" />

- Unlock after rep 1 and you owned more than 1 ship
- You can pledge your ship moored in the port for double amount of your ship's value in the currency you want. Interest rate and repayment due day is affect by local reputation.
- Access burrowing in Currency Exchange box, at top right corner will add a "Bottomry" button to enter new UI.
- It will list out all the ship you moored in current port, money you will get, interest rate and due days.
- Two option to pay back loan:
  - Goes to any currency exchange box, use bottomry UI to pay back your loan. Repaying at box in non-lending region will charge extra 10% interest.
  - Remote repayment button in Loan tab of Log. You will need to pay double interest with this option.
- If you fail to pay back the loan. They will take all your money first, if there is not enough, they will sell your boat, if after ship is sold there is still debt, your coins goes negative.
- You can buy your ship back later, if you have enough funds again. 
- If you pay later then due day, each day will increase your interest by 10%, at 10 days it will be double interest.
- At 11 days if you still haven't pay the loan back. You will be forced teleport to your other ship if you are onboard of siezed ship. Your pledge ship will goes back to where it is sold, and you're force repay your debt.
- You can pledge one ship to several region to get cash, and you can pledge multiple ship at once. (please be responsible to your finance).
- If your ship sink, the loan will be canceled. You can keep your ship. But your lending region reputation will reduce by 2. And there will be a 7 day cooldown that you cannot take loan again. You cannot pledge sinked ship to get loan anymore.
- Since house count as ship, house can be used for bottomry loan, too. (House loan in sailwind, yeah)
## Renting Ship
<img width="3840" height="2160" alt="20EE41~1" src="https://github.com/user-attachments/assets/bd6d79d4-e3a0-4274-8ba6-514d63e4be93" />

- Unlock after Rep 3.
- You can rent any ship that you haven't bought yet. The rent button will be on top of buying ship UI.
- 20% of ship value for deposit. Daily rent will be 5% of ship value. Deposit will be return after you return the ship.
- When you want to return your ship, sail it back to where it was tied before, moored the cleat and return option will pop out on ship.
  - When you're on ship, the return cleat will be highlighted in red. You need to tied to both cleat for the return option to show up.
- Aside from the daily rent, you also need to pay for repairing fee and cleaning fee. It will charge double of the fee compare to shipyard if you didn't do it there before you return it.
  - If you rent small boat, prepare to pay for some additional fee since there is no shipyard.
  - Broom to clean ship can reduce the cleaning fee. It's possible to not paying anything if you REALLY clean your ship well.
  - If you have plank, you can use it to repair ship (see below)
- Rented ship can enter shipyard, but can only use repair and clean option. You cannot change the rigging and hull.
- There is no time limit for renting, but every 20 days there will be a repayment to pay all accumulated daily rent. Taken directly from your money.
  - If you don't have enough money for payment(you need to pay in the currency you loan), rent will be forced terminated and you need to payback everything. You will be teleport back to your other ship if you're on rented boat.
- If you don't have enough money to pay back, your currency will goes into negative. Same as Respondentia stituation.
- You cannot pledge rental ship at the region you rent it for Bottomry loan, but you can pledge it at other region. (please be responsible to your finance)
- If you default bottomry loan on rent ship till they want to seized your ship, the debt will be on you and you won't have ship to pay them, so you pay all from yourself. Also you need to pay for rent.
- If you sink your rental ship while it was pledged. Bottomry loan won't be canceled since they will find out you're a scam, and they won't let you rent that ship anymore.
## Cargo water damage (CAN BE TOGGLE OFF IN CONFIGURATOR)
<img width="3840" height="2160" alt="207573~1" src="https://github.com/user-attachments/assets/90010956-ad69-4ded-a76f-fd009b3750a5" />

- Most of the cargo will now receive water damage when they are soaked in water, under rain, or drop into sea.
  - Trade goods that is not affect by water damage: 
    - coconuts, gems, iron, gold, copper, tools, sculptures, logs, nails, marble, silver, sulfur, rubber.
  - Water damage from soaking in water will start when cargo soaked 15% of it's height in water
    - This means make cargo stand on narror side will make it less vulnerable to water damage.
- Add water damage hint text for all water vulnerable trade good, when point at it will show current water damage level.
  - It start from 0%, progress to 100%.
  - This hint text can be toggle off in Configurator
- Cargo that receive water damage will receive price penalty. For mission cargo, it also affect reputation.
  - This effect start at 10% water damage, so you have some buffer.
  - Loan principal and interest won't get discount, pay up sucker
- Liquid cargo (All alcohol and water) also receive water damage, but won't get their price reduce until 100% water damage. When at 100% water damage, liquid cargo lose value.
  - You can still drink 100% water damage alcohol and water, you will be fine.
- When water level in ship pass 15% of the cargo height, it will count as soaked and start damaging the cargo.
  - This means smaller cargo is more easily to get damage, also this means you can avoid this by elevated the cargo.
  - Water level over 15% don't increase damage rate. Soaking damage rate is fixed.
- After 10% of water damage, your cargo will start having water stain, that's your visual cue that your cargo start decreasing value.
- Water damage will also deepen your cargo's crate color.
- Wetted cargo can be dried. As long as it's water damage is below 80% (include 80%). It can be dried back up to 20%
  - 20% water damage will result in 90% good price
- Trade good using luxury curve can only be dried up to 50% (60% of good price)
- Normal lantern will dry cargo as it's 70% covered. Big Lantern from Firefly Grotto will dry cargo as 50% covered.
- Cargo that is drying will show yellow outline.
- Liquid cargo cannot be dried. So don't let it reach 100%.
- Drying requires you to place cargo under open sky. Under full open sky and clear weather, every in game day will dry 30% of water damage.
  - If the cargo is covered by something on top of it partially, it will still dry, but slower.
  - Fully covered cargo (either by other cargo, or by the ship structure) will not dry.
  - Cargo that have water touching it but below it's 15% height will also not dry.
- Rain will damage uncovered cargo. Partially covered cargo still get rain damage, but at slower speed.
  - If you are on small ship that don't have many hull structure to provide cover. Put things on top of cargo to cover it also work.
- The speed that cargo get damage is tied to rain intensity. Inside the storm and at the outskirt of storm will have diffent water damage rate.
- Water damage from rain and soaked water will stack.
- Water damage will only count when ship is near you, so you don't need to worry far away cargo on your other ship become wet.
- When cargo is receiving any kind of water damage, it will show blue outline when you look at it.
## Fragile Cargo (CAN BE TOGGLE OFF IN CONFIGURATOR)
<img width="3840" height="2160" alt="20F85B~1" src="https://github.com/user-attachments/assets/880d8be9-2653-4931-a22b-ea287a41f58a" />

- Gem, Marble and Sculpture is consider fragile cargo.
- Fragile cargo will receive damage whenever ship receive impact damage. Normal wearing damage won't affect it.
- Each percent of damage reduce it's value (and rep if it's mission cargo) accordingly. So a 50% damaged cargo is at 50% value and rep reward.
- Damage cargo cannot be repair, and cargo that reach 0 health will lose all it's value, unlike water damaged cargo.
- Tools have chance to be spawn as fragile cargo in cargo mission.
## Wood plank for repairing
<img width="3840" height="2160" alt="205DBB~1" src="https://github.com/user-attachments/assets/8e809c51-4741-406b-9f1d-6606e0cc2859" />

- Wood plank item is added so you have another way to counter the water damage.
- You can aquire wood plank in 2 way
  - Unbundle Lumber trade good, which gives you 128 plank.
  - Buy Wood Plank Bundle from port with Shipyard. After unbundle it gives you 8 plank. All vendor located near shipyard.
- To fix the hull, attach the wood plank at any part of the hull, and start hammering it.
- Each plank need 20s real life time to hammer. If the ship is already caulked with oakum, hammering time reduce by half.
  - A reminder that oakum lose 12% each day, remember to fill it up.
- Plank needed to fix 1% damage is related to shipyard repair fee. 
  - When aquire plank from lumber, it will roughtly be same cost as repairing in shipyard
  - When aquire plank from Wood Plank Bundle, it will be 1.6x the shipyard repair cost.
  - Currently most expansive hull - Jong, need 20 plank to fix 1% damage.
- There is a configurator option to change wood plank to fix 0.5% hull damage, if you don't like price equivelant approach.
- Plank fixing fee is calculated with 1x lumber price, so if lumber become more expensive/cheaper, it will change your repairing fee.
- Plank's price is tied to port's lumber price. So it will be more expansive in GRC, FA and DC.
- If you remove the plank, it's hammering progress will be reset
- If the lumber is wet, you will get less plank, depends on how wet it is.
### Placement mode for plank
- You can press H to change plank into placement mode.
- Under this mode you it will attached one end at where you aimed, scrolling mouse wheel will rotate at the attached point.
- Hold Q/E and scrolling mouse wheel can do other 2 kinds of rotation.
- Under placement mode, you can change size and shap of plank.
  - Press Q/E to change length, O/L to change width, I/K to change the thickness. You can still adjust it's dimension after attached.
  - Press T to start assigning the area you want to bent, press again to confirm, then scroll mouse wheel to bend it.
  - Holding Q/E while scrolling to bent it other way.
  - After bent, press T again to confrim the bent.
  - Benting also apply to poles (see below pole section)
- All wall attachtable item can attach to nailed wood plank, including other plank.
- Hold Shift will enter Snap mode, let you attached plank onto each other more easily
- After plank is attached on other bent plank, hold SHIFT and scroll mouse wheel will make plank auto bent to match attached plank's bent angle
- If nailed the item on plank, when you pick up the plank it will stay on it.
- If you didn't nail the item, it will be drop when picked up
- When there is item nailed on the plank, you cannot change it's size.
- Plank will act as table when it comes to placing small items.
- In configurator you can select the texture and color of the plank, press R on plank to change it's color/texture.
### Grouping
- When holding hammer, Press Q to assign plank/pole as grouping candidate. After done, press E to group all candidate into one group
  - Each candidate need to touch each other, or else grouping will fail
- Grouped plank/pole will be picked up together. Pressing Q on individual plank/pole can take that plank/pole our of group
- Aim at individual plank/pole with hammer and press Q again will remove it from the group
- If said plank/pole is the connecting part of the group, it will make group split from the removed plank.
### Carpenter work
<img width="3840" height="2160" alt="20A5B7~1" src="https://github.com/user-attachments/assets/dcf2865c-90cb-4cd7-8843-1cbf5b48706c" />

- You can use charting tool on plank/pole to draw line on it
- Add new UI when enter charting tool on plank (don't work on map), where you can select drawing mode, angle step, snapping, cut depth
  - Drawing mode: Straight line, Curve, Compass Radius, Free Hand, Ball.
  - Angle step: how much angle you will move when you pan your pen
  - Edge Snapping: Snap at plank/poles edge and drawing line's end
  - Cut Depth: How deep this will cut.
- You can change the angle of charting tool camera by holding Q and pan the camera.
- Right click on line to erase it.
- After draw on the plank, exit the charting UI, and you can use Hatchet to cut off the part you just mark.
  - When aiming with Hatchet, the green part is the one will be cut off
  - The part cutting off will just disappeared
- Newly cut plank will have collision and weight match with their new look
- Bent plank/pole cannot be drawn on and cut.
## Canvas pack for rain shelter
<img width="1536" height="864" alt="image" src="https://github.com/user-attachments/assets/544e796a-4dce-4e3e-b087-f69c2185ec88" />

- Canvas pack now sold at every vendor that also sell oakum. You also start with one old canvas pack that only last for 2 days.
- When holding the pack, you can aim at ship's fixed surface and line(shroud/stay), or any item you hammered on board, it will show green shadow as tying spot.
- Press R to set the tying spot of the tarp(minimum 3), then press E to make the tarp.
- Order of assigning spot matter, rope will be run through according to your order, this is made so you can make irregular shape.
- If you misclick, drop the pack will reset the spots.
- All tying spots need to be either on land or on ship.
- If you unnailed the item that is tied to tarp, it will drop and goes back to canvas pack.
- To take off the tarp, go to one of the corner and press R. You will get the canvas pack back.
- Tarp will act like full cover, protecting it from rain, but also prevent it from drying. Partial cover/drying work like before.
- Tarp also provide rain water intake reduction like ship superstructure.
- You can reach the maximum 20% reduction when your tarp is same size as Junk canvas cover.
- Multiple tarp share the 20% maximum limit. Tarp underdeck won't provide the reduction.
- Tarp have 10 in game days lifespan, it will become darker overtime, on 10th day, it will be torn and stop provide cover.
  - Taking out the torn tarp won't produce the canvas pack.
  - Tarp in Canvas pack won't progress their lifespan, you can keep it forever
- Tarp you left on other ship will still progress their lifespan, remember to take it down if you want to go sail other ship!
- You can repair tarp by using another canvas pack. Hold the canvas pack, aim at 1 of the corner and press R.
- In configurator you can select color you want(vanilla sail color), press **R** at tarp knot's to change to configurator selected color.
- Each Tarp can be apply color separately 
- Custom Color option offered. You can input the Hexcode in Configurator to make custom color for your tarp.
- If just press R at tarp knot without manually select any color in configurator, it will just cycle to next color with every press.
## Wood pole
<img width="3840" height="2160" alt="20E978~1" src="https://github.com/user-attachments/assets/76e1bdbb-07ce-415f-9337-56bec8d42296" />

- Sold beside canvas pack, as a 4 poles bundle. Also sold at shipyard vendor beside wood plank.
- Press Q/E to increase/decrease pole length. O/L to adjust diameter. It can be attached like lantern hook onto surface, and you can still adjust it's dimension after attached.
- Pole will be attached at where you aim, scrolling mouse wheel will rotate at the attached point. (same like plank)
  - Holding Q while scrolling will rotate left/right instead.
- After nailed, it can be use to attach tarp (don't have to be attaching, just nailed will do)
- Wood pole can support tarp after nailed, so you can make tent/bimini like structure
- If unnailed the pole, the tarp will be drop or become unsupported.
- All wall attachtable item can attach to nailed wood pole, including other wood pole
- If nailed the item on wood pole, when you pick up the wood pole it will stay on the pole.
  - If you didn't nail the item, it will be drop when picked up
  - When there is item nailed on the pole, you cannot change it's length.
- Press H while holding a wood pole to switch to bracing mode, under this mod you can push the ship, fending and punting.
  - To push, just treat the tip of the pole as extension of your hand, still press F to push.
  - To fend, aim the pole at any surface, when it touch something it will automatically fend for you.
    - At 8m long (longest length for a single pole), you can stop a ship running at 6 knots toward the solid things.
  - To punt, aim your pole at sea bed and press F like you push the ship.
- Press P to enter Punting mode, unlike in bracing mode, you can just press Q to punt forwad and E to punt backward. No need to look at the sea bed.
- Under bracing mode, pressing F won't drop the pole, pressing T (throw button) still drop it.
- If you nailed a pole on another pole, the extra length can be used for push/fend/punt also.
  - You can hold SHIFT to enter snap mode for easier pole extension.
- In configurator you can select the texture and color of the pole, press R on pole to change it's color/texture.
## Wood pallet
<img width="3840" height="2160" alt="2088AB~1" src="https://github.com/user-attachments/assets/9037ba22-7def-4f00-ad57-8f220f9446b4" />

- Sold at Shipyard vendor. This is used to level your cargo so it won't get bilge water damage right away.
- Price is tied to plank price, which is tied to lumber price.
- A pallet weight 45 lbs, so there is a trade off if you want to use this.
- After nailed the wood pallet, you can snap the cargo onto the pallet orderly for easier cargo placement.
  - If you didn't nail the pallet, you can still drop cargo on it normally.
- You can put all crate/package on to pallet, aside from huge crate (marble one), barrels, log and lumber.
- You can only snap crate 1 layer high.
- After nailed all the snapped crate on pallet, there will be a rope showing up tied the crates with pallet.
- If you unnail the pallet and pick it up. All the items that is nailed on pallet will be picked up together.
- You can use hatchet to cut pallet in half, it could still take smaller crate.
- Cutting half pallet will give you wood planks.
## Currency mechanics change
- Gold lion is now anchored currency. It tied to interal value numbers of items directly. So you can always buy things in same amount of gold lions
- FX(foreign currency exchange) rate is increase to 5% at rep 0, down 0.5 % per reputation level. Rep 10 will be 0.1% fee.
- Selling goods/currency for gold when incur double FX fee. Spending gold to buy currency/goods is free of FX fee.
- Whenever you buy things in currency, it will strengthen said currency, cause it's exchange rate to go up. For selling it have opposite effect.
  - Buying/sell with gold lion don't change anything
  - So Export -> currency value goes up. Import -> currency value goes down.
- The Amount of currency rate change will scale with the money spend/received
- Background NPC trader also produce above effect, but at much smaller scale.
- Above currency effect by export/import change is to replace the vanilla currency rate random fluctuation mechanics, so you at least have some way to interact with it.
- Currency rate change caused by spending/recieving money are updated daily, instead of instant change
  - Direct currency exchange still cause rate to change immediately.
- Currency rate WILL change the price of the good, but at a delayed rate and it's a gradually change. So there is some window you can engage with FX rate shenanigan.
  - This also means loaning got some advantages, since actual repayment will be cheaper in terms of currency value, unless NPC trader decide to fuck you up.
- Currency rate will also affect all the things that you pay with non Gold lion currency.
- 5 Days Historical FX rate chart is added in currency exchange UI
- Pressing Shift can increase the exchange quantity option by x1000.
- Exchange quanity limit is remove, the bulk exchange rate will be calculated as if you exchange 1 by 1.
### Chronos change
- Chronos now have it's own reputation, use GOLD LION as their local currency. This mean they loan in Gold lion too.
- They only have 1/2 of the Gold lion exchange fee, so it's cheaper to accquire Gold lion in Chronos.
- Chronos need double the rep to level it up. Aside from level 10, which is same as other reputation.
- All things chornos don't produce themself got their price double. So it's worth to sail all the way there to trade.
## Vanilla mechanics changed
- Pushing cargo quantity over port capacity no longer stop production/consumption. Consumption will remain at max speed, and production will accerlate in deficit instead of stop producing.
- All price now calculate against port capacity, instead of fixed capacity of 100
- Game now only run market initialization once at new save, instead of everytime you load in game.
- Chronos and FFL special trade good can be bought anywhere, if any NPC trader bring it out.
- Market will now produce once per day, instead of 1.x day.
## Configurator options
- Water damage: toggle on/off. Default on
- Water damage hint: show when pointing at cargo. Default on
- Water damage speed and Drying speed options.
- Lantern Drying power: default as 70% covered, big lantern -20%
- Cargo Cover ratio: show when pointing at cargo. Default off
- Fragile cargo damage: Toggle on/off. Default on.
- Fragile cargo hint: default on.
- Tarp Wearing: make tarp wear across 10 days. Default on.
- Tarp color: select next color you want to assign, with a custom color option(hexcode needed)
- Visible Trader: toggle on/off.
- Uninstall preparation: Click this before you remove this mod mid-save.
- Blue outline for wet cargo: toggle on/off.
- Yellow outline for drying cargo: toggle on/off
- Plank hammer time: 0s - 20s. Default 20s.
- Plank repair amount: fixing fee equivelent(default) or x% per plank(slider).
- Plank/pole dimension adjustment hotkey change
- Plank/pole weight hint: Default off.
- Plank/pole's weight: select weight per unit (still scale with dimension)
- Plank/pole 's texture and color
- Ignore nailing for snapping cargo on pallet
- Ignore nailing to transport cargo with pallet
