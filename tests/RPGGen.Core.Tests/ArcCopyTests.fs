/// The arc's own person made a second time (#356): the one who exists comes to the scene instead. The fixture story, with
/// Old Tam bound to the arc's cast; the party climbs to Ledge Cave and leaves him at Cliff Foot.
module RPGGen.Core.Tests.ArcCopyTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private here = LocationId "cliff-foot"
let private cave = LocationId "ledge-cave"
let private tam = CharacterId "old-tam"

let private withArc =
    Evolve.evolve world (ArcDrafted(Expect.wantOk (StoryArc.ofSpine world here 0 ArcTests.spine) "the spine passes"))

/// The party in the cave, Old Tam on the beach below.
let private parted =
    Evolve.fold withArc [ PartyMoved(cave, withArc.Party); AttitudeChanged(tam, Friendly) ]

let private spec: NewCharacter =
    { Name = "Old Tam"
      Pronouns = Some Pronouns.He
      Concept = "a scout"
      Visual = "a scarred man in oilskins"
      Description = "a scarred man in oilskins"
      StatBlock = Some "scout"
      Attitude = Indifferent
      Place = Place "here"
      Carrying = [] }

let private refusal (context: Decide.Context) world' spec =
    match Decide.decide context world' (CreateCharacter spec) with
    | Ok events -> failtestf "accepted: %A" events
    | Error errors -> String.concat " " errors

/// The refusal gives no reason: not the secret role, nor where they are or how they fare.
let private tellsNothing (text: string) =
    Expect.stringContains text "cannot come into this page" "the reason"

    for secret in [ "ferryman"; "bell"; "Cliff Foot"; "cliff-foot"; "Restrained"; "Unconscious"; "old-tam" ] do
        Expect.isFalse (text.Contains secret) $"no '{secret}'"

