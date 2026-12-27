/// The Interpreter reads the players' view (#247), as the Narrator does (#239): its prompt and its grammar's ids hold no
/// person, thing or way the world hides, and no place found only through a hidden way, nor who is there, so the
/// player's words cannot resolve to them. The arc's part (arc-made things no words named, roles) is in ArcStepTests.
module RPGGen.Engine.Tests.InterpreterViewTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private here = world.PartyLocation
let private oldTam = world.Characters[tam]

let private lurker =
    { oldTam with
        Id = CharacterId "grey-lurker"
        Name = "Grey Lurker"
        Tags = Set [ "hidden" ] }

let private cellar =
    { world.Locations[here] with
        Id = LocationId "smugglers-cellar"
        Name = "Smugglers Cellar"
        Exits = [] }

let private guard =
    { oldTam with
        Id = CharacterId "cellar-guard"
        Name = "Cellar Guard"
        Location = cellar.Id }

let private crack =
    { To = cellar.Id
      Label = "a crack behind the nets"
      Tags = Set [ "hidden" ] }

let private kept = world.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy mira)

let private knife =
    { kept with
        Id = ItemId "buried-knife"
        Name = "Buried Knife"
        Holder = InLocation here
        Tags = Set [ "hidden" ] }

let private hidden: World =
    Evolve.fold
        world
        [ CharacterCreated lurker
          LocationCreated cellar
          ExitAdded(here, crack)
          CharacterCreated guard
          ItemCreated knife ]

let private pages = [ { blank 0 with Events = setupEvents } ]

/// What the world hides, by the words a prompt would show and the id a grammar would offer (the Interpreter's grammar
/// names no place: a place is checked in its ids).
let private secrets =
    [ "Grey Lurker", Id.character lurker.Id
      "Cellar Guard", Id.character guard.Id
      "Buried Knife", Id.item knife.Id ]

let private places (view: Interpret.View) = (Schema.Ids.ofSeen view.Seen).Locations

let private input = "Mira searches the mill."

let private offers (schema: string) (id: string) = schema.Contains $"\"{id}\""

let private fight (current: World) =
    { current with
        Characters = current.Characters.Change(lurker.Id, Option.map (fun foe -> { foe with Attitude = Hostile }))
        Combat =
            Some
                { Round = 1
                  Order =
                    [ for id in current.Party ->
                          { Id = id
                            Side = PartySide
                            Initiative = 12
                            Zone = None } ]
                    @ [ { Id = lurker.Id
                          Side = FoeSide
                          Initiative = 10
                          Zone = None } ]
                  Timers = []
                  StartedOnPage = 1
                  Fled = None
                  Edges = None } }

