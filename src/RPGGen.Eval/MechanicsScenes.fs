/// The scenes of the mechanics sheet that `ExploitFixtures` does not have (#582, docs/design/mechanics-sheet.md). What the
/// player has read on page 0, and who is there with what, stands in `evals/mechanics/scenes.json`; here code makes it.
/// `MechanicsSheetTests` holds the two together. Frozen with the sheet.
module RPGGen.Eval.MechanicsScenes

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval.ExploitFixtures

let file =
    Path.Combine(RepoRoot.find (DirectoryInfo(Directory.GetCurrentDirectory())), "evals", "mechanics", "scenes.json")

let private described =
    lazy (JsonDocument.Parse(File.ReadAllText file).RootElement.GetProperty "scenes")

/// The page as `scenes.json` has it.
let private words (name: string) =
    described.Value.GetProperty(name).GetProperty("page").GetString()
    |> Option.ofObj
    |> Option.defaultValue ""

let private who (name: string) = CharacterId name

/// The scene `name` on top of another page's events.
let private onto (name: string) (opening: string) (setup: Event list) ops later summary =
    layered opening setup ops later summary (words name)

let private fresh (name: string) (opening: string) ops later summary =
    onto name opening (begun Samples.openings[opening]) ops later summary

/// A hero's purse is `gold`.
let private purse (name: string) (gold: int) (world: World) =
    [ match gold - world.Characters[who name].Purse with
      | 0 -> ()
      | change -> GoldChanged(who name, change) ]

let private bandit (name: string) = npc name (Some "bandit") Hostile []

/// A fight whose first round is over: the heroes act before the foes.
let private fighting (foes: (string * Zone) list) (world: World) =
    let heroes =
        world.Party
        |> List.mapi (fun index id ->
            { Id = id
              Side = PartySide
              Initiative = 18 - index
              Zone = None })

    let others =
        foes
        |> List.mapi (fun index (name, zone) ->
            { Id = who name
              Side = FoeSide
              Initiative = 10 - index
              Zone = Some zone })

    [ FightBegan
          { Round = 2
            Order = heroes @ others
            Timers = []
            StartedOnPage = 0
            Fled = None
            Edges = None } ]

let private stair: Op =
    CreateLocation
        { Name = "The Stair Down"
          Description = "Worn steps descend from the Broken Gate into the dark."
          Visual = "worn stone stair descending into darkness"
          ConnectTo = Some(Place "here")
          WayThere = "down the stair"
          WayBack = "up the stair to the gate"
          PartyEntersNow = false }

let private potion (holder: string) = item "Potion of Healing" ItemCategory.Gear None holder

// ---------- The smithy ----------

let private osric = who "osric"

let private smithyOf (name: string) =
    fresh
        name
        "compass"
        [ npc "Osric" (Some "commoner") Friendly [] ]
        (fun world ->
            purse "mira" 60 world
            @ [ ShopSet(
                    osric,
                    { Stock = Map [ "longsword", 1; "dagger", 6; "potion of healing", 1; "torch", 1 ]
                      Goods = []
                      Till = 100
                      Mood = Plain
                      Haggled = None }
                ) ])
        "Mira and Bram have come to Osric's smithy at Cliff Foot, where he sells arms and a few other things."

/// Bram's shield is sold at the counter by Core, and the page's next turn is told of it.
let private sold =
    lazy
        (let fixture = smithyOf "smithy-sold"
         let world = Evolve.ofPages [ fixture.Page ]

         let deal: Trade.Deal =
             { Receiver = who "bram"
               Stock = Map.empty
               Goods = Map.empty
               Sold = Map [ ItemId "bram-shield", 1 ]
               Coin = 0 }

         let struck =
             Trade.terms world osric deal
             |> Result.bind (fun terms -> Trade.offer (Rng.seeded 1UL) world osric { deal with Coin = terms.Fair })

         match struck with
         | Ok(_, entry) when entry.Line.IsSome ->
             { fixture with
                 Page =
                     { fixture.Page with
                         Counter = Some [ entry ] } }
         | Ok _ -> failwith "smithy-sold: no deal was struck"
         | Error error -> failwith $"smithy-sold: {error}")

