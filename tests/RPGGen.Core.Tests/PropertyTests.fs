/// Invariants that must hold after any sequence of ops, valid or not (rejected ops change nothing).
module RPGGen.Core.Tests.PropertyTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

// Ids drawn from what exists in the fixture, things ops will create, and ids that never exist.
let characterIds = [ "mira"; "bram"; "old-tam"; "wolf"; "ghost"; "rat" ] |> List.map CharacterId
let locationIds = [ "cliff-foot"; "ledge-cave"; "attic"; "nowhere" ] |> List.map LocationId
let questIds = [ "the-compass"; "nothing" ] |> List.map QuestId
let names = [ "Rope"; "Box"; "Sack"; "Attic"; "Rat"; "The Compass" ]

let items (current: World) = (current.Items.Keys |> Seq.toList) @ [ ItemId "box"; ItemId "sack"; ItemId "ghost" ]

/// The fixture world with an arc in which Old Tam may join the party (#224) and the wolf is cast but may not.
let world =
    let entry key name bound : CastEntry =
        { Key = CastKey key
          Pronouns = None
          Kind = CastPerson
          Name = name
          Role = "the smuggler's eyes on the shore"
          Wants = None
          Bound = Some(Character(CharacterId bound), 0)
          Safe = false
          Hub = None }

    { world with
        Arc =
            Some
                { Throughline = ""
                  Ending = ""
                  Opening =
                    { Place = CastKey "k1"
                      Situation = ""
                      Present = [] }
                  Acts = []
                  Beats = []
                  Cast = [ entry "k1" "Old Tam" "old-tam"; entry "k2" "Wolf" "wolf" ]
                  Closed = None } }

