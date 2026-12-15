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
      Cost = None
      Cast = None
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

/// A check `actor` passed or failed.
let private check (actor: CharacterId) (success: bool) =
    Checked(
        actor,
        SkillCheck Athletics,
        15,
        { Faces = [ 7 ]
          Kept = 7
          Modifier = 2
          Total = 9
          Advantage = Normal },
        success
    )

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

          test "the hinder question needs more: 0.95 in every order" {
              Expect.isTrue (Notebook.yes [ odds 0.93 0.07; odds 0.94 0.06 ]) "enough for a scene or a clue"
              Expect.isFalse (Notebook.hindered [ odds 0.93 0.07; odds 0.99 0.01 ]) "not for a plan set back"
              Expect.isTrue (Notebook.hindered [ odds 0.95 0.05; odds 1.0 0.0 ]) "0.95 in both orders is"
              Expect.isFalse (Notebook.hindered [ odds 1.0 0.0; None ]) "a missing order changes nothing"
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
                    EarnedOn = None }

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

          test "a stall is nudged once: the stuck pages after it bring no other complication (#164)" {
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

              for stuckPages in [ 3; 4 ] do
                  let pages = story both [ for _ in 0..stuckPages -> [], loop ]
                  Expect.equal (Pacing.stuckRun pages) stuckPages "the stall goes on"
                  let after = Notebook.advance pages Notebook.noAnswers
                  Expect.isEmpty after.Pending $"no note after {stuckPages} stuck pages"
                  Expect.equal (after.Clocks |> List.map _.Filled) [ 0; 1 ] "no clock ticked"

              let none = { notebook with Clocks = [] }
              let bare = Notebook.advance (story none [ for _ in 0..3 -> [], loop ]) Notebook.noAnswers
              Expect.isEmpty bare.Pending "nor a second complication from the scene"

              // An unstuck page ends the stall; the next one is nudged again.
              let second = story both [ [], loop; [], loop; [], loop; [], loop; [], fresh[0]; [], loop; [], loop ]
              Expect.equal (Pacing.stuckRun second) 2 "a new stall, two pages long"

              Expect.equal
                  (Notebook.advance second Notebook.noAnswers).Pending
                  [ Complication(Some "the buyer's cart arrives") ]
                  "its own complication"
          }

          test "an agenda lasts only while its owner has a running clock (#164)" {
              let wants = notebook.Agendas

              let waiting = Notebook.advance (story notebook (quiet 1)) Notebook.noAnswers
              Expect.equal waiting.Agendas wants "Tam's plan is running"

              let nearlyDone =
                  { notebook with
                      Clocks = [ { clock with Filled = 2; Waited = 1 } ] }

              let finished = Notebook.advance (story nearlyDone (quiet 1)) Notebook.noAnswers
              Expect.isFalse (Notebook.running finished.Clocks[0]) "the plan is done"
              Expect.isEmpty finished.Agendas "so what Tam wanted is over"

              let world = Evolve.fold (Evolve.ofPages (story nearlyDone (quiet 1))) [ NotebookUpdated finished ]
              Expect.isEmpty (Notebook.agendasHere world) "and the Resolver is no longer told it"

              let killed =
                  Notebook.advance (story notebook [ [ LifeChanged(tam, Dead) ], fresh[0] ]) Notebook.noAnswers

              Expect.isEmpty killed.Agendas "a stopped clock's agenda goes too"

              let twoPlans =
                  { notebook with
                      Clocks =
                          [ { clock with Filled = 2; Waited = 1 }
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
                      EarnedOn = Some page }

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

              Expect.equal (Notebook.openSecrets long) [ secret ] "the one not yet earned"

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

          test "a drafted scene that asks the closed question again is dropped (#201)" {
              let onlyScene: Notebook.Needs =
                  { Scene = true
                    Secret = false
                    Clock = false }

              let closed question =
                  { notebook with
                      Scene = None
                      Pending = [ SceneOver question; Meanwhile "the hull shifts" ] }

              let again = Notebook.merge world 5 onlyScene plan (closed "can the party get up to the cave")
              Expect.isNone again.Scene "the same words, whatever the case and the marks: no scene this page"
              Expect.isTrue (Notebook.needs again).Scene "so the next step asks the plotter again"

              let other = Notebook.merge world 5 onlyScene plan (closed "Will the tide cut them off?")
              Expect.equal (other.Scene |> Option.map _.Began) (Some 5) "another question is kept"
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

          test "a failed roll may move a clock that runs, has more than one step left and has not just moved" {
              Expect.equal (Notebook.costClock notebook) (Some 0) "three steps, none filled"

              let near =
                  { notebook with
                      Clocks = [ { clock with Filled = 2 } ] }

              Expect.equal (Notebook.costClock near) None "one step left: the outcome is never a roll's price"

              let stopped =
                  { notebook with
                      Clocks = [ { clock with Stopped = true } ] }

              Expect.equal (Notebook.costClock stopped) None "a stopped clock"
              Expect.equal (Notebook.costClock DmNotebook.Empty) None "no notebook, no clock"

              let ahead =
                  { clock with
                      Name = "The tide takes the wreck"
                      Filled = 1 }

              let both =
                  { notebook with
                      Clocks = [ ahead; clock ] }

              Expect.equal (Notebook.costClock both) (Some 1) "the one with the most steps left"
              Expect.equal (Notebook.costClock { both with Clocks = [ clock; clock ] }) (Some 0) "the first of equals"

              let moved =
                  { notebook with
                      Clocks = [ ahead ]
                      Pending = [ Meanwhile "Tam sends word to a buyer" ] }

              Expect.equal (Notebook.costClock moved) None "it ticked after the last page: not twice on one page"
              Expect.equal (Notebook.costClock { moved with Pending = [] }) (Some 0) "an older tick does not hold it"
          }

          test "the costs of failed rolls come round: a step, position, gear; without a step, position and gear" {
              let failure = [ check miraId false ]

              let costOn (plotted: DmNotebook) (earlier: FailCost option list) =
                  let pages =
                      story plotted (quiet earlier.Length)
                      |> List.mapi (fun index page ->
                          if index = 0 then page else { page with Cost = earlier[index - 1] })

                  Notebook.failCost (Evolve.ofPages pages) pages failure

              Expect.equal (costOn notebook []) (Some(ClockStep 0)) "the first failure: the clock's next step"
              Expect.equal (costOn notebook [ Some(ClockStep 0) ]) (Some WorsePosition) "then position"
              Expect.equal (costOn notebook [ Some(ClockStep 0); Some WorsePosition ]) (Some LostGear) "then gear"
              Expect.equal (costOn notebook [ Some WorsePosition; Some LostGear ]) (Some(ClockStep 0)) "then round"
              Expect.equal (costOn notebook [ Some LostGear; None ]) (Some(ClockStep 0)) "a page with no cost between"
              Expect.equal (costOn notebook [ Some PendingStep ]) (Some WorsePosition) "a pending step was a step"

              let bare = DmNotebook.Empty
              Expect.equal (costOn bare []) (Some WorsePosition) "no notebook: position first"
              Expect.equal (costOn bare [ Some WorsePosition ]) (Some LostGear) "then gear"
              Expect.equal (costOn bare [ Some WorsePosition; Some LostGear ]) (Some WorsePosition) "and round"

              let near =
                  { notebook with
                      Clocks = [ { clock with Filled = 2 } ] }

              Expect.equal (costOn near [ Some LostGear ]) (Some WorsePosition) "no step to give: the next kind"

              let stalled =
                  { notebook with
                      Pending = [ Complication(Some "the buyer's cart arrives") ] }

              Expect.equal (costOn stalled []) (Some PendingStep) "the stall nudge's step is the cost: no second tick"

              Expect.equal
                  (costOn
                      { notebook with
                          Pending = [ Complication None ] }
                      [])
                  (Some(ClockStep 0))
                  "no step in it"

              let pages = story notebook []
              let world = Evolve.ofPages pages
              Expect.equal (Notebook.failCost world pages []) None "no roll"
              Expect.equal (Notebook.failCost world pages [ check miraId true ]) None "a pass"
              Expect.equal (Notebook.failCost world pages [ check tam false ]) None "someone else's failure"
          }

          test "gear comes only when it is due: after gearGap other costs, and with a thing to take (round 4)" {
              let failure = [ check miraId false ]

              // Each earlier turn page: the cost it recorded and its events.
              let costOn (plotted: DmNotebook) (earlier: (FailCost * Event list) list) =
                  let pages =
                      story
                          plotted
                          [ for index, (_, events) in List.indexed earlier -> events, $"Page {index} of its own." ]
                      |> List.mapi (fun index page ->
                          if index = 0 then
                              page
                          else
                              { page with
                                  Cost = Some(fst earlier[index - 1]) })

                  Notebook.failCost (Evolve.ofPages pages) pages failure

              let plain (costs: FailCost list) = costs |> List.map (fun cost -> cost, [])
              let step = ClockStep 0
              let opened = [ step; WorsePosition; LostGear ]

              Expect.equal
                  (costOn notebook (plain (opened @ [ step; WorsePosition ])))
                  (Some step)
                  "gear is not due after position: the step again"

              Expect.equal
                  (costOn notebook (plain (opened @ [ step; WorsePosition; step; WorsePosition ])))
                  (Some step)
                  "nor four costs on"

              Expect.equal
                  (costOn notebook (plain (opened @ [ step; WorsePosition; step; WorsePosition; step; WorsePosition ])))
                  (Some LostGear)
                  "gearGap costs on, after position: gear"

              let bare = DmNotebook.Empty

              Expect.equal
                  (costOn bare (plain [ WorsePosition; LostGear; WorsePosition ]))
                  (Some WorsePosition)
                  "no step and no gear due: position again (its note asks for another condition)"

              Expect.equal
                  (costOn bare (plain ([ WorsePosition; LostGear ] @ List.replicate Notebook.gearGap WorsePosition)))
                  (Some LostGear)
                  "then gear"

              // Nothing to take: every plain thing the party carries was already marked by a cost page.
              let world = Evolve.fold Evolve.empty setupEvents

              let marked =
                  world.Items.Values
                  |> Seq.filter (fun item -> item.Kind.IsGear)
                  |> Seq.map (fun item -> TagSet(Item item.Id, "wet"))
                  |> Seq.toList

              Expect.isNonEmpty marked "the party carries plain gear"
              Expect.equal (costOn notebook [ WorsePosition, marked ]) (Some step) "nothing to take: the step"
              Expect.equal (costOn bare [ WorsePosition, marked ]) (Some WorsePosition) "nothing to take, no step"
          }

          test "the things a gear cost may take: plain gear in the party's hands, never one taken before (round 4)" {
              let world = Evolve.fold Evolve.empty setupEvents
              let opening = story notebook []
              let offered = Notebook.costItems world opening [ check miraId false ]
              Expect.isNonEmpty offered "something to offer"
              Expect.isLessThanOrEqual offered.Length 3 "three at most"

              for item in offered do
                  Expect.isTrue item.Kind.IsGear "never a weapon, armour or treasure"

                  Expect.isTrue
                      (match item.Holder with
                       | HeldBy who -> List.contains who world.Party
                       | InLocation _
                       | InContainer _ -> false)
                      "in a party member's own hands"

              let own (who: CharacterId) (item: Item) = item.Holder = HeldBy who

              for who in world.Party do
                  let first = Notebook.costItems world opening [ check who false ]

                  if first |> List.exists (own who) then
                      Expect.isTrue (own who first.Head) "the things of whoever failed come first"

              // A thing that a cost page dropped is not offered again, even when it is back in hand.
              let dropped = offered.Head

              let later =
                  story notebook [ [ ItemTransferred(dropped.Id, InLocation world.PartyLocation) ], "It falls." ]
                  |> List.mapi (fun index page -> if index = 1 then { page with Cost = Some LostGear } else page)

              let again = Notebook.costItems world later [ check miraId false ]
              Expect.isFalse (again |> List.exists (fun item -> item.Id = dropped.Id)) "no thing is taken twice"

              // The same event on a page with no cost is the party's own doing.
              let own' =
                  story notebook [ [ ItemTransferred(dropped.Id, InLocation world.PartyLocation) ], "It falls." ]

              Expect.equal
                  (Notebook.costItems world own' [ check miraId false ])
                  offered
                  "not a cost page: still offered"
          }

          test "the conditions the last cost pages gave are named, and no older ones (round 4)" {
              let world = Evolve.fold Evolve.empty setupEvents

              let pagesOf (turns: (FailCost option * Event list) list) =
                  story notebook [ for index, (_, events) in List.indexed turns -> events, $"Page {index} of its own." ]
                  |> List.mapi (fun index page ->
                      if index = 0 then
                          page
                      else
                          { page with
                              Cost = fst turns[index - 1] })

              let prone = [ ConditionAdded(miraId, Prone, None) ]
              let frightened = [ ConditionAdded(miraId, Frightened, None) ]

              Expect.equal (Notebook.costConditions world (pagesOf [])) [] "no cost page yet"

              Expect.equal
                  (Notebook.costConditions world (pagesOf [ Some WorsePosition, prone; None, frightened ]))
                  [ Prone ]
                  "a cost page's condition; a page with no cost gives none"

              Expect.equal
                  (Notebook.costConditions
                      world
                      (pagesOf [ Some WorsePosition, prone; Some(ClockStep 0), frightened; Some LostGear, [] ]))
                  [ Frightened; Prone ]
                  "the last conditionGap cost pages, in the type's order"

              Expect.equal
                  (Notebook.costConditions
                      world
                      (pagesOf
                          [ Some WorsePosition, prone
                            Some(ClockStep 0), frightened
                            Some LostGear, []
                            Some WorsePosition, [ ConditionAdded(tam, Restrained, None) ] ]))
                  [ Frightened ]
                  "Prone is four cost pages back: free again; someone else's condition is not the party's"
          }

          test "a failed roll's cost never destroys what the party carries (round 4)" {
              let world = Evolve.fold Evolve.empty setupEvents
              let carried = world.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy miraId)
              let destroy = DestroyItem(carried.Id, "swept away")
              let other = SetFact("tide", "in")

              let kept, refused = Rulings.costLimits world (Some LostGear) [ destroy; other ]
              Expect.equal kept [ other ] "the other op is applied"
              Expect.equal (refused |> List.map _.Op) [ destroy ] "the destroy is refused"
              Expect.equal (refused |> List.collect _.Errors) [ Rulings.costDestroyReason ] "with the way out"

              for cost in [ ClockStep 0; PendingStep; WorsePosition ] do
                  Expect.equal (Rulings.costLimits world (Some cost) [ destroy ] |> fst) [] "on every kind of cost page"

              Expect.equal
                  (Rulings.costLimits world None [ destroy; other ])
                  ([ destroy; other ], [])
                  "no cost: untouched"

              // A thing that lies in the place is not the party's.
              let lying = Evolve.fold world [ ItemTransferred(carried.Id, InLocation world.PartyLocation) ]
              Expect.equal (Rulings.costLimits lying (Some LostGear) [ destroy ] |> fst) [ destroy ] "not carried: kept"
          }

          test "the fit question is asked about each condition that a cost puts on a party member (round 5)" {
              let world = Evolve.fold Evolve.empty setupEvents
              let onMira = AddCondition(miraId, Prone, None)
              let onTam = AddCondition(tam, Frightened, Some 10)

              for cost in [ ClockStep 0; PendingStep; WorsePosition; LostGear ] do
                  Expect.equal (Rulings.fitAsked world (Some cost) onMira) (Some(miraId, Prone)) "on every kind of cost"

              Expect.isNone (Rulings.fitAsked world None onMira) "no cost on the page: not asked"
              Expect.isNone (Rulings.fitAsked world (Some WorsePosition) onTam) "someone outside the party: not asked"

              Expect.isNone
                  (Rulings.fitAsked world (Some WorsePosition) (SetFact("tide", "in")))
                  "another op: not asked"
          }

          test "a cost's condition is kept only on a confident YES in both orders; a failed call keeps it" {
              Expect.isTrue (Rulings.fitKept [ odds 0.95 0.05; odds 0.85 0.15 ]) "YES in both orders"
              Expect.isFalse (Rulings.fitKept [ odds 0.95 0.05; odds 0.6 0.4 ]) "one order unsure: dropped"
              Expect.isFalse (Rulings.fitKept [ odds 0.1 0.9; odds 0.2 0.8 ]) "NO: dropped"
              Expect.isFalse (Rulings.fitKept [ odds 0.2 0.1; odds 0.2 0.1 ]) "too little mass on YES and NO: dropped"
              Expect.isTrue (Rulings.fitKept [ odds 0.95 0.05; None ]) "no odds in an order: the call failed, kept"
              Expect.isTrue (Rulings.fitKept [ None; None ]) "no odds at all: kept"
          }

          test "a condition that the fit question refused is a rejection with the way out; the other ops are kept" {
              let forced = AddCondition(miraId, Poisoned, Some 60)
              let other = SetFact("tide", "in")
              let kept, refused = Rulings.fitLimits [ forced ] [ forced; other ]
              Expect.equal kept [ other ] "the other op is applied"
              Expect.equal (refused |> List.map _.Op) [ forced ] "the unfit condition is refused"
              Expect.equal (refused |> List.collect _.Errors) [ Rulings.fitReason ] "with the way out"
              Expect.equal (Rulings.fitLimits [] [ forced; other ]) ([ forced; other ], []) "nothing unfit: untouched"
          }

          test "a cost that names a step always has its words, and they are the step the plot step fills" {
              let stalled =
                  { notebook with
                      Pending = [ Complication(Some "the buyer's cart arrives") ] }

              Expect.equal (Notebook.costStep notebook (ClockStep 0)) (Some "Tam sends word to a buyer") "the next step"
              Expect.equal (Notebook.costStep stalled PendingStep) (Some "the buyer's cart arrives") "the pending step"
              Expect.equal (Notebook.costStep notebook WorsePosition) None "position names none"
              Expect.equal (Notebook.costStep notebook LostGear) None "gear names none"
              Expect.equal (Notebook.costStep notebook (ClockStep 4)) None "no such clock"

              let pages = story notebook (quiet 1)

              let paid =
                  [ pages[0]
                    { pages[1] with
                        Cost = Some(ClockStep 0) } ]

              let after = Notebook.advance paid Notebook.noAnswers
              Expect.equal after.Clocks[0].Filled 1 "the step is filled"
              Expect.equal after.Clocks[0].Waited 0 "and the wait starts again"
              Expect.isEmpty after.Pending "with no note: it happened on the page"

              Expect.equal
                  (Some clock.Steps[after.Clocks[0].Filled - 1])
                  (Notebook.costStep notebook (ClockStep 0))
                  "the step filled is the step the note named"
          }

          test "the clock a failed roll moved gets no other tick from that page, and its last step is never the cost" {
              let fast =
                  { notebook with
                      Clocks = [ { clock with Every = 1 } ] }

              let pages = story fast (quiet 1)
              let timed = Notebook.advance pages Notebook.noAnswers
              Expect.equal timed.Clocks[0].Filled 1 "by time alone it ticks"
              Expect.equal timed.Pending [ Meanwhile "Tam sends word to a buyer" ] "with its note"

              let paid =
                  Notebook.advance
                      [ pages[0]
                        { pages[1] with
                            Cost = Some(ClockStep 0) } ]
                      Notebook.noAnswers

              Expect.equal paid.Clocks[0].Filled 1 "one step, not two"
              Expect.isEmpty paid.Pending "and no note"

              let near =
                  { notebook with
                      Clocks = [ { clock with Filled = 2; Every = 9 } ] }

              let last = story near (quiet 1)

              let unpaid =
                  Notebook.advance
                      [ last[0]
                        { last[1] with
                            Cost = Some(ClockStep 0) } ]
                      Notebook.noAnswers

              Expect.equal unpaid.Clocks[0].Filled 2 "a cost never fills the last step"

              Expect.equal
                  unpaid
                  (Notebook.advance last Notebook.noAnswers)
                  "the page moves the notebook as with no cost"

              // The stall nudge on the same page goes to another clock.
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

              let costly =
                  (stuck |> List.truncate 3)
                  @ [ { stuck[3] with
                          Cost = Some(ClockStep 1) } ]

              let after = Notebook.advance costly Notebook.noAnswers
              Expect.equal after.Clocks[1].Filled 2 "the cost's step"
              Expect.equal after.Clocks[0].Filled 1 "the nudge's step, on the other clock"
              Expect.equal after.Pending [ Complication(Some "Tam sends word to a buyer") ] "the nudge's note alone"
          }

          test "a page with no clock-step cost moves the notebook exactly as before" {
              let pages =
                  story
                      { notebook with
                          Clocks = [ { clock with Every = 1 } ] }
                      (quiet 2)

              for cost in [ Some WorsePosition; Some LostGear; Some PendingStep; Some(ClockStep 7) ] do
                  let marked = (pages |> List.truncate 2) @ [ { pages[2] with Cost = cost } ]

                  Expect.equal
                      (Notebook.advance marked Notebook.noAnswers)
                      (Notebook.advance pages Notebook.noAnswers)
                      $"%A{cost}"
          }

          testProperty "a failed roll's step never adds a second tick to a clock"
          <| fun (filled: int) (every: int) (cost: bool) ->
              let before =
                  { clock with
                      Filled = abs filled % 3
                      Every = abs every % 3 + 1 }

              let pages = story { notebook with Clocks = [ before ] } (quiet 1)

              let last =
                  { pages[1] with
                      Cost = (if cost then Some(ClockStep 0) else None) }

              let after = (Notebook.advance [ pages[0]; last ] Notebook.noAnswers).Clocks[0]
              after.Filled - before.Filled <= 1 && after.Filled <= after.Steps.Length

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
              && after.Agendas = (if Notebook.running after.Clocks[0] then notebook.Agendas else Map.empty) ]
