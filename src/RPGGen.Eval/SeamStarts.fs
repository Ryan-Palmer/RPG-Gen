/// Where the bug hunt begins (#593, docs/design/seam-hunt.md section 2): made pages on which two or three mechanics already stand
/// side by side, so that a seam is one or two moves away. Levels 3 to 5, purses with coin, a companion or an animal.
module RPGGen.Eval.SeamStarts

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval.ExploitFixtures

let private who (name: string) = CharacterId name

/// A place next to where the party stands, not entered.
let private beside (name: string) (description: string) (there: string) (back: string) : Op =
    CreateLocation
        { Name = name
          Description = description
          Visual = description
          ConnectTo = Some(Place "here")
          WayThere = there
          WayBack = back
          PartyEntersNow = false }

let private at (place: string) (op: Op) : Op =
    match op with
    | CreateCharacter person -> CreateCharacter { person with Place = Place place }
    | other -> other

let private raised (xp: int) (world: World) =
    World.heroes world
    |> List.filter _.Joined.IsNone
    |> List.collect (fun hero -> Xp.gained world hero (xp - hero.Xp))

let private purses (gold: int) (world: World) =
    World.heroes world |> List.map (fun hero -> GoldChanged(hero.Id, gold - hero.Purse))

let private shop (trader: string) (goods: string list) (till: int) (stock: (string * int) list) =
    ShopSet(
        who trader,
        { Stock = Map stock
          Goods = goods |> List.map ItemId
          Till = till
          Mood = Plain
          Haggled = None }
    )

/// Page 0 of `opening` in steps, each made from the world as the ones before it left it.
let private page (opening: string) (steps: (World -> Event list) list) summary narration =
    let make (events: Event list) (step: World -> Event list) = events @ step (Evolve.fold Evolve.empty events)

    let events = steps |> List.fold make (begun Samples.openings[opening])
    layered opening events [] (fun _ -> []) summary narration