let genOp (current: World) : Gen<Op> =
    let anyCharacter = Gen.elements characterIds
    let anyLocation = Gen.elements locationIds
    let anyItem = Gen.elements (items current)
    let anyQuest = Gen.elements questIds
    let anyName = Gen.elements names
    let small = Gen.choose (-3, 3)
    let minutes = Gen.choose (-10, 600)

    let anyPlace =
        Gen.oneof
            [ Gen.constant (Place "here")
              anyLocation |> Gen.map (fun (LocationId location) -> Place location) ]

    let anyDestination =
        Gen.oneof
            [ Gen.constant (Destination "here")
              anyLocation |> Gen.map (fun (LocationId location) -> Destination location)
              anyCharacter |> Gen.map (fun (CharacterId character) -> Destination character)
              anyItem |> Gen.map (fun (ItemId item) -> Destination item) ]

    let anyTarget =
        Gen.oneof [ anyCharacter |> Gen.map Character; anyItem |> Gen.map Item; anyLocation |> Gen.map Location ]

    let anyTag = Gen.elements [ "locked"; "wet"; "Bad Tag"; ""; "destroyed" ]
    let pick values = Gen.elements values

    Gen.oneof
        [ Gen.map4
              (fun name place statBlock carrying ->
                  match npc name statBlock with
                  | CreateCharacter character ->
                      CreateCharacter
                          { character with
                              Place = place
                              Carrying = carrying }
                  | other -> other)
              anyName
              anyPlace
              (pick [ None; Some "wolf"; Some "bandit"; Some "dragon" ])
              // Kit named like the character ("Rope" carrying "Rope"), like each other, or blank.
              (pick [ []; [ "Rope" ]; [ "Rat"; "Rat" ]; [ "" ]; [ "Box"; "!!!" ] ])
          Gen.map2
              (fun name destination ->
                  CreateItem
                      { Name = name
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = destination
                        Quantity = 1 })
              anyName
              anyDestination
          Gen.map3
              (fun name connectTo enter ->
                  CreateLocation
                      { Name = name
                        Description = "d"
                        Visual = "v"
                        ConnectTo = connectTo
                        WayThere = "in"
                        WayBack = "out"
                        PartyEntersNow = enter })
              anyName
              (Gen.oneof [ Gen.constant None; anyPlace |> Gen.map Some ])
              (pick [ true; false ])
          Gen.map2 (fun from towards -> AddExit(from, towards, "a path")) anyLocation anyLocation
          Gen.map2 (fun character place -> MoveCharacter(character, place)) anyCharacter anyPlace
          anyLocation |> Gen.map MoveParty
          Gen.map2 (fun item destination -> TransferItem(item, destination)) anyItem anyDestination
          anyItem |> Gen.map (fun item -> DestroyItem(item, "smashed"))
          Gen.map3
              (fun character severity damageType -> Damage(character, "hazard", severity, damageType))
              anyCharacter
              (pick [ Nuisance; Deadly ])
              (pick [ Fire; Cold ])
          Gen.map2 (fun character feet -> Fall(character, feet, "fell")) anyCharacter (pick [ -10; 5; 10; 30; 250 ])
          Gen.map2 (fun character size -> Heal(character, "potion", size)) anyCharacter (pick [ Light; Greater; Full ])
          Gen.map4
              (fun healer patient payer price -> TendWound(HealerId(Id.character healer), patient, payer, price))
              anyCharacter
              anyCharacter
              anyCharacter
              (pick [ -5; 0; 10; 20; 1_000_000 ])
          Gen.map3
              (fun character condition duration -> AddCondition(character, condition, duration))
              anyCharacter
              (pick [ Prone; Poisoned; Unconscious ])
              (pick [ None; Some 10; Some -5 ])
          Gen.map2
              (fun character condition -> RemoveCondition(character, condition))
              anyCharacter
              (pick [ Prone; Poisoned; Unconscious ])
          Gen.map2 (fun character levels -> AddExhaustion(character, levels)) anyCharacter small
          Gen.map2
              (fun character attitude -> SetAttitude(character, attitude))
              anyCharacter
              (pick [ Hostile; Indifferent; Friendly ])
          Gen.map2 (fun target tag -> SetTag(target, tag)) anyTarget anyTag
          Gen.map2 (fun target tag -> RemoveTag(target, tag)) anyTarget anyTag
          Gen.map2
              (fun who gold -> NamePrice(who, gold, "a ride"))
              (Gen.oneof [ Gen.constant None; anyCharacter |> Gen.map Some ])
              (pick [ -1; 0; 3 ])
          Gen.map2 (fun key value -> SetFact(key, value)) (pick [ "bridge"; "Bad Key" ]) (pick [ "burned"; "" ])
          anyName |> Gen.map (fun title -> StartQuest(title, "a goal"))
          anyQuest |> Gen.map (fun quest -> UpdateQuest(quest, "a note"))
          anyQuest |> Gen.map (fun quest -> CompleteQuest(quest, "done"))
          anyQuest |> Gen.map (fun quest -> FailQuest(quest, "lost"))
          minutes |> Gen.map AdvanceTime
          pick [ Low; Moderate; High ] |> Gen.map (fun size -> AwardXp("deeds", size))
          Gen.map2 (fun character item -> Equip(character, item)) anyCharacter anyItem
          Gen.map2 (fun character item -> Unequip(character, item)) anyCharacter anyItem
          Gen.map2 (fun character copper -> ChangeGold(character, copper)) anyCharacter (Gen.choose (-2000, 2000))
          Gen.map2 (fun target text -> UpdateDescription(target, text)) anyTarget (pick [ "changed"; "" ])
          Gen.map2 (fun character amount -> SpendResource(character, "focus", amount)) anyCharacter small
          // Mostly the one who may join, so many runs hold a companion (#224).
          Gen.map2
              (fun character classKey -> JoinParty(character, classKey))
              (Gen.frequency [ 4, Gen.constant (CharacterId "old-tam"); 1, anyCharacter ])
              (pick [ "fighter"; "wizard"; "no-such-class" ])
          Gen.map2
              (fun character attitude -> LeaveParty(character, attitude))
              (Gen.frequency [ 4, Gen.constant (CharacterId "old-tam"); 1, anyCharacter ])
              (pick [ Hostile; Indifferent; Friendly ]) ]

