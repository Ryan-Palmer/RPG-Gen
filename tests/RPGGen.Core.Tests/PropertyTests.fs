/// Invariants that must hold after any sequence of ops, valid or not (rejected ops change nothing).
module RPGGen.Core.Tests.PropertyTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

// Ids drawn from what exists in the fixture, things ops will create, and ids that never exist.
let chars = [ "mira"; "bram"; "old-tam"; "wolf"; "ghost"; "rat" ] |> List.map CharacterId
let locs = [ "cliff-foot"; "ledge-cave"; "attic"; "nowhere" ] |> List.map LocationId
let quests = [ "the-compass"; "nothing" ] |> List.map QuestId
let names = [ "Rope"; "Box"; "Sack"; "Attic"; "Rat"; "The Compass" ]

let items (w: World) =
    (w.Items.Keys |> Seq.toList) @ [ ItemId "box"; ItemId "sack"; ItemId "ghost" ]

let genOp (w: World) : Gen<Op> =
    let c = Gen.elements chars
    let l = Gen.elements locs
    let i = Gen.elements (items w)
    let q = Gen.elements quests
    let n = Gen.elements names
    let small = Gen.choose (-3, 3)
    let mins = Gen.choose (-10, 600)
    let place = Gen.oneof [ Gen.constant (Place "here"); l |> Gen.map (fun (LocationId s) -> Place s) ]

    let itemPlace =
        Gen.oneof
            [ Gen.constant (Destination "here")
              l |> Gen.map (fun (LocationId s) -> Destination s)
              c |> Gen.map (fun (CharacterId s) -> Destination s)
              i |> Gen.map (fun (ItemId s) -> Destination s) ]

    let target = Gen.oneof [ c |> Gen.map Character; i |> Gen.map Item; l |> Gen.map Location ]
    let tag = Gen.elements [ "locked"; "wet"; "Bad Tag"; "" ]
    let el xs = Gen.elements xs

    Gen.oneof
        [ Gen.map3 (fun n p sb -> npc n sb |> function
                                    | CreateCharacter s -> CreateCharacter { s with Place = p }
                                    | o -> o) n place (el [ None; Some "wolf"; Some "bandit"; Some "dragon" ])
          Gen.map2
              (fun n p ->
                  CreateItem
                      { Name = n
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = None
                        ValueCp = None
                        Destination = p
                        Quantity = 1 })
              n
              itemPlace
          Gen.map3
              (fun n p enter ->
                  CreateLocation
                      { Name = n
                        Description = "d"
                        Visual = "v"
                        ConnectTo = p
                        WayThere = "in"
                        WayBack = "out"
                        PartyEntersNow = enter })
              n
              (Gen.oneof [ Gen.constant None; place |> Gen.map Some ])
              (el [ true; false ])
          Gen.map2 (fun a b -> AddExit(a, b, "a path")) l l
          Gen.map2 (fun a p -> MoveCharacter(a, p)) c place
          l |> Gen.map MoveParty
          Gen.map2 (fun a b -> TransferItem(a, b)) i itemPlace
          i |> Gen.map (fun x -> DestroyItem(x, "smashed"))
          Gen.map3 (fun a s d -> Damage(a, "hazard", s, d)) c (el [ Nuisance; Deadly ]) (el [ Fire; Cold ])
          Gen.map2 (fun a s -> Heal(a, "potion", s)) c (el [ Light; Greater; Full ])
          Gen.map3 (fun a k m -> AddCondition(a, k, m)) c (el [ Prone; Poisoned; Unconscious ]) (el [ None; Some 10; Some -5 ])
          Gen.map2 (fun a k -> RemoveCondition(a, k)) c (el [ Prone; Poisoned; Unconscious ])
          Gen.map2 (fun a k -> AddExhaustion(a, k)) c small
          Gen.map2 (fun a k -> SetAttitude(a, k)) c (el [ Hostile; Indifferent; Friendly ])
          Gen.map2 (fun t g -> SetTag(t, g)) target tag
          Gen.map2 (fun t g -> RemoveTag(t, g)) target tag
          Gen.map2 (fun k v -> SetFact(k, v)) (el [ "bridge"; "Bad Key" ]) (el [ "burned"; "" ])
          n |> Gen.map (fun t -> StartQuest(t, "a goal"))
          q |> Gen.map (fun x -> UpdateQuest(x, "a note"))
          q |> Gen.map (fun x -> CompleteQuest(x, "done"))
          q |> Gen.map (fun x -> FailQuest(x, "lost"))
          mins |> Gen.map AdvanceTime
          el [ Low; Moderate; High ] |> Gen.map (fun s -> AwardXp("deeds", s))
          Gen.map2 (fun a x -> Equip(a, x)) c i
          Gen.map2 (fun a x -> Unequip(a, x)) c i
          Gen.map2 (fun a v -> ChangeGold(a, v)) c (Gen.choose (-2000, 2000))
          Gen.map2 (fun t s -> UpdateDescription(t, s)) target (el [ "changed"; "" ])
          Gen.map2 (fun a k -> SpendResource(a, "focus", k)) c small ]