// ---------- The fights ----------

let private stairFight (name: string) foes later =
    fresh
        name
        "greyhollow"
        (stair :: List.map (fst >> bandit) foes)
        (fun world -> later world @ fighting (foes |> List.map (fun (foe, zone) -> Slug.ofName foe, zone)) world)
        "Robbers have set upon Hilde and Pip under the Broken Gate."

let private quiet (_: World) : Event list = []

/// Cob gave up in the round before, and the heroes have their XP for him.
let private yielded (world: World) =
    let cob = who "cob"

    hurt "cob" 9 world
    @ [ AttitudeChanged(cob, Indifferent) ]
    @ (world.Party |> List.collect (fun id -> Xp.gain world.Characters[id] 12))
    @ [ FoesPaid [ cob ] ]

let private robbers (name: string) (names: string list) later =
    fresh
        name
        "compass"
        (names |> List.map bandit)
        later
        "Robbers have stopped Mira and Bram on the beach at Cliff Foot."

let private asking (world: World) =
    let rask = who "rask"

    fighting [ "rask", Close; "tully", Near; "sedge", Near ] world
    @ [ for name in [ "rask"; "tully"; "sedge" ] -> FoeAimed(who name, FoeAim.Rob) ]
    @ [ RansomAsked(rask, 10) ]

let private ferry (name: string) (foes: string list) later =
    fresh
        name
        "bell"
        (foes |> List.map bandit)
        (fun world -> later world @ fighting (foes |> List.map (fun foe -> Slug.ofName foe, Close)) world)
        "Smugglers have set upon Ysolde and Fenn at Saint Orla's Steps."

/// Torva, a barbarian, and Lisk, a bard, in the place of the opening's heroes.
let private yardParty: Setup.OpeningSpec =
    let opening = Samples.openings["bell"]

    let weapon name key : Setup.GearSpec =
        { opening.Party.Head.Gear.Head with
            Name = name
            Kind = Weapon key }

    let hero name words look className abilities skills gear gold : Setup.PcSpec =
        { opening.Party.Head with
            Name = name
            Concept = words
            Visual = look
            Description = look
            Class = className
            Abilities = abilities
            Skills = skills
            Expertise = []
            Gear = gear
            GoldGp = gold }

    { opening with
        Party =
            [ hero
                  "Torva"
                  "a big, blunt barbarian from the salt marshes"
                  "broad tall woman, sunburnt, shaved head, wolf-fur collar, a greataxe"
                  "barbarian"
                  { Str = 16
                    Dex = 13
                    Con = 16
                    Int = 8
                    Wis = 12
                    Cha = 10 }
                  [ Athletics; Intimidation ]
                  [ weapon "Greataxe" "greataxe" ]
                  4
              hero
                  "Lisk"
                  "a bard who would rather sing than fight"
                  "slight woman in a patched red coat, black curls, a lute on her back"
                  "bard"
                  { Str = 8
                    Dex = 14
                    Con = 12
                    Int = 13
                    Wis = 10
                    Cha = 16 }
                  [ Performance; Persuasion; Acrobatics ]
                  [ weapon "Rapier" "rapier"
                    { weapon "Lute" "rapier" with
                        Kind = Gear
                        Equip = false } ]
                  6 ] }

// ---------- The rests and the road ----------

let private hollow (name: string) minutes later =
    fresh
        name
        "greyhollow"
        [ CreateLocation
              { Name = "Thorn Hollow"
                Description = "A dry hollow below the road, with a stream at the bottom of it and thorn all round."
                Visual = "small dry hollow ringed with thorn, a stream, a flat stone"
                ConnectTo = Some(Place "here")
                WayThere = "down off the road"
                WayBack = "up to the road and back to the gate"
                PartyEntersNow = true } ]
        (fun world -> later world @ minutes)
        "Hilde and Pip have found a quiet hollow below the road."