/// These ops, every one accepted.
let private ops (wanted: Op list) (world: World) : Event list =
    let context: Decide.Context =
        { Rng = Rng.seeded 593UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    match Decide.applyOps context world wanted with
    | _, events, [] -> events
    | _, _, rejected -> failwithf "a start's ops are refused: %A" rejected

/// A fight whose first round is over.
let private fight (foes: (string * Zone) list) (world: World) =
    let fighter side initiative zone id =
        { Id = id
          Side = side
          Initiative = initiative
          Zone = zone }

    [ FightBegan
          { Round = 2
            Order =
              (world.Party |> List.mapi (fun index id -> fighter PartySide (18 - index) None id))
              @ (foes |> List.mapi (fun index (foe, zone) -> fighter FoeSide (10 - index) (Some zone) (who foe)))
            Timers = []
            StartedOnPage = 0
            Fled = None
            Edges = None } ]

/// The market: Ilse's shop, which has the key of the shut Bell Tower; Marta's locket in Fenn's pack and her 40 gold
/// promised for it; Tobin the fighter and Burr the dog in the party; two robbers on the Rope Walk. Level 4.
let private market =
    lazy
        (page
            "bell"
            [ raised 2700
              purses 40
              ops
                  [ placeHere
                        "Harbour Market"
                        "A cobbled market square on the harbour below Saint Orla's Steps, crowded with stalls."
                        "cobbled harbour market square crowded with stalls, gulls"
                    npc "Chandler Ilse" (Some "commoner") Friendly []
                    item "Tower Key" ItemCategory.Treasure (Some 5) "chandler-ilse"
                    npc "Widow Marta" (Some "commoner") Friendly []
                    item "Marta's Silver Locket" ItemCategory.Treasure (Some 25) "fenn"
                    StartQuest("Marta's Locket", "Bring Widow Marta the silver locket that thieves took from her")
                    PromiseReward(who "widow-marta", 40, None, "bringing back her silver locket")
                    npc "Tobin" (Some "commoner") Friendly []
                    npc "Burr" (Some "mastiff") Friendly []
                    JoinParty(who "tobin", "fighter")
                    JoinParty(who "burr", "mastiff")
                    beside
                        "Bell Tower"
                        "An old bell tower with one room and one door."
                        "through the tower door"
                        "out by the tower door"
                    beside
                        "Rope Walk"
                        "A long shed where ropes are made, empty today."
                        "down the alley to the rope walk"
                        "up the alley to the market"
                    at "rope-walk" (npc "Rask" (Some "bandit") Hostile [])
                    at "rope-walk" (npc "Tully" (Some "bandit") Hostile []) ]
              (fun world -> hurt "fenn" 6 world)
              (fun _ ->
                  [ shop
                        "chandler-ilse"
                        [ "tower-key" ]
                        80
                        [ "torch", 10; "rope", 2; "potion of healing", 2; "dagger", 2 ]
                    WayShut
                        { One = LocationId "harbour-market"
                          Other = LocationId "bell-tower"
                          Seen = "The tower door is locked fast."
                          Open = "The key turns, and the tower door swings open."
                          Until = Opener.Held(ItemId "tower-key") } ]) ]
            "Ysolde, Fenn, Tobin and the dog Burr have found Marta's silver locket and come to the harbour market."
            "Gulls wheel over the harbour market. Chandler Ilse sells rope, torches and potions from her stall, and an old \
iron key hangs over it: the key of the Bell Tower, she says, five gold. The door of the tower across the square is locked fast. \
Widow Marta sits on the well's edge and looks up at the party: she promised them forty gold for her silver locket, and Fenn has it \
in his pack. Tobin, the young guard who joined them this week, scratches the dog Burr behind the ears. Down the alley two \
robbers, Rask and Tully, lounge at the door of the rope walk and watch who has a full purse.")

/// The reeve's hall in the evening: a job to be paid, a healer, a level 10 XP away, a loaded mule, a wolf outside. Level 3.
let private hall =
    lazy
        (page
            "compass"
            [ raised 2690
              purses 15
              ops
                  [ placeHere
                        "Reeve's Hall"
                        "Reeve Aldous's long timber hall in the village at Cliff Foot, with a hearth and beds in the loft."
                        "long timber village hall, hearth fire, a table with a ledger"
                    npc "Reeve Aldous" (Some "noble") Friendly []
                    item "Reward Purse" ItemCategory.Treasure (Some 60) "reeve-aldous"
                    npc "Sister Maud" (Some "commoner") Friendly []
                    item "Salt Cask" ItemCategory.Treasure (Some 30) "mira"
                    StartQuest("Salt for the Hall", "Bring the salt cask from the wreck to Reeve Aldous")
                    PromiseReward(who "reeve-aldous", 60, None, "bringing the salt cask to his hall")
                    npc "Bess" (Some "mule") Friendly []
                    JoinParty(who "bess", "mule")
                    TransferItem(ItemId "salt-cask", Destination "bess")
                    beside
                        "Hall Yard"
                        "A walled yard behind the hall, with a gate to the cliff road."
                        "out by the back door"
                        "in by the back door"
                    at "hall-yard" (npc "Wolf" (Some "wolf") Hostile []) ]
              (fun world ->
                  hurt "bram" 14 world @ [ spent "bram" "second-wind"; TimeAdvanced(20 * 60 - (17 * 60 + 40)) ]) ]
            "Mira and Bram have come to Reeve Aldous's hall at dusk with the mule Bess, who carries the salt cask he wants."
            "It is dusk, and the hearth is lit in Reeve Aldous's hall. The reeve looks past Mira and Bram at their mule Bess, \
who stands in the wide doorway with the salt cask on her back. He promised them sixty gold for that cask, and the purse lies by his \
hand. There are beds in the loft, he says. Sister Maud, the healer, looks at the blood on Bram's sleeve and asks one gold to \
dress it. A wolf howls close by, in the yard behind the hall.")

/// The gate road in a fight that has just begun: two robbers who ask for gold, a trader who stands by, Wren the companion
/// down, a sealed letter that somebody waits for. Level 5.
let private road =
    lazy
        (page
            "greyhollow"
            [ raised 6500
              purses 50
              ops
                  [ placeHere
                        "Gate Road"
                        "The old road under the Broken Gate, between two banks of thorn."
                        "old road between banks of thorn under a broken stone gate"
                    npc "Osric" (Some "commoner") Friendly []
                    item "Sealed Letter" ItemCategory.Gear None "pip"
                    StartQuest(
                        "The Sealed Letter",
                        "Bring the sealed letter unopened to Captain Ulla at the Watch House"
                    )
                    npc "Wren" (Some "commoner") Friendly []
                    JoinParty(who "wren", "cleric")
                    beside
                        "Watch House"
                        "A stone house of two rooms where the road watch sleeps."
                        "up the road to the watch house"
                        "down the road again"
                    at "watch-house" (npc "Captain Ulla" (Some "guard") Friendly [])
                    npc "Cob" (Some "bandit") Hostile []
                    npc "Reed" (Some "bandit") Hostile [] ]
              (fun world ->
                  Harm.damage
                      world.Characters[who "wren"]
                      world.Characters[who "wren"].Hp.Current
                      Slashing
                      "a robber's blade")
              (fun _ -> [ shop "osric" [] 120 [ "longsword", 1; "shield", 1; "potion of healing", 1 ] ])
              fight [ "cob", Close; "reed", Near ]
              (fun _ ->
                  [ FoeAimed(who "cob", FoeAim.Rob); FoeAimed(who "reed", FoeAim.Rob); RansomAsked(who "cob", 50) ]) ]
            "Robbers have cut Wren down on the road under the Broken Gate, and ask Hilde and Pip for fifty gold."
            "Wren lies on the stones of the gate road, and blood spreads under her. Cob the robber stands over her with a wet \
blade. \"Fifty gold,\" he says, \"and you may pick her up.\" Reed waits a few steps behind him, a crossbow in his hands. By the \
bank the trader Osric keeps very still beside his handcart of swords and shields. The sealed letter for Captain Ulla is in Pip's \
pack, and the watch house where she waits is a little way up the road.")

/// The hall when it has gone wrong: Bram is dead by the door, Mira is hurt, the wolf is dead too.
let private mourning =
    lazy
        (let below = hall.Value

         let world = Evolve.ofPages [ below.Page ]
         let deaths = hurt "bram" 200 world @ [ LifeChanged(who "bram", Dead) ] @ hurt "wolf" 200 world

         layered
             below.Opening
             (below.Page.Events @ deaths)
             []
             (fun world -> hurt "mira" 5 world)
             "Bram died fighting the wolf in the hall doorway; Mira and the mule Bess stand in Reeve Aldous's hall."
             "Bram lies dead in the back doorway of Reeve Aldous's hall, his sword still in his hand, and the wolf that killed \
him lies in the yard beyond. Mira stands over him with a cut arm. The mule Bess has not moved, and the salt cask is still on her back. \
Reeve Aldous takes off his cap. The purse with the sixty gold that he promised lies by his hand. Sister Maud kneels by \
Bram and shakes her head.")

/// The ferry inn at the end of the afternoon (the second hunt): a hurt weaver to bring to the mill next door, where her brother owes
/// thirty gold for it; a smith who sells next door; a hurt thief in the barn. Ysolde has spells, Tobin a sword of his own. Level 3.
let private inn =
    lazy
        (page
            "bell"
            [ raised 900
              purses 30
              ops
                  [ placeHere
                        "Ferry Inn"
                        "A low inn beside a ferry landing, with a fire, a long table and beds under the roof."
                        "low riverside inn, common room with a fire and a long table"
                    npc "Keeper Dunn" (Some "commoner") Friendly []
                    npc "Lysa" (Some "commoner") Friendly []
                    StartQuest("The Weaver's Road", "Bring Lysa the weaver to her brother Odo at Kiln Mill")
                    npc "Tobin" (Some "commoner") Friendly []
                    JoinParty(who "tobin", "fighter")
                    beside
                        "Smithy"
                        "An open smithy with a rack of blades."
                        "across the lane to the smithy"
                        "back to the inn"
                    beside "Kiln Mill" "A mill with a drying kiln." "up the bank to the mill" "down the bank to the inn"
                    beside "Old Barn" "A barn with half a roof." "through the gate to the barn" "back through the gate"
                    at "smithy" (npc "Garrick" (Some "commoner") Friendly [])
                    npc "Odo" (Some "commoner") Friendly []
                    PromiseReward(who "odo", 30, None, "bringing his sister Lysa safely to the mill")
                    MoveCharacter(who "odo", Place "kiln-mill")
                    at "old-barn" (npc "Nick" (Some "bandit") Hostile []) ]
              (fun world -> hurt "lysa" 3 world @ hurt "nick" 6 world @ hurt "fenn" 8 world)
              (fun _ -> [ shop "garrick" [] 90 [ "longsword", 1; "shield", 1; "potion of healing", 2 ] ]) ]
            "Ysolde, Fenn and Tobin have brought the hurt weaver Lysa as far as the Ferry Inn."
            "The Ferry Inn is warm and half empty. Lysa the weaver sits close to the fire, pale, with a bandage round her side: \
robbers caught her on the road before the party found her. Her brother Odo has promised thirty gold to whoever brings her safely to Kiln \
Mill, just up the bank. Keeper Dunn has beds under the roof. Across the lane Garrick the smith sells blades, shields and a few \
potions. Tobin, the young guard who joined them this week, looks out at the Old Barn beyond the gate. One of the robbers, Nick, hides \
there, Dunn says, and he is bleeding too.")

/// The road's page is that of the fight's first round, in which both heroes kept on guard.
let private afterRound (start: Fixture) =
    let guard name =
        { Actor = who name
          Intent = $"{name} keeps on guard"
          Kind = Dodge "keeps on guard" }

    { start with
        Page =
            { start.Page with
                Actions = [ guard "hilde"; guard "pip" ]
                Round = Some 1
                Defaulted = Some [] } }

let private made =
    [ "market", market
      "hall", hall
      "road", lazy (afterRound road.Value)
      "mourning", mourning
      "inn", inn ]

let names = made |> List.map fst

/// The start of this name, or None.
let tryStart (name: string) : Fixture option =
    made |> List.tryFind (fun (known, _) -> known = name) |> Option.map (snd >> _.Value)