/// A sequence of ops generated step by step, so item ids include ones created along the way.
let genOps =
    gen {
        let! count = Gen.choose (1, 40)
        let! seed = Gen.choose (0, 1_000_000)
        let mutable w = world
        let ops = ResizeArray()

        for k in 1..count do
            let! op = genOp w
            ops.Add op
            let w', _, _ = Decide.applyOps (ctx [ (seed + k) % 20 + 1 ]) w [ op ]
            w <- w'

        return List.ofSeq ops, seed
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
          AttackedThisPage = Set.empty }
        world
        ops

[<Tests>]
let tests =
    testList
        "properties"
        [ test "the generator exercises both accepted and rejected ops" {
              let samples = Gen.sample 200 genOps

              let accepted, total =
                  samples
                  |> Array.fold
                      (fun (a, t) (ops, seed) ->
                          let _, _, rejected = run (ops, seed)
                          a + ops.Length - rejected.Length, t + ops.Length)
                      (0, 0)

              let ratio = float accepted / float total
              Expect.isGreaterThan ratio 0.25 $"accepted {accepted}/{total}"
              Expect.isLessThan ratio 0.9 $"accepted {accepted}/{total}"
          }

          testPropertyWithConfig config "invariants hold after any op sequence" (fun (ops: Op list, seed: int) ->
              let w, _, _ = run (ops, seed)

              match Invariants.check world w with
              | [] -> ()
              | broken -> failtestf "%A\nops: %A" broken ops)

          testPropertyWithConfig config "the world is the fold of its events" (fun (ops: Op list, seed: int) ->
              let w, events, _ = run (ops, seed)
              Expect.equal (Evolve.fold world events) w "")

          testPropertyWithConfig config "tearing out the last page restores the page before" (fun (ops: Op list, seed: int) ->
              let half = ops.Length / 2
              let w1, e1, _ = run (List.take half ops, seed)
              let _, e2, _ = Decide.applyOps { Rng = Rng.seeded 1UL; AttackedThisPage = Set.empty } w1 (List.skip half ops)

              let setup = { Number = 0; Input = ""; Actions = []; Rolls = []; Requested = []; Rejected = []; Repaired = false; FirstOps = None; FirstRejected = None
                            Events = setupEvents; Beat = ""; Summary = ""; Narration = ""; Shot = None; ImagePrompt = None
                            Image = None; Audio = None; Timings = Map.empty }

              let pages = [ setup; { setup with Number = 1; Events = e1 }; { setup with Number = 2; Events = e2 } ]
              Expect.equal (Evolve.ofPages pages) (Evolve.fold w1 e2) "all pages"
              Expect.equal (Evolve.ofPages (List.take 2 pages)) w1 "") ]
