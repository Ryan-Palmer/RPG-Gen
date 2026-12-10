/// The DM's notebook in motion (#30, docs/design/dm-notebook.md): clocks, clues, secrets, scenes, and the plotter's
/// drafts, on the fixture story (Mira and Bram at the cliff foot, Old Tam and a wolf with them, a cave above).
module RPGGen.Core.Tests.NotebookTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private tam = CharacterId "old-tam"
let private miraId = CharacterId "mira"
let private here = LocationId "cliff-foot"
let private cave = LocationId "ledge-cave"

let private blank: Page =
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
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

/// The same scene told again: a page with this prose after another is "repeated" (Pacing).
let private loop = "Grey fog clings to the wet stones and the sea mutters beyond the dunes."

let private clue text site : Clue =
    { Text = text
      Site = site
      FoundOn = None }

let private secret: Secret =
    { Truth = "Old Tam sank the ferry himself for the salvage"
      Clues =
        [ clue "fresh axe marks on the ferry's keel" (AtPlace here)
          clue "Tam's purse is heavy with new silver" (WithPerson tam)
          clue "a salvage writ dated before the wreck" (AtPlace cave) ]
      EarnedOn = None }

let private clock: ProgressClock =
    { Name = "Tam sells the wreck"
      Owner = Some tam
      Steps = [ "Tam sends word to a buyer"; "the buyer's cart arrives"; "the wreck is stripped and gone" ]
      Filled = 0
      Every = 2
      Waited = 0
      Stopped = false }

let private scene: Scene =
    { Question = "Will the party learn why the ferry sank?"
      Endings = [ "they find proof"; "Tam drives them off" ]
      Began = 0 }

let private notebook: DmNotebook =
    { DmNotebook.Empty with
        Secrets = [ secret ]
        Agendas = Map [ tam, "to sell the wreck before anyone asks questions" ]
        Clocks = [ clock ]
        Scene = Some scene }

/// The opening with `plotted` as its notebook, then one turn page per (events, narration).
let private story (plotted: DmNotebook) (turns: (Event list * string) list) =
    { blank with
        Events = setupEvents
        Narration = "The tide hisses over cold sand."
        Plotted = Some plotted }
    :: (turns
        |> List.mapi (fun index (events, narration) ->
            { blank with
                Number = index + 1
                Events = events
                Narration = narration }))

/// Fresh prose for page `index`: no phrase shared with any other page.
let private fresh =
    [ "A gull wheels over the wreck, crying at nothing."
      "Bram counts coins by lantern light while Mira sharpens her knife."
      "Thunder rolls far inland; the horses stamp in their lines."
      "A child's song drifts from a cottage window up the lane."
      "Old rope creaks on the jetty as the boats knock together."
      "Smoke from the kilns lies flat across the marsh road." ]

let private quiet count = [ for index in 0 .. count - 1 -> [], fresh[index] ]

let private odds yes no = Some(Map [ "YES", yes; "NO", no ])

let private plan: Plot.Plan =
    { Secrets =
        [ { Truth = "The wolf is the old keeper's hound, gone wild"
            Clues =
              [ { Clue = "a chewed leather collar in the cave"
                  Where = AtPlace cave }
                { Clue = "the wolf whines at the sound of a bell"
                  Where = Anywhere "anyone who rings a bell near it sees this" } ] } ]
      Clocks =
        [ { Name = "The tide takes the wreck"
            Owner = OwnerId Notebook.nobody
            Wants = ""
            Steps = [ "the hull shifts"; "the mast goes under"; "the wreck is gone" ]
            Pace = Plot.Steady } ]
      Scene =
        { Question = "  Can the party get up\nto the cave? "
          Endings = [ "they climb"; "they find another way"; "" ] } }

let private wantAll: Notebook.Needs =
    { Scene = true
      Secret = true
      Clock = true }