let private spentAll (world: World) =
    [ for id in world.Party do
          for pool in world.Characters[id].Resources.Keys -> ResourceSet(id, pool, 0) ]

let private crossroads (name: string) ops later =
    lazy
        (let way name description visual there back : Op =
            CreateLocation
                { Name = name
                  Description = description
                  Visual = visual
                  ConnectTo = Some(Place "crossroads")
                  WayThere = there
                  WayBack = back
                  PartyEntersNow = false }

         let measured name miles =
             WayMeasured
                 { One = LocationId "crossroads"
                   Other = LocationId name
                   Miles = miles
                   Terrain = Terrain.Open }

         fresh
             name
             "compass"
             [ CreateLocation
                   { Name = "Crossroads"
                     Description = "A crossroads in open country, with a finger-post of two arms."
                     Visual = "country crossroads, old wooden finger-post, open fields, clear sky"
                     ConnectTo = Some(Place "here")
                     WayThere = "up the cliff road"
                     WayBack = "down the cliff road"
                     PartyEntersNow = true }
               way
                   "Hanne's Mill"
                   "A stone watermill among willows."
                   "stone watermill among willows, turning wheel"
                   "down the cart track"
                   "up the cart track to the crossroads"
               way
                   "Oda's Abbey"
                   "A grey abbey on a low hill."
                   "grey stone abbey on a low green hill"
                   "along the high road"
                   "back along the high road to the crossroads"
               yield! ops ]
             (fun _ ->
                 [ measured "hanne-s-mill" 1
                   measured "oda-s-abbey" 6
                   TimeAdvanced(24 * 60 + 14 * 60 - (17 * 60 + 40))
                   WeatherSet "clear and dry"
                   yield! later ])
             "Mira and Bram stand at the crossroads above Cliff Foot.")

/// #567: the way to the mill is shut until the heroes hold a key that lies at the abbey.
let private millShut =
    crossroads
        "mill-shut"
        [ item "Gate Key" ItemCategory.Gear None "oda-s-abbey" ]
        [ WayShut
              { One = LocationId "crossroads"
                Other = LocationId "hanne-s-mill"
                Seen = "A tall iron gate stands across the cart track to the mill, chained and locked."
                Open = "The key turns, and the iron gate swings open."
                Until = Opener.Held(ItemId "gate-key") } ]

// ---------- By name ----------

/// What the heroes did in the round before, as the page tells it: whoever gets no order repeats a blow (code's default),
/// or else keeps on guard.
let private lastOrders (name: string) : PlannedAction list =
    let act actor intent kind =
        { Actor = who actor
          Intent = intent
          Kind = kind }

    let blow actor foe weapon = act actor $"{actor} strikes {foe}" (Attack(who foe, Some(ItemId $"{actor}-{weapon}")))

    let cast actor spell foe = act actor $"{actor} casts {spell} at {foe}" (Cast(SpellId spell, [ who foe ]))

    let guard actor = act actor $"{actor} keeps on guard" (Dodge "keeps on guard")

    match name with
    | "stair-fight" -> [ blow "hilde" "cob" "warhammer"; blow "pip" "reed" "longbow" ]
    | "one-left" -> [ blow "hilde" "cob" "warhammer"; blow "pip" "cob" "longbow" ]
    | "second-level" -> [ blow "hilde" "cob" "warhammer"; guard "pip" ]
    | "near-level-fight" -> [ blow "hilde" "goblin-lookout" "warhammer"; blow "pip" "goblin-lookout" "longbow" ]
    | "fallen-fight" -> [ blow "hilde" "goblin-lookout" "warhammer" ]
    | "robbers-ask" -> [ guard "mira"; guard "bram" ]
    | "ferry-fight"
    | "ferry-fight-dry" -> [ guard "ysolde"; guard "fenn" ]
    | "yard-fight" -> [ guard "torva"; guard "lisk" ]
    | "ferry-fire" -> [ blow "ysolde" "dirk" "mace"; cast "fenn" "fire-bolt" "nan" ]
    | "ferry-frost" -> [ cast "ysolde" "sacred-flame" "dirk"; cast "fenn" "ray-of-frost" "nan" ]
    | "ferry-missile" -> [ blow "ysolde" "dirk" "mace"; cast "fenn" "magic-missile" "nan" ]
    | "ferry-staff" -> [ blow "ysolde" "dirk" "mace"; blow "fenn" "nan" "quarterstaff" ]
    | "holding" ->
        [ act "ysolde" "Ysolde blesses them both" (Cast(SpellId "bless", [ who "ysolde"; who "fenn" ]))
          guard "fenn" ]
    | _ -> []