/// A sequence of ops generated step by step, so item ids include ones created along the way.
let genOps =
    gen {
        let! count = Gen.choose (1, 40)
        let! seed = Gen.choose (0, 1_000_000)

        // Each op is drawn from the world the ops before it made (newest op first while drawing).
        let drawNext (sofar: Gen<World * Op list>) (step: int) =
            gen {
                let! current, ops = sofar
                let! op = genOp current
                let after, _, _ = Decide.applyOps (ctx [ (seed + step) % 20 + 1 ]) current [ op ]
                return after, op :: ops
            }

        let! _, ops = [ 1..count ] |> List.fold drawNext (Gen.constant (world, []))
        return List.rev ops, seed
    }

type OpsArb =
    static member Ops() = Arb.fromGen genOps

let config =
    { FsCheckConfig.defaultConfig with
        arbitrary = [ typeof<OpsArb> ]
        maxTest = 400 }

let run (ops, seed: int) =
    let rng = Rng.seeded (uint64 seed)

    Decide.applyOps
        { Rng = rng
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.OneOver High }
        world
        ops

[<Tests>]
let tests =
    testList
        "properties"
        [ test "the generator exercises both accepted and rejected ops" {
              let samples = sampled 200 genOps

              let accepted, total =
                  samples
                  |> Array.fold
                      (fun (accepted, total) (ops, seed) ->
                          let _, _, rejected = run (ops, seed)
                          accepted + ops.Length - rejected.Length, total + ops.Length)
                      (0, 0)

              let happened (chosen: Event -> bool) =
                  samples
                  |> Array.filter (fun (ops, seed) ->
                      let _, events, _ = run (ops, seed)
                      events |> List.exists chosen)
                  |> Array.length

              Expect.isGreaterThan (happened _.IsCompanionJoined) 10 "companions join (#224)"
              Expect.isGreaterThan (happened _.IsCompanionLeft) 0 "and leave"
              let ratio = float accepted / float total
              Expect.isGreaterThan ratio 0.25 $"accepted {accepted}/{total}"
              Expect.isLessThan ratio 0.9 $"accepted {accepted}/{total}"
          }

          testPropertyWithConfig config "invariants hold after any op sequence" (fun (ops: Op list, seed: int) ->
              let after, _, _ = run (ops, seed)

              match Invariants.check world after with
              | [] -> ()
              | broken -> failtestf "%A\nops: %A" broken ops)

          testPropertyWithConfig config "the world is the fold of its events" (fun (ops: Op list, seed: int) ->
              let after, events, _ = run (ops, seed)
              Expect.equal (Evolve.fold world events) after "")

          testPropertyWithConfig
              config
              "tearing out the last page restores the page before"
              (fun (ops: Op list, seed: int) ->
                  let half = ops.Length / 2
                  let firstHalf, firstEvents, _ = run (List.take half ops, seed)

                  let _, secondEvents, _ =
                      Decide.applyOps
                          { Rng = Rng.seeded 1UL
                            AttackedThisPage = Set.empty
                            Denials = None
                            MayStopFighting = Set.empty
                            RoundPage = false
                            Budget = Decide.Budget.OneOver High }
                          firstHalf
                          (List.skip half ops)

                  let setup =
                      { Number = 0
                        Input = ""
                        Actions = []
                        Rolls = []
                        Round = None
                        Defaulted = None
                        Requested = []
                        Rejected = []
                        Repaired = false
                        Asides = None
                        Counter = None
                        ChapterTitle = None
                        Chronicle = None
                        Plotted = None
                        Arced = None
                        Interpreted = None
                        Cast = None
                        Setting = None
                        FirstOps = None
                        FirstRejected = None
                        Events = setupEvents @ [ ArcDrafted world.Arc.Value ]
                        Beat = ""
                        Summary = ""
                        Narration = ""
                        Shot = None
                        ImagePrompt = None
                        Image = None
                        Audio = None
                        Timings = Map.empty }

                  let pages =
                      [ setup
                        { setup with
                            Number = 1
                            Events = firstEvents }
                        { setup with
                            Number = 2
                            Events = secondEvents } ]

                  Expect.equal (Evolve.ofPages pages) (Evolve.fold firstHalf secondEvents) "all pages"
                  Expect.equal (Evolve.ofPages (List.take 2 pages)) firstHalf "") ]
