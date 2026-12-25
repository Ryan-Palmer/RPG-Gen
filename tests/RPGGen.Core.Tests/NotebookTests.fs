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

let blank: Page =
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
      EarnedOn = None
      ToldOn = None }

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
            Pace = ClockPace.Steady } ]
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

          test "a clue on a thing in a container is on offer where the outermost holder is (#163)" {
              let thing name holder : Item =
                  { Id = ItemId name
                    Name = name
                    Kind = Gear
                    Description = ""
                    Holder = holder
                    Quantity = 1
                    Tags = Set.empty }

              let desk, letter, pack, box, note =
                  ItemId "desk", ItemId "letter", ItemId "pack", ItemId "box", ItemId "note"

              let furnished =
                  Evolve.fold
                      world
                      [ ItemCreated(thing "desk" (InLocation here))
                        ItemCreated(thing "letter" (InContainer desk))
                        ItemCreated(thing "pack" (HeldBy miraId))
                        ItemCreated(thing "box" (InContainer pack))
                        ItemCreated(thing "note" (InContainer box)) ]

              Expect.isTrue (Notebook.reachable furnished (OnThing letter)) "the desk is here"
              Expect.isTrue (Notebook.reachable furnished (OnThing note)) "in a box in the pack Mira carries"

              let moved = Evolve.fold furnished [ ItemTransferred(desk, InLocation cave) ]
              Expect.isFalse (Notebook.reachable moved (OnThing letter)) "the desk is in the cave"

              let taken = Evolve.fold furnished [ ItemTransferred(pack, HeldBy tam); CharacterMoved(tam, cave) ]
              Expect.isFalse (Notebook.reachable taken (OnThing note)) "Tam took the pack away"

              let withSecret =
                  Evolve.fold
                      furnished
                      [ NotebookUpdated
                            { notebook with
                                Secrets =
                                    [ { secret with
                                          Clues = [ clue "a letter in Tam's hand" (OnThing letter) ] } ] } ]

              Expect.equal
                  (Notebook.cluesOnOffer withSecret 1 |> List.map (snd >> _.Text))
                  [ "a letter in Tam's hand" ]
                  "the clue is offered"

              let lost = Evolve.fold world [ ItemCreated(thing "letter" (InContainer(ItemId "no-such-desk"))) ]
              Expect.isTrue (Notebook.reachable lost (OnThing letter)) "a broken chain: the clue can turn up anywhere"

              let looped =
                  Evolve.fold
                      world
                      [ ItemCreated(thing "box" (InContainer pack)); ItemCreated(thing "pack" (InContainer box)) ]

              Expect.isTrue (Notebook.reachable looped (OnThing box)) "a loop ends, and counts as lost"
          }

          test "a secret with no clue on offer for strandedAfter turn pages can be found anywhere (#163)" {
              let far: Secret =
                  { Truth = "The keeper's hoard lies under the cave floor"
                    Clues =
                      [ clue "a loose flagstone" (AtPlace cave); clue "a map scratched on the wall" (AtPlace cave) ]
                    EarnedOn = None
                    ToldOn = None }

              let hidden = { notebook with Secrets = [ far ] }
              let pages = story hidden (quiet Notebook.strandedAfter)

              Expect.equal (Notebook.stranded pages) [ 0 ] "six turn pages, never at the cave"

              Expect.isEmpty
                  (Notebook.stranded (List.truncate Notebook.strandedAfter pages))
                  "one turn page fewer: not yet"

              Expect.isEmpty (Notebook.stranded (story notebook (quiet Notebook.strandedAfter))) "a clue was on offer"

              let after = Notebook.advance pages Notebook.noAnswers

              Expect.equal
                  (after.Secrets[0].Clues |> List.map _.Site)
                  [ Anywhere ""; Anywhere "" ]
                  "both clues can now turn up anywhere"

              let next = Evolve.fold (Evolve.ofPages pages) [ NotebookUpdated after ]
              Expect.equal (Notebook.cluesOnOffer next 99 |> List.length) 1 "and the first is on offer"

              // A visit to the cave on page 3 puts a clue on offer for page 4.
              let visit =
                  pages
                  |> List.map (fun page ->
                      match page.Number with
                      | 3 ->
                          { page with
                              Events = [ PartyMoved(cave, world.Party) ] }
                      | 4 ->
                          { page with
                              Events = [ PartyMoved(here, world.Party) ] }
                      | _ -> page)

              Expect.isEmpty (Notebook.stranded visit) "the party went to the cave and came back"

              // A second secret, written after page 5, has been out of reach for one page only.
              let late =
                  { far with
                      Truth = "The wolf guards the keeper's grave" }

              let grown =
                  pages
                  |> List.map (fun page ->
                      if page.Number = 5 then
                          { page with
                              Plotted = Some { hidden with Secrets = [ far; late ] } }
                      else
                          page)

              Expect.equal (Notebook.stranded grown) [ 0 ] "only the old secret"

              // A found clue keeps its place: it is history.
              let half =
                  { hidden with
                      Secrets =
                          [ { far with
                                Clues = [ { far.Clues[0] with FoundOn = Some 0 }; far.Clues[1] ] } ] }

              let halfAfter = Notebook.advance (story half (quiet Notebook.strandedAfter)) Notebook.noAnswers

              Expect.equal
                  (halfAfter.Secrets[0].Clues |> List.map _.Site)
                  [ AtPlace cave; Anywhere "" ]
                  "the found clue stays where it was found"
          }

          test "found clues and earned secrets are no longer on offer" {
              let withNotebook current = Evolve.fold world [ NotebookUpdated current ]

              let offeredOn number current =
                  Notebook.cluesOnOffer (withNotebook current) number |> List.map (fst >> _.Clue)

              let offered = offeredOn 9
              Expect.equal (offered notebook) [ 0 ] "the keel: one clue of a secret at a time (the purse is next)"

              let oneFound =
                  { notebook with
                      Secrets =
                          [ { secret with
                                Clues =
                                    { secret.Clues[0] with
                                        FoundOn = Some 1 }
                                    :: secret.Clues.Tail } ] }

              Expect.equal (offered oneFound) [ 1 ] "the found clue is not offered again"
              Expect.isEmpty (offeredOn 2 oneFound) "nor any other on the page after it was found (page 1)"
              Expect.equal (offeredOn 3 oneFound) [ 1 ] "the page after that, the next one"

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
              let waiting notebook = Notebook.waiting { world with Notebook = notebook }

              Expect.equal (waiting later) [ secret.Truth ] "it waits, however long, for a page that tells it (#507)"
              let told = Notebook.told 7 [ secret.Truth ] later
              Expect.equal told.Secrets[0].ToldOn (Some 7) "told on page 7"
              Expect.isEmpty (waiting told) "then no longer"
              Expect.equal (Notebook.told 9 [ secret.Truth ] told) told "the first telling keeps its page"

              let many =
                  { later with
                      Secrets =
                          [ for page in 5..-1..1 ->
                                { secret with
                                    Truth = $"truth {page}"
                                    EarnedOn = Some page } ] }

              Expect.equal (waiting many) [ "truth 3"; "truth 4"; "truth 5" ] "the three newest"

              let old lore =
                  Notebook.waiting
                      { world with
                          Notebook = later
                          Lore = lore }

              Expect.isEmpty (old [ $"It is known: {secret.Truth}" ]) "a story from before #507 told it into the lore"
              Expect.equal (old [ "The ferry runs at dawn." ]) [ secret.Truth ] "other lore tells nothing"
          }

          test "a note waits through a journey's page, which no Resolver writes (#348)" {
              let noted =
                  { notebook with
                      Pending = [ Complication(Some "a rider brings the letter") ] }

              let after events = (Notebook.advance (story noted [ events, fresh[0] ]) Notebook.noAnswers).Pending
              Expect.equal (after [ RoadTaken([], 160) ]) noted.Pending "still to be told"
              Expect.isEmpty (after []) "read on any other page"
          }

          test "nothing but its owner's death moves a clock: no page, no long rest, no stall (#339)" {
              let rest =
                  { Actor = miraId
                    Intent = "The party sleeps"
                    Kind = TakeRest LongRest }

              let resting (pages: Page list) = pages |> List.map (fun page -> { page with Actions = [ rest ] })

              for name, pages in
                  [ "quiet pages", story notebook (quiet 5)
                    "nights", resting (story notebook (quiet 5))
                    "a stall", story notebook [ for _ in 0..8 -> [], loop ]
                    "a stall with no clock", story { notebook with Clocks = [] } [ for _ in 0..8 -> [], loop ] ] do
                  for count in 1 .. pages.Length do
                      let before = (Evolve.ofPages pages).Notebook
                      let after = Notebook.advance (List.truncate count pages) Notebook.noAnswers
                      Expect.equal after.Clocks before.Clocks $"{name}: the clocks stand still"
                      Expect.isEmpty after.Pending $"{name}: nothing is brought to the party"
          }

          test "a clock stops when its owner dies" {
              let killed = story notebook [ [ LifeChanged(tam, Dead) ], fresh[0] ]
              let after = Notebook.advance killed Notebook.noAnswers
              Expect.isTrue after.Clocks[0].Stopped "stopped"
              Expect.isFalse (Notebook.running after.Clocks[0]) "not running"
              Expect.isTrue (Notebook.needs Set.empty after).Clock "the plotter is asked for another"
          }

          test "an agenda lasts only while its owner has a running clock (#164)" {
              let wants = notebook.Agendas

              let waiting = Notebook.advance (story notebook (quiet 1)) Notebook.noAnswers
              Expect.equal waiting.Agendas wants "Tam's plan is running"

              let killed =
                  Notebook.advance (story notebook [ [ LifeChanged(tam, Dead) ], fresh[0] ]) Notebook.noAnswers

              Expect.isEmpty killed.Agendas "a stopped clock's agenda goes too"

              let twoPlans =
                  { notebook with
                      Clocks =
                          [ { clock with Filled = 3 }
                            { clock with
                                Name = "Tam buys the reeve's silence"
                                Every = 9 } ] }

              let oneLeft = Notebook.advance (story twoPlans (quiet 1)) Notebook.noAnswers
              Expect.equal (oneLeft.Clocks |> List.map Notebook.running) [ false; true ] "one plan done, one running"
              Expect.equal oneLeft.Agendas wants "Tam still has a plan"

              let stray =
                  { notebook with
                      Agendas = wants.Add(CharacterId "wolf", "to be left alone") }

              Expect.equal
                  (Notebook.advance (story stray (quiet 1)) Notebook.noAnswers).Agendas
                  wants
                  "an agenda with no clock behind it is dropped"
          }

          test "the plotter is shown what is in play and the newest of what is finished (#164)" {
              let earnedOn page : Secret =
                  { secret with
                      Truth = $"truth {page}"
                      EarnedOn = Some page
                      ToldOn = None }

              let finishedClock name : ProgressClock = { clock with Name = name; Filled = 3 }

              let long =
                  { notebook with
                      Secrets = [ earnedOn 9; earnedOn 2; secret; earnedOn 30; earnedOn 4; earnedOn 12 ]
                      Clocks =
                          [ finishedClock "first"
                            { clock with
                                Name = "halted"
                                Stopped = true }
                            clock
                            finishedClock "third"
                            finishedClock "fourth" ] }

              Expect.equal (Notebook.openSecrets Set.empty long) [ secret ] "the one not yet earned"

              Expect.equal
                  (Notebook.pastSecrets long |> List.map _.Truth)
                  [ "truth 9"; "truth 12"; "truth 30" ]
                  "the three earned last, the newest last"

              Expect.equal
                  (Notebook.pastClocks long |> List.map _.Name)
                  [ "halted"; "third"; "fourth" ]
                  "the three finished last"

              Expect.equal (Notebook.pastSecrets notebook) [] "none earned yet"
              Expect.equal (Notebook.pastClocks notebook) [] "none finished yet"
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
                  (Notebook.needs Set.empty after)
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
                        Found = [ { Secret = 0; Clue = 0 } ] }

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
              Expect.equal (Notebook.needs Set.empty DmNotebook.Empty) wantAll "everything"
              let merged = Notebook.merge world 0 wantAll [] plan DmNotebook.Empty
              Expect.equal merged.Secrets.Length 1 "the secret"
              Expect.equal merged.Secrets[0].Clues.Length 2 "both clues"
              Expect.equal merged.Clocks.Length 1 "the clock"
              Expect.equal merged.Clocks[0].Every (Notebook.pagesPerStep ClockPace.Steady) "its pace"
              Expect.equal merged.Clocks[0].Filled 0 "not started"

              Expect.equal
                  merged.Scene
                  (Some
                      { Question = "Can the party get up to the cave?"
                        Endings = [ "they climb"; "they find another way" ]
                        Began = 0 })
                  "one line, empty endings dropped"

              Expect.isFalse (Notebook.needs Set.empty merged).Any "nothing missing"
          }

          test "the plotter never rewrites what is still in play" {
              let onlyScene: Notebook.Needs =
                  { Scene = true
                    Secret = false
                    Clock = false }

              let merged = Notebook.merge world 5 onlyScene [] plan { notebook with Scene = None }
              Expect.equal merged.Secrets notebook.Secrets "secrets kept"
              Expect.equal merged.Clocks notebook.Clocks "clocks kept"
              Expect.equal (merged.Scene |> Option.map _.Began) (Some 5) "the new scene, written after page 5"

              let blankScene =
                  { plan with
                      Scene = { Question = " "; Endings = [] } }

              let kept = Notebook.merge world 5 wantAll [] blankScene notebook
              Expect.equal kept.Scene notebook.Scene "an empty question leaves the scene as it was"
          }

          test "a drafted scene that asks the closed question again is dropped (#201)" {
              let onlyScene: Notebook.Needs =
                  { Scene = true
                    Secret = false
                    Clock = false }

              // The notebook as `advance` leaves it on the page that closes a scene.
              let justClosed question =
                  { notebook with
                      Scene = None
                      Pending = [ SceneOver question; Meanwhile "the hull shifts" ] }

              let merge (after: DmNotebook) =
                  Notebook.merge world 5 onlyScene (Notebook.closedQuestions [] after) plan after

              let again = merge (justClosed "can the party get-up to the cave")
              Expect.isNone again.Scene "the same words, whatever the case and the marks: no scene this page"
              Expect.isTrue (Notebook.needs Set.empty again).Scene "so the next step asks the plotter again"

              let other = merge (justClosed "Will the tide cut them off?")
              Expect.equal (other.Scene |> Option.map _.Began) (Some 5) "another question is kept"
          }

          test "a closed question never comes back: not a page later, and not after another scene (#201)" {
              // The #201 story: the plotter asked about Pip's fall again after the page that closed it, and again
              // two pages later.
              let fall =
                  "Can Hilde catch the edge of the map case or Pip's boot before he tumbles into the abyss of the lower ledge?"

              let hold = "Will Hilde's strength hold Pip's weight long enough to secure him?"

              let onlyScene: Notebook.Needs =
                  { Scene = true
                    Secret = false
                    Clock = false }

              let draft question : Plot.Plan =
                  { plan with
                      Scene =
                          { Question = question
                            Endings = [ "he falls" ] } }

              let noScene =
                  { notebook with
                      Scene = None
                      Pending = [] }

              let page number (pending: DmNote list) =
                  { blank with
                      Number = number
                      Plotted = Some { noScene with Pending = pending } }

              // The step after page 4 closed the fall; the step after page 5 closed the next scene.
              let pages =
                  [ { blank with Plotted = Some notebook }
                    page 4 [ SceneOver fall; Meanwhile "the hull shifts" ]
                    page 5 [ SceneOver hold ]
                    { blank with Number = 6 } ]

              let closed = Notebook.closedQuestions pages noScene
              Expect.equal closed [ hold; fall ] "every closed question, the newest first; nothing is stored for it"

              let first = Notebook.merge world 6 onlyScene closed (draft fall) noScene
              Expect.isNone first.Scene "the fall, drafted again two scenes later: dropped"

              // The dropped draft left no scene and no note. A page later the plotter drafts the same question.
              let later =
                  pages
                  @ [ { blank with
                          Number = 7
                          Plotted = Some first } ]

              let second = Notebook.merge world 7 onlyScene (Notebook.closedQuestions later first) (draft fall) first
              Expect.isNone second.Scene "and drafted a second time, a page later: dropped again"

              let reworded =
                  draft
                      "can Hilde catch the edge of the map-case, or Pip's boot, before he tumbles into the abyss of the lower ledge"

              Expect.isNone
                  (Notebook.merge world 7 onlyScene closed reworded noScene).Scene
                  "the same words with other marks are the same question"

              let fresh = draft "What waits for Pip on the lower ledge?"

              Expect.equal
                  ((Notebook.merge world 7 onlyScene closed fresh noScene).Scene |> Option.map _.Began)
                  (Some 7)
                  "a new question is kept"

              Expect.equal
                  (Notebook.closedQuestions
                      []
                      { noScene with
                          Pending = [ SceneOver fall ] })
                  [ fall ]
                  "the question that this step closed is counted before any page records it"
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
                    Pace = ClockPace.Fast }

              let long: Plot.Clock =
                  { Name = "Tam's debt"
                    Owner = OwnerId "old-tam"
                    Wants = "to pay off the reeve"
                    Steps = [ for step in 1..9 -> $"step {step}" ]
                    Pace = ClockPace.Fast }

              let byMira =
                  { long with
                      Name = "Mira's plan"
                      Owner = OwnerId "mira" }

              let merged =
                  Notebook.merge
                      world
                      0
                      wantAll
                      []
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
                      []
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

          testProperty "whatever the answers, nothing is lost and no clock moves"
          <| fun (sceneAnswered: bool) (found: (int * int) list) (rounds: int) ->
              let turns = abs rounds % 6 + 1

              let pages =
                  story notebook [ for index in 0 .. turns - 1 -> [], (if index % 2 = 0 then loop else fresh[index]) ]

              let answers: Notebook.Answers =
                  { SceneAnswered = sceneAnswered
                    Found =
                      found
                      |> List.map (fun (secretIndex, clueIndex) ->
                          { Secret = secretIndex
                            Clue = clueIndex }) }

              let after = Notebook.advance pages answers

              after.Secrets.Length = notebook.Secrets.Length
              && after.Secrets[0].Truth = secret.Truth
              && after.Secrets[0].Clues.Length = secret.Clues.Length
              && after.Clocks = notebook.Clocks
              && after.Agendas = notebook.Agendas ]