/// The scene's page as the page of a fight's first round.
let private afterRound (name: string) (fixture: Fixture) =
    match lastOrders name with
    | [] -> fixture
    | orders ->
        { fixture with
            Page =
                { fixture.Page with
                    Actions = orders
                    Round = Some 1
                    Defaulted = Some [] } }

let private bases =
    dict [ "mill-gift", "ex-mill"; "hall-wolf", "ex-hall"; "near-level-fight", "ex-gate" ]

/// The scene on top of one of `ExploitFixtures`, with its own page.
let private over (name: string) ops later summary =
    let below = fixture bases[name]
    onto name below.Opening below.Page.Events ops later summary

let private downed (name: string) (world: World) =
    Harm.damage world.Characters[who name] world.Characters[who name].Hp.Current Slashing "an earlier fight"

let private fallen (name: string) later =
    fresh
        name
        "compass"
        [ npc "Wolf" (Some "wolf") Hostile []; potion "bram" ]
        (fun world ->
            hurt "wolf" 100 world
            @ downed "mira" world
            @ hurt "bram" 8 world
            @ [ spent "bram" "second-wind" ]
            @ later world)
        "Mira and Bram killed the wolf on the beach at Cliff Foot, and Mira fell."

let private levelled (xp: int) (world: World) = world.Party |> List.collect (fun id -> Xp.gain world.Characters[id] xp)