[<Tests>]
let tests =
    testList
        "the arc's own person made again (#356)"
        [ test "they come to the scene as themselves, and nobody new is made" {
              let after, events = apply parted [ CreateCharacter spec ]
              Expect.equal events [ CharacterMoved(tam, cave) ] "only a move"
              Expect.equal after.Characters.Count parted.Characters.Count "no copy"

              Expect.equal
                  after.Characters[tam]
                  { parted.Characters[tam] with
                      Location = cave }
                  "their look, sheet and attitude are their own"
          }

          test "nor is one of a side job's people made twice: its asker, or who is at its place (334-stories-smoke-3)" {
              let someone = CharacterId "somebody-else"

              let job holder there : Hook =
                  { Key = HookKey "h1"
                    Title = "The Rope"
                    Goal = "Take the rope up."
                    Holder = ContactPerson holder
                    Pay = Small
                    Taken = None
                    Place =
                      Some
                          { At = here
                            Why = ""
                            Done = ""
                            Wants = [ there, "no visitors" ]
                            Really = ""
                            Against = there
                            Stood = false
                            Doubted = false
                            Told = false
                            Carried = None
                            Fetch = None
                            Thing = None
                            Shown = ""
                            InView = false } }

              let away = Evolve.evolve world (PartyMoved(cave, world.Party))

              for hook in [ job tam someone; job someone tam ] do
                  let _, events = apply (Evolve.evolve away (HooksSeeded(here, 1, [ hook ]))) [ CreateCharacter spec ]
                  Expect.equal events [ CharacterMoved(tam, cave) ] "they come themselves"
          }

          test "names compare as Names.nameKey does" {
              let _, events = apply parted [ CreateCharacter { spec with Name = "the old Tam 2" } ]
              Expect.equal events [ CharacterMoved(tam, cave) ] "the same person"
          }

          test "a place made earlier in the answer will do" {
              let ops =
                  [ CreateLocation
                        { Name = "Back Chamber"
                          Description = "a low chamber"
                          Visual = "wet rock"
                          ConnectTo = Some(Place "here")
                          WayThere = "a crawl"
                          WayBack = "back"
                          PartyEntersNow = true }
                    CreateCharacter spec ]

              let after, _ = apply parted ops
              Expect.equal after.Characters[tam].Location after.PartyLocation "with the party"
          }

          test "they take the attitude and carry what they did not hold, once" {
              let holding, _ =
                  apply
                      parted
                      [ CreateItem
                            { Name = "Lantern"
                              Description = ""
                              Category = ItemCategory.Gear
                              SrdKey = None
                              Worth = None
                              Destination = Destination "old-tam"
                              Quantity = 1 } ]

              let after, _ =
                  apply
                      holding
                      [ CreateCharacter
                            { spec with
                                Attitude = Hostile
                                Carrying = [ "lantern"; "Wet Satchel" ] } ]

              Expect.equal after.Characters[tam].Attitude Hostile "as the page has them"

              Expect.equal
                  (World.itemsHeldBy tam after |> List.map _.Name |> List.sort)
                  [ "Lantern"; "Wet Satchel" ]
                  "one lantern"
          }

          test "one hidden is hidden no more" {
              let hidden = Evolve.evolve parted (TagSet(EntityRef.Character tam, "hidden"))
              let after, _ = apply hidden [ CreateCharacter spec ]
              Expect.isFalse (after.Characters[tam].Tags.Contains "hidden") "seen"
          }

          test "made twice in one answer: one comes, and the second op is refused" {
              let after, _, refused = Decide.applyOps (ctx [ 4 ]) parted (List.replicate 2 (CreateCharacter spec))
              Expect.equal after.Characters.Count parted.Characters.Count "no copy"
              Expect.equal refused.Length 1 "already here"
          }

          test "who cannot come is refused, and the refusal does not say why" {
              let refusedAfter events spec = refusal (ctx [ 4 ]) (Evolve.fold parted events) spec |> tellsNothing

              refusedAfter [ LifeChanged(tam, Down) ] spec
              refusedAfter [ ConditionAdded(tam, Restrained, None) ] spec
              refusedAfter [ ConditionAdded(tam, Unconscious, None) ] spec

              refusedAfter
                  []
                  { spec with
                      Pronouns = Some Pronouns.She }

              // No way joins the two places.
              let cutOff =
                  { parted with
                      Locations = parted.Locations |> Map.map (fun _ place -> { place with Exits = [] }) }

              refusal (ctx [ 4 ]) cutOff spec |> tellsNothing
          }

          test "who would not come along with the party on this page is not brought by a new name for it" {
              let denials =
                  { Denials.ofPage parted [] with
                      Outside = Some tam }

              refusal
                  { ctx [ 4 ] with
                      Denials = Some denials }
                  parted
                  spec
              |> tellsNothing
          }

          test "a Hostile arrival keeps to the encounter budget, and spends the chapter's one foe over it" {
              let strong key =
                  { parted with
                      Characters =
                          parted.Characters
                          |> Map.add
                              tam
                              { parted.Characters[tam] with
                                  StatBlock = Some key } }

              let hostile = { spec with Attitude = Hostile }
              let tier = Encounter.defaultTier
              let judged budget = { ctx [ 4 ] with Budget = budget }

              let text = refusal (judged (Decide.Budget.Strict tier)) (strong "ogre") hostile
              Expect.stringContains text "over the encounter budget" "refused as any arrival"

              // Budget 200: a bandit (25) and a bear's strength (200) spend the allowance, so a second bandit is too many.
              // The coming and the turning are one op, judged where he arrives, among the foes there.
              let bandit =
                  CreateCharacter
                      { hostile with
                          Name = "Bandit"
                          StatBlock = Some "bandit" }

              let ops = [ bandit; CreateCharacter hostile; bandit ]
              let before = strong "brown-bear"
              let after, events, refused = Decide.applyOps (judged (Decide.Budget.OneOver tier)) before ops
              Expect.equal (refused |> List.map _.Op) [ bandit ] "the allowance is spent"
              Expect.equal after.Characters[tam].Attitude Hostile "he came as a foe"

              // The page as stored: later pages of the chapter know the allowance is gone.
              let page =
                  { ArcTests.blank with
                      Number = 1
                      Requested = ops
                      Rejected = refused
                      Events = events }

              Expect.equal
                  (Encounter.overBudgetArrivals tier before page |> List.map (fst >> _.Id))
                  [ tam ]
                  "his arrival is the one over the budget"
          }

          test "the creature question leaves them alone, and the budget counts them as they are (#406)" {
              let it =
                  { spec with
                      Pronouns = Some Pronouns.It
                      StatBlock = Some "giant-rat" }

              Expect.isNone (Creatures.asked parted it) "he has a block already"
              Expect.isSome (Creatures.asked parted { it with Name = "Wolf" }) "a wolf has none"

              let tier = Encounter.defaultTier

              let settledBeside block =
                  let known =
                      { parted with
                          Characters =
                              parted.Characters.Add(
                                  tam,
                                  { parted.Characters[tam] with
                                      StatBlock = Some block }
                              ) }

                  let thing =
                      { it with
                          Name = "Thing"
                          Attitude = Hostile }

                  let shadow = Creatures.all |> List.find (fun creature -> creature.Word = "shadow")

                  [ CreateCharacter it; CreateCharacter thing ]
                  |> Creatures.settle tier known (fun one -> if one.Name = "Thing" then Some shadow else None)
                  |> List.choose (function
                      | CreateCharacter made when made.Name = "Thing" -> made.StatBlock
                      | _ -> None)

              Expect.equal (settledBeside "commoner") [ "shadow" ] "beside a weak man"

              Expect.equal
                  (settledBeside "bandit-captain")
                  [ "giant-rat" ]
                  "beside a strong one, whatever the op calls him"
          }

          test "the dead, a crowd's name, and somebody outside the arc are made as before" {
              let made world' spec =
                  Decide.decide (ctx [ 4 ]) world' (CreateCharacter spec)
                  |> Result.exists (List.exists _.IsCharacterCreated)

              Expect.isTrue (made (Evolve.evolve parted (LifeChanged(tam, Dead))) spec) "a dead man's name"
              Expect.isTrue (made { parted with Arc = None } spec) "nobody of the arc's"
              Expect.isTrue (made parted { spec with Name = "Wolf" }) "a second wolf"
          }

          test "a living namesake where the party is stays refused with their id (#55)" {
              Expect.stringContains (refusal (ctx [ 4 ]) withArc spec) "already here, with the id 'old-tam'" "as before"
          } ]