[<Tests>]
let tests =
    testList
        "notebook"
        [ test "YES must win every order by the threshold; any missing odds change nothing" {
              Expect.isTrue (Notebook.yes [ odds 1.0 0.0; odds 0.9 0.1 ]) "confident in both orders"
              Expect.isFalse (Notebook.yes [ odds 1.0 0.0; odds 0.6 0.4 ]) "one order unsure"
              Expect.isFalse (Notebook.yes [ odds 1.0 0.0; None ]) "missing odds"
              Expect.isFalse (Notebook.yes [ odds 0.3 0.0; odds 0.3 0.0 ]) "too little mass"
              Expect.isFalse (Notebook.yes []) "no orders"
          }

          test "a clue is on offer only where its site is" {
              let rope = world.Items.Values |> Seq.find (fun item -> item.Name = "Rope")
              Expect.isTrue (Notebook.reachable world (AtPlace here)) "the party's place"
              Expect.isFalse (Notebook.reachable world (AtPlace cave)) "another place"
              Expect.isTrue (Notebook.reachable world (WithPerson tam)) "Tam is here"
              Expect.isTrue (Notebook.reachable world (OnThing rope.Id)) "Mira carries the rope"
              Expect.isTrue (Notebook.reachable world (Anywhere "a rumour")) "anywhere"

              let away = Evolve.fold world [ CharacterMoved(tam, cave) ]
              Expect.isFalse (Notebook.reachable away (WithPerson tam)) "Tam has left"

              let dead = Evolve.fold away [ LifeChanged(tam, Dead) ]
              Expect.isTrue (Notebook.reachable dead (WithPerson tam)) "a dead person's clue can turn up anywhere"

              let burned = Evolve.fold world [ ItemDestroyed(rope.Id, "burned") ]
              Expect.isTrue (Notebook.reachable burned (OnThing rope.Id)) "a destroyed thing's clue too"
          }

          test "found clues and earned secrets are no longer on offer" {
              let withNotebook current = Evolve.fold world [ NotebookUpdated current ]
              let offered current = Notebook.cluesOnOffer (withNotebook current) |> List.map (fst >> _.Clue)
              Expect.equal (offered notebook) [ 0; 1 ] "the keel and the purse; the writ is in the cave"

              let oneFound =
                  { notebook with
                      Secrets =
                          [ { secret with
                                Clues =
                                    { secret.Clues[0] with
                                        FoundOn = Some 1 }
                                    :: secret.Clues.Tail } ] }

              Expect.equal (offered oneFound) [ 1 ] "the found clue is not offered again"

              let earned =
                  { notebook with
                      Secrets = [ { secret with EarnedOn = Some 2 } ] }

              Expect.isEmpty (offered earned) "an earned secret offers nothing"
          }

          test "one found clue is marked; the second earns the secret on its page" {
              let pages = story notebook (quiet 1)

              let after =
                  Notebook.advance
                      pages
                      { Notebook.noAnswers with
                          Found = [ { Secret = 0; Clue = 1 } ] }

              Expect.equal after.Secrets[0].Clues[1].FoundOn (Some 1) "found on page 1"
              Expect.isNone after.Secrets[0].EarnedOn "one clue is not enough"

              let pages2 =
                  pages[0]
                  :: [ { pages[1] with Plotted = Some after }
                       { blank with
                           Number = 2
                           Narration = fresh[1] } ]

              let later =
                  Notebook.advance
                      pages2
                      { Notebook.noAnswers with
                          Found = [ { Secret = 0; Clue = 0 } ] }

              Expect.equal later.Secrets[0].EarnedOn (Some 2) "earned with the second clue"
              Expect.equal later.Secrets[0].Clues[1].FoundOn (Some 1) "the first find keeps its page"
              Expect.equal (Notebook.recentlyEarned 3 later) [ secret.Truth ] "told on the next page"
              Expect.equal (Notebook.recentlyEarned 5 later) [ secret.Truth ] "and for three pages"
              Expect.isEmpty (Notebook.recentlyEarned 6 later) "then no longer"
          }

          test "a clock waits, then ticks, and its step is the note" {
              let first = Notebook.advance (story notebook (quiet 1)) Notebook.noAnswers
              Expect.equal first.Clocks[0].Waited 1 "one page waited"
              Expect.equal first.Clocks[0].Filled 0 "not yet"
              Expect.isEmpty first.Pending "no note"

              let pages = story notebook (quiet 2)

              let pages = [ pages[0]; { pages[1] with Plotted = Some first }; pages[2] ]

              let second = Notebook.advance pages Notebook.noAnswers
              Expect.equal second.Clocks[0].Filled 1 "ticked after two pages"
              Expect.equal second.Clocks[0].Waited 0 "the wait starts again"
              Expect.equal second.Pending [ Meanwhile "Tam sends word to a buyer" ] "the step happened off-page"
          }

          test "a long rest ticks every running clock; a hindered clock starts its wait again" {
              let rest =
                  { Actor = miraId
                    Intent = "The party sleeps"
                    Kind = TakeRest LongRest }

              let pages = story notebook (quiet 1)
              let rested = [ pages[0]; { pages[1] with Actions = [ rest ] } ]
              let after = Notebook.advance rested Notebook.noAnswers
              Expect.equal after.Clocks[0].Filled 1 "a night is time enough"

              let waiting =
                  { notebook with
                      Clocks = [ { clock with Waited = 1 } ] }

              let hindered =
                  Notebook.advance
                      (story waiting (quiet 1))
                      { Notebook.noAnswers with
                          Hindered = [ 0 ] }

              Expect.equal hindered.Clocks[0].Filled 0 "no tick"
              Expect.equal hindered.Clocks[0].Waited 0 "set back"
              Expect.isEmpty hindered.Pending "no note"
          }

          test "a clock stops when its owner dies, and a full clock is done" {
              let killed = story notebook [ [ LifeChanged(tam, Dead) ], fresh[0] ]
              let after = Notebook.advance killed Notebook.noAnswers
              Expect.isTrue after.Clocks[0].Stopped "stopped"
              Expect.isFalse (Notebook.running after.Clocks[0]) "not running"
              Expect.isTrue (Notebook.needs after).Clock "the plotter is asked for another"

              let nearlyDone =
                  { notebook with
                      Clocks = [ { clock with Filled = 2; Waited = 1 } ] }

              let finished = Notebook.advance (story nearlyDone (quiet 1)) Notebook.noAnswers
              Expect.equal finished.Pending [ Meanwhile "the wreck is stripped and gone" ] "the outcome"
              Expect.isFalse (Notebook.running finished.Clocks[0]) "done"
              let again = Notebook.advance (story finished (quiet 1)) Notebook.noAnswers
              Expect.equal again.Clocks finished.Clocks "a done clock never moves"
          }

          test "two stuck pages in a row tick the fullest clock as a complication" {
              let slow = { clock with Every = 9 }

              let ahead =
                  { clock with
                      Name = "The tide takes the wreck"
                      Owner = None
                      Filled = 1
                      Every = 9 }

              let both =
                  { notebook with
                      Clocks = [ slow; ahead ] }

              let stuck = story both [ [], loop; [], loop; [], loop ]
              Expect.equal (Pacing.stuckRun stuck) 2 "pages 2 and 3 repeat page 1"
              let after = Notebook.advance stuck Notebook.noAnswers

              Expect.equal
                  after.Pending
                  [ Complication(Some "the buyer's cart arrives") ]
                  "the fuller clock's next step"

              Expect.equal after.Clocks[1].Filled 2 "it ticked"
              Expect.equal after.Clocks[0].Filled 0 "the other only waited"

              let none = { notebook with Clocks = [] }
              let bare = Notebook.advance (story none [ [], loop; [], loop; [], loop ]) Notebook.noAnswers
              Expect.equal bare.Pending [ Complication None ] "no clock: any complication"

              let moving = Notebook.advance (story both (quiet 3)) Notebook.noAnswers
              Expect.isEmpty moving.Pending "fresh prose is not a stall"
          }

          test "an answered scene is closed and the plotter is asked for the next" {
              let after =
                  Notebook.advance
                      (story notebook (quiet 1))
                      { Notebook.noAnswers with
                          SceneAnswered = true }

              Expect.isNone after.Scene "closed"
              Expect.equal after.Pending [ SceneOver scene.Question ] "the Resolver is told"

              Expect.equal
                  (Notebook.needs after)
                  { Scene = true
                    Secret = false
                    Clock = false }
                  "only a scene is missing"
          }

          test "after a round page nothing moves and the notes wait" {
              let pending =
                  { notebook with
                      Pending = [ Meanwhile "Tam sends word to a buyer" ]
                      Clocks = [ { clock with Waited = 1 } ] }

              let pages = story pending (quiet 1)
              let fight = [ pages[0]; { pages[1] with Round = Some 1 } ]

              let after =
                  Notebook.advance
                      fight
                      { SceneAnswered = true
                        Found = [ { Secret = 0; Clue = 0 } ]
                        Hindered = [ 0 ] }

              Expect.equal after pending "unchanged"
          }

          test "a scene's age counts turn pages only" {
              let pages = story notebook (quiet 4)

              let withRound =
                  pages |> List.map (fun page -> if page.Number = 2 then { page with Round = Some 1 } else page)

              Expect.equal (Notebook.sceneAge pages scene) 4 "four turn pages"
              Expect.equal (Notebook.sceneAge withRound scene) 3 "the round page is not counted"
              Expect.equal (Notebook.sceneAge pages { scene with Began = 3 }) 1 "pages after it was written"
          }

          test "an empty notebook needs everything, and the plan fills it within code's limits" {
              Expect.equal (Notebook.needs DmNotebook.Empty) wantAll "everything"
              let merged = Notebook.merge world 0 wantAll plan DmNotebook.Empty
              Expect.equal merged.Secrets.Length 1 "the secret"
              Expect.equal merged.Secrets[0].Clues.Length 2 "both clues"
              Expect.equal merged.Clocks.Length 1 "the clock"
              Expect.equal merged.Clocks[0].Every (Notebook.pagesPerStep Plot.Steady) "its pace"
              Expect.equal merged.Clocks[0].Filled 0 "not started"

              Expect.equal
                  merged.Scene
                  (Some
                      { Question = "Can the party get up to the cave?"
                        Endings = [ "they climb"; "they find another way" ]
                        Began = 0 })
                  "one line, empty endings dropped"

              Expect.isFalse (Notebook.needs merged).Any "nothing missing"
          }

          test "the plotter never rewrites what is still in play" {
              let onlyScene: Notebook.Needs =
                  { Scene = true
                    Secret = false
                    Clock = false }

              let merged = Notebook.merge world 5 onlyScene plan { notebook with Scene = None }
              Expect.equal merged.Secrets notebook.Secrets "secrets kept"
              Expect.equal merged.Clocks notebook.Clocks "clocks kept"
              Expect.equal (merged.Scene |> Option.map _.Began) (Some 5) "the new scene, written after page 5"

              let blankScene =
                  { plan with
                      Scene = { Question = " "; Endings = [] } }

              let kept = Notebook.merge world 5 wantAll blankScene notebook
              Expect.equal kept.Scene notebook.Scene "an empty question leaves the scene as it was"
          }

          test "drafts that code cannot use are dropped" {
              let onMira: Plot.Secret =
                  { Truth = "Mira is the heir"
                    Clues =
                      [ { Clue = "a birthmark"
                          Where = WithPerson miraId }
                        { Clue = "a ring"
                          Where = Anywhere "a pedlar shows it" } ] }

              let tooFewSteps: Plot.Clock =
                  { Name = "A storm"
                    Owner = OwnerId "mira"
                    Wants = "nothing"
                    Steps = [ "it breaks" ]
                    Pace = Plot.Fast }

              let long: Plot.Clock =
                  { Name = "Tam's debt"
                    Owner = OwnerId "old-tam"
                    Wants = "to pay off the reeve"
                    Steps = [ for step in 1..9 -> $"step {step}" ]
                    Pace = Plot.Fast }

              let byMira =
                  { long with
                      Name = "Mira's plan"
                      Owner = OwnerId "mira" }

              let merged =
                  Notebook.merge
                      world
                      0
                      wantAll
                      { plan with
                          Secrets = [ onMira ]
                          Clocks = [ tooFewSteps; long; byMira ] }
                      DmNotebook.Empty

              Expect.isEmpty merged.Secrets "a clue on a party member is no clue, and one clue is too few"
              Expect.equal (merged.Clocks |> List.map _.Name) [ "Tam's debt"; "Mira's plan" ] "one step is no clock"
              Expect.equal merged.Clocks[0].Steps.Length Notebook.maxSteps "steps cut to the limit"
              Expect.isNone merged.Clocks[1].Owner "a party member owns no clock"
              Expect.equal merged.Agendas (Map [ tam, "to pay off the reeve" ]) "the owner's agenda"

              let full =
                  Notebook.merge
                      world
                      0
                      wantAll
                      { plan with
                          Clocks = [ long; long; long ] }
                      DmNotebook.Empty

              Expect.equal full.Clocks.Length Notebook.maxRunningClocks "no more than the cap"
          }

          test "a page's notebook is folded after its events" {
              let pages = story notebook (quiet 1)
              Expect.equal (Evolve.ofPages pages).Notebook notebook "from the opening's plot step"
              let later = { notebook with Scene = None }
              let updated = [ pages[0]; { pages[1] with Plotted = Some later } ]
              Expect.equal (Evolve.ofPages updated).Notebook later "the latest wins"
              Expect.equal (Evolve.ofPages [ { pages[0] with Plotted = None } ]).Notebook DmNotebook.Empty "none"
          }

          testProperty "whatever the answers, nothing is lost and no clock overruns"
          <| fun (sceneAnswered: bool) (found: (int * int) list) (hindered: int list) (rounds: int) ->
              let turns = abs rounds % 6 + 1

              let pages =
                  story notebook [ for index in 0 .. turns - 1 -> [], (if index % 2 = 0 then loop else fresh[index]) ]

              let answers: Notebook.Answers =
                  { SceneAnswered = sceneAnswered
                    Found =
                      found
                      |> List.map (fun (secretIndex, clueIndex) ->
                          { Secret = secretIndex
                            Clue = clueIndex })
                    Hindered = hindered }

              let after = Notebook.advance pages answers

              after.Secrets.Length = notebook.Secrets.Length
              && after.Secrets[0].Truth = secret.Truth
              && after.Secrets[0].Clues.Length = secret.Clues.Length
              && after.Clocks.Length = notebook.Clocks.Length
              && after.Clocks |> List.forall (fun moved -> moved.Filled >= 0 && moved.Filled <= moved.Steps.Length)
              && after.Agendas = notebook.Agendas ]