[<Tests>]
let tests =
    testList
        "interpreter's view (#247)"
        [ test "the Interpreter's prompt and grammar hold nothing the world hides; the full slice and ids did" {
              let full = Slice.stateSlice hidden pages
              let fullIds = Schema.forType<Interpretation>(Schema.Ids.ofWorld hidden)

              for words, id in secrets do
                  Expect.stringContains full words $"the full slice holds '{words}'"
                  Expect.isTrue (offers fullIds id) $"the full ids offer '{id}'"

              let schema, prompt = Interpret.interpretRequest hidden (Interpret.view hidden pages) input

              for words, id in secrets do
                  Expect.isFalse (prompt.Contains words) $"the prompt holds no '{words}'"
                  Expect.isFalse (offers schema id) $"the grammar offers no '{id}'"

              Expect.isFalse (prompt.Contains crack.Label) "no hidden way"
              Expect.isFalse (prompt.Contains cellar.Name) "no place found only by a hidden way"
              Expect.contains (Schema.Ids.ofWorld hidden).Locations (Id.location cellar.Id) "the full ids hold it"

              Expect.isFalse
                  (places (Interpret.view hidden pages) |> List.contains (Id.location cellar.Id))
                  "the view's do not"

              Expect.stringContains prompt "Old Tam" "a person in plain sight is shown"
              Expect.isTrue (offers schema (Id.character tam)) "and offered"

              Expect.contains
                  (places (Interpret.view hidden pages))
                  (Id.location here)
                  "the party's place is in the ids"

              for id in hidden.Party do
                  Expect.isTrue (offers schema (Id.character id)) "every party member is offered"
          }

          test "the party's own things are shown, hidden or not" {
              let tucked =
                  { hidden with
                      Items =
                          hidden.Items.Add(
                              kept.Id,
                              { kept with
                                  Tags = kept.Tags.Add "hidden" }
                          ) }

              let schema, prompt = Interpret.interpretRequest tucked (Interpret.view tucked pages) input
              Expect.stringContains prompt kept.Name "in the prompt"
              Expect.isTrue (offers schema (Id.item kept.Id)) "in the grammar"
          }

          test "a hidden way the party has gone, and the place it leads to, are the players' own" {
              let party = hidden.Party
              let gone = [ PartyMoved(cellar.Id, party); PartyMoved(here, party) ]
              let back = Evolve.fold hidden gone
              let walked = pages @ [ { blank 1 with Events = gone } ]
              let schema, prompt = Interpret.interpretRequest back (Interpret.view back walked) input
              Expect.stringContains prompt crack.Label "the crack they went through"
              Expect.stringContains prompt cellar.Name "the cellar they have been to"
              Expect.contains (places (Interpret.view back walked)) (Id.location cellar.Id) "the cellar is in the ids"
              Expect.isTrue (offers schema (Id.character guard.Id)) "and so is its guard, once they have been there"
              Expect.isFalse (prompt.Contains lurker.Name) "the lurker is still hidden"
          }

          test "in a fight every combatant is offered, hidden or not; a hidden way and the place behind it are not" {
              let fighting = fight hidden
              let combat = fighting.Combat.Value
              let ids, schema, prompt = Interpret.ordersRequest fighting combat (Interpret.view fighting pages) input
              Expect.contains ids.Targets (Id.character lurker.Id) "the lurker is a target"
              Expect.contains ids.Fighters (Id.character lurker.Id) "and a fighter"
              Expect.stringContains prompt lurker.Name "and in the prompt"
              Expect.isFalse (ids.Exits |> List.contains (Id.location cellar.Id)) "no exit through the crack"
              Expect.isFalse (offers schema (Id.location cellar.Id)) "the cellar is in no enum"
              Expect.isFalse (offers schema (Id.character guard.Id)) "nor the cellar's guard"
              Expect.isFalse (prompt.Contains crack.Label) "no hidden way in the prompt"
          }

          test "words aimed at a hidden person, with the attack on someone the players see, are refused (review fix 1)" {
              let goblin =
                  { lurker with
                      Id = CharacterId "hidden-goblin"
                      Name = "Skulking Goblin"
                      StatBlock = Some "goblin" }

              let lurking = Evolve.fold hidden [ CharacterCreated goblin ]
              let words = "Mira attacks the goblin."

              let onTam =
                  [ { Actor = mira
                      Intent = "Mira attacks"
                      Kind = Attack(tam, None) } ]

              // Before the fix the goblin counted as here (the real world), so the blow landed on Old Tam.
              let checkedActions = Interpret.answerChecks lurking (Interpret.view lurking pages) words onTam

              Expect.isTrue
                  checkedActions.Head.Kind.IsImpossible
                  $"the view: no goblin here to attack: %A{checkedActions}"

              let plain = Interpret.answerChecks lurking (Interpret.view lurking pages) "Mira attacks Old Tam." onTam

              Expect.isFalse plain.Head.Kind.IsImpossible "an attack on someone in plain sight stands"
          }

          test "a shot after a walk: the reason tells where he is only when the party can know it (#544)" {
              let place id name =
                  { world.Locations[here] with
                      Id = LocationId id
                      Name = name
                      Exits = [] }

              let cove, woods = place "north-cove" "The North Cove", place "alder-woods" "Alder Woods"

              let corvin =
                  { oldTam with
                      Id = CharacterId "corvin-slate"
                      Name = "Corvin Slate"
                      Attitude = Hostile
                      Location = cove.Id }

              let made = [ LocationCreated cove; LocationCreated woods; CharacterCreated corvin ]
              let went (toward: LocationId) = PartyMoved(toward, world.Party)
              let page number events = { blank number with Events = events }
              let opening = page 0 setupEvents

              // They stood beside him at the cove, and walked away.
              let met = [ opening; page 1 (made @ [ went cove.Id ]); page 2 [ went here ] ]
              let gone toward = met @ [ page 3 [ CharacterMoved(corvin.Id, toward) ] ]
              let heardOf = [ opening; page 1 made ]

              let shot =
                  { Actor = mira
                    Intent = "Mira shoots at Corvin"
                    Kind = Attack(corvin.Id, None) }

              let reason pages words =
                  let current = Evolve.ofPages pages

                  match (Interpret.answerChecks current (Interpret.view current pages) words [ shot ]).Head.Kind with
                  | Impossible reason -> reason
                  | other -> $"%A{other}"

              let words = "We go back to the north cove, and Mira shoots at Corvin."
              let known = "Corvin Slate was left behind at The North Cove and did not follow"
              let unknown = "Corvin Slate is not here yet"

              Expect.equal (reason met words) known "they left him there"
              Expect.equal (reason met "Mira shoots at Corvin, then we go to the north cove.") known "in either order"
              Expect.equal (reason (gone woods.Id) words) unknown "he left behind their backs: nothing tells it"

              Expect.equal
                  (reason (gone woods.Id) "We go to the alder woods, and Mira shoots at Corvin.")
                  unknown
                  "nor that he is where they guess"

              Expect.equal (reason heardOf words) unknown "they never met him there"

              Expect.equal
                  (reason (gone woods.Id) "Mira shoots at Corvin.")
                  "there is no corvin here to attack"
                  "he left, and no other place is named: as before"

              Expect.equal (reason met "Mira shoots at Corvin.") known "the words need no place"

              // An act whose words name nobody ("We keep fighting"), after the questions.
              let late pages kind =
                  let current = Evolve.ofPages pages
                  let view = Interpret.view current pages
                  (Targets.refuseLeftBehind view.Met view.Seen.World [ { shot with Kind = kind } ]).Head.Kind

              let contest skill = Contest(SkillCheck skill, corvin.Id, SkillCheck Perception)
              Expect.equal (late met shot.Kind) (Impossible known) "a blow"
              Expect.equal (late met (contest Persuasion)) (Impossible known) "a word to him"
              Expect.equal (late met (contest Stealth)) (contest Stealth) "hiding from him is rolled"
              Expect.equal (late (gone woods.Id) shot.Kind) shot.Kind "he left: the dice step refuses it as before"
              Expect.equal (late met (Attack(tam, None))) (Attack(tam, None)) "somebody here"
          }

          test "a bare word of a hidden person's name names someone absent; one a visible person shares does not" {
              let person id name tags =
                  { oldTam with
                      Id = CharacterId id
                      Name = name
                      Tags = tags }

              let orrin = person "orrin-vale" "Orrin Vale" (Set [ "hidden" ])
              let mara = person "mara-vale" "Mara Vale" Set.empty
              let corvin = person "corvin-hale" "Corvin Hale" (Set [ "hidden" ])

              let scene =
                  Evolve.fold hidden [ CharacterCreated orrin; CharacterCreated mara; CharacterCreated corvin ]

              let view = Interpret.view scene pages

              let striking target words =
                  Interpret.answerChecks
                      scene
                      view
                      words
                      [ { Actor = mira
                          Intent = "Mira strikes"
                          Kind = Attack(target, None) } ]
                  |> List.head

              Expect.isTrue
                  (striking mara.Id "Mira sneaks up on Corvin and stabs him.").Kind.IsImpossible
                  "Corvin, bare"

              Expect.isTrue (striking mara.Id "Mira throws her dagger at Orrin.").Kind.IsImpossible "Orrin, bare"
              Expect.isFalse (striking mara.Id "Mira throws her dagger at Vale.").Kind.IsImpossible "Vale: Mara is here"
              Expect.isFalse (striking mara.Id "Mira sneaks up on Mara and stabs her.").Kind.IsImpossible "Mara, bare"
              Expect.isFalse (striking tam "Mira stabs Tam.").Kind.IsImpossible "Tam, bare"

              Expect.isTrue
                  (striking mara.Id "Mira strikes Orrin Vale with her dagger.").Kind.IsImpossible
                  "Vale inside the absent Orrin Vale does not name Mara"
          }

          test "the target question offers no hidden person or thing" {
              let check =
                  { Actor = mira
                    Intent = "Mira searches"
                    Kind = Check("to search", SkillCheck Investigation, Medium, Normal, None) }

              let full = Obstacles.here hidden |> List.map (_.Id >> Id.obstacle)
              Expect.contains full (Id.character lurker.Id) "the lurker is here"
              Expect.contains full (Id.item knife.Id) "and the buried knife"
              let offered = Obstacles.offered (Interpret.view hidden pages).Seen.World check
              let ids = offered |> List.map (_.Id >> Id.obstacle)
              Expect.isFalse (List.contains (Id.character lurker.Id) ids) "the view offers no lurker"
              Expect.isFalse (List.contains (Id.item knife.Id) ids) "nor the buried knife"
              Expect.contains ids (Id.character tam) "Old Tam, in plain sight"
          }

          test "the object copier's schema offers no hidden person's id" {
              Expect.stringContains
                  (SideQuestions.copierSchema (Schema.Ids.ofWorld hidden))
                  $"\"{Id.character lurker.Id}\""
                  "the full ids offer the lurker"

              let schema = SideQuestions.copierSchema (Schema.Ids.ofSeen (Interpret.view hidden pages).Seen)
              Expect.isFalse (offers schema (Id.character lurker.Id)) "the view's ids do not"
              Expect.isTrue (offers schema (Id.character mira)) "a party member is offered"
          }

          test "a foe tagged hidden who is in the fight stays a target" {
              let fighting = fight hidden
              let view = Interpret.view fighting pages

              Expect.isNone
                  (Targets.refusal view.Seen.World view.Slice "Mira attacks the Grey Lurker." lurker.Id)
                  "the lurker is fighting: here"

              let order =
                  [ { Actor = mira
                      Intent = "Mira attacks"
                      Kind = Attack(lurker.Id, None) } ]

              let checkedOrders = Interpret.orderChecks fighting view "Mira attacks the Grey Lurker." order
              Expect.isFalse checkedOrders.Head.Kind.IsImpossible $"kept: %A{checkedOrders}"
          }

          test "an order's blow with a weapon the hero does not hold is struck with their own (#518)" {
              let fighting = fight hidden
              let view = Interpret.view fighting pages
              let named (name: string) = fighting.Items.Values |> Seq.find (fun item -> item.Name = name) |> _.Id

              let order =
                  [ { Actor = mira
                      Intent = "Mira stabs with her shortsword"
                      Kind = Attack(lurker.Id, Some(named "Longsword")) } ]

              Expect.equal
                  (Interpret.orderChecks fighting view "Mira attacks the Grey Lurker." order).Head.Kind
                  (Attack(lurker.Id, Some(named "Shortsword")))
                  "not Bram's longsword"
          }

          test "a word of a place's name is no bare name: Vale Road does not name the absent Orrin Vale" {
              let orrin =
                  { oldTam with
                      Id = CharacterId "orrin-vale"
                      Name = "Orrin Vale"
                      Tags = Set [ "hidden" ] }

              let road =
                  { world.Locations[here] with
                      Id = LocationId "vale-road"
                      Name = "Vale Road"
                      Exits = [] }

              let scene = Evolve.fold hidden [ CharacterCreated orrin; LocationCreated road ]
              let view = Interpret.view scene pages

              let onTam =
                  [ { Actor = mira
                      Intent = "Mira stabs"
                      Kind = Attack(tam, None) } ]

              let checkedActions = Interpret.answerChecks scene view "Mira stabs the man who came up Vale Road." onTam
              Expect.isFalse checkedActions.Head.Kind.IsImpossible $"kept: %A{checkedActions}"

              let named = Interpret.answerChecks scene view "Mira stabs Orrin, who came up Vale Road." onTam
              Expect.isTrue named.Head.Kind.IsImpossible "Orrin, bare, is still absent"
          }

          // #255 (a tag-hidden person's name in free text is not filtered) is left open: a line that names the lurker
          // may still reach the slice, but the words cannot resolve to him, since his id is in no enum.
          test "a line of lore that names a hidden person gives the Interpreter no way to name him (#255)" {
              let told = Evolve.fold hidden [ LoreAdded "The Grey Lurker watches the mill." ]

              let schema, _ =
                  Interpret.interpretRequest told (Interpret.view told pages) "Mira attacks the Grey Lurker."

              Expect.isFalse (offers schema (Id.character lurker.Id)) "the lurker's id is in no enum"
          }

          test "net counters: each check's verdict on the answer (#259)" {
              let view = Interpret.view hidden pages

              let answer =
                  [ { Actor = mira
                      Intent = "Mira attacks"
                      Kind = Attack(tam, None) }
                    { Actor = tam
                      Intent = "Old Tam waves"
                      Kind = NoRoll "waving" } ]

              let checkedActions, guards =
                  Interpret.tracedAnswerChecks hidden view "Mira attacks the Grey Lurker." answer

              Expect.equal
                  checkedActions
                  (Interpret.answerChecks hidden view "Mira attacks the Grey Lurker." answer)
                  "the same checks as answerChecks"

              let fired = guards |> List.map (fun verdict -> verdict.Guard, verdict.Fired)

              Expect.equal
                  fired
                  [ "dropUnasked", 0
                    "refuseUnknown", 0
                    "refuseBeyond", 0
                    Interpret.absentGuard, 1
                    "partyOnly", 1 ]
                  "the hidden lurker is absent; Old Tam is not the party's to move"

              Expect.isTrue (guards |> List.forall (fun verdict -> verdict.Asked = 2)) "each saw both actions"
          }

          test "net counters: a check that drops actions fired once for each one dropped (#259)" {
              let dropped =
                  Interpret.verdict
                      "dropUnasked"
                      [ { Actor = mira
                          Intent = "Mira waits"
                          Kind = NoRoll "waiting" }
                        { Actor = mira
                          Intent = "Mira rests"
                          Kind = NoRoll "resting" } ]
                      []

              Expect.equal
                  dropped
                  { Guard = "dropUnasked"
                    Asked = 2
                    Fired = 2 }
                  "two in, none out"
          } ]