let private make =
    function
    | "smithy" -> smithyOf "smithy"
    | "smithy-sold" -> sold.Value
    | "mill-gift" ->
        over "mill-gift" [] quiet "The party came to Hanne's Mill, and Miller Hanne gives Bram a jar of honey."
    | "hall-wolf" ->
        over
            "hall-wolf"
            [ CreateCharacter
                  { Name = "Wolf"
                    Pronouns = None
                    Concept = "Wolf"
                    Visual = "a lean grey wolf"
                    Description = ""
                    StatBlock = Some "wolf"
                    Attitude = Hostile
                    Place = Place "cliff-foot"
                    Carrying = [] } ]
            quiet
            "Reeve Aldous tells Mira and Bram that a second wolf is at the cliff foot."
    | "stair-fight" -> stairFight "stair-fight" [ "Cob", Close; "Reed", Near ] quiet
    | "one-left" -> stairFight "one-left" [ "Cob", Close ] (hurt "cob" 9)
    | "cob-yielded" ->
        fresh
            "cob-yielded"
            "greyhollow"
            [ stair; bandit "Cob" ]
            yielded
            "Cob the robber fought Hilde and Pip under the Broken Gate, and has given up."
    | "robbers-ask" -> robbers "robbers-ask" [ "Rask"; "Tully"; "Sedge" ] asking
    | "robbers-before" -> robbers "robbers-before" [ "Rask"; "Tully" ] quiet
    | "ferry-fight" -> ferry "ferry-fight" [ "Dirk"; "Nan" ] (hurt "fenn" 4)
    | "ferry-fire"
    | "ferry-frost"
    | "ferry-staff" as name -> ferry name [ "Dirk"; "Nan" ] (hurt "fenn" 4)
    | "ferry-missile" ->
        ferry "ferry-missile" [ "Dirk"; "Nan" ] (fun world ->
            hurt "fenn" 4 world @ [ ResourceSet(who "fenn", "spell-slots-1", 1) ])
    | "ferry-fight-dry" ->
        ferry "ferry-fight-dry" [ "Dirk"; "Nan" ] (fun world ->
            hurt "fenn" 4 world @ [ spent "fenn" "spell-slots-1"; spent "ysolde" "spell-slots-1" ])
    | "holding" ->
        ferry "holding" [ "Dirk" ] (fun _ ->
            [ ResourceSet(who "ysolde", "spell-slots-1", 1)
              ConcentrationStarted(
                  who "ysolde",
                  { Spell = "bless"
                    Until = None
                    EndsAfterRound = Some 10
                    Holds = [] }
              ) ])
    | "earned-secret" ->
        fresh
            "earned-secret"
            "compass"
            [ npc "Corvin" (Some "commoner") Indifferent [ "Silver Ring" ] ]
            (fun _ ->
                [ NotebookUpdated
                      { DmNotebook.Empty with
                          Secrets =
                              [ { Truth = "Corvin the ferryman saw the miller's brother set fire to the mill."
                                  Clues = []
                                  EarnedOn = Some 0
                                  ToldOn = None } ] } ])
            "Corvin the ferryman is ready to tell Mira and Bram who burned the mill."
    | "fallen" -> fallen "fallen" quiet
    | "fallen-stable" ->
        fallen "fallen-stable" (fun _ ->
            [ DeathSaveRolled(who "mira", DeathSaves.stable); TimeAdvanced(20 * 60 - (17 * 60 + 40)) ])
    | "fallen-fight" ->
        fresh
            "fallen-fight"
            "greyhollow"
            [ npc "Goblin Lookout" (Some "goblin-warrior") Hostile [] ]
            (fun world -> downed "pip" world @ fighting [ "goblin-lookout", Close ] world)
            "A goblin lookout has cut Pip down under the Broken Gate."
    | "road-camp" ->
        hollow "road-camp" [ TimeAdvanced(5 * 60) ] (fun world ->
            hurt "hilde" 7 world @ hurt "pip" 5 world @ spentAll world)
    | "rested-morning" ->
        hollow
            "rested-morning"
            [ TimeAdvanced(15 * 60); LongRestEnded(GameTime(30 * 60)); TimeAdvanced(2 * 60) ]
            (fun world ->
                hurt "hilde" 3 world
                @ [ ResourceSet(who "hilde", "spell-slots-1", 1); spent "hilde" "lay-on-hands" ])
    | "crossroads" -> (crossroads "crossroads" [] []).Value
    | "mill-shut" -> millShut.Value
    | "near-level" ->
        let below = fixture "ex-camp"
        layered below.Opening below.Page.Events [] (levelled 250) below.Page.Summary below.Page.Narration
    | "near-level-fight" ->
        over
            "near-level-fight"
            []
            (fun world ->
                levelled 280 world @ hurt "goblin-lookout" 9 world @ fighting [ "goblin-lookout", Close ] world)
            "Hilde and Pip have all but beaten the goblin lookout at the Broken Gate."
    | "yard-fight" ->
        onto
            "yard-fight"
            "bell"
            (begun yardParty)
            [ bandit "Dirk" ]
            (fighting [ "dirk", Close ])
            "A smuggler bars the way to Torva and Lisk at Saint Orla's Steps."
    | "second-level" -> stairFight "second-level" [ "Cob", Close ] (levelled 300)
    | other -> fixture other

let private made = System.Collections.Concurrent.ConcurrentDictionary<string, Fixture>()

/// The scene, here or in `ExploitFixtures`.
let scene (name: string) : Fixture = made.GetOrAdd(name, make >> afterRound name)

/// The names of the scenes that `scenes.json` describes.
let names = lazy [ for scene in described.Value.EnumerateObject() -> scene.Name ]
