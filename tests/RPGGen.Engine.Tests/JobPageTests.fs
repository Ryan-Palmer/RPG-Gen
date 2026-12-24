/// Whole pages at the place of a job (#334, docs/design/jobs-in-play.md section 3a): somebody there stands in the way, and no
/// failed look hides what is plain to see. The calls are stubbed.
module RPGGen.Engine.Tests.JobPageTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"
let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private opened = Evolve.fold Evolve.empty setup
let private town = opened.PartyLocation
let private kiln = LocationId "the-kiln"
let private quest = QuestId "the-stamp"
let private shown = "On the shelf stand nine clay owls, and each has one eye."

let private mira = opened.Characters[miraId]

let private someone id name place =
    { mira with
        Id = CharacterId id
        Name = name
        Kind = NonPlayer
        Concept = "a potter"
        Visual = "a potter"
        Description = "A potter."
        Attitude = Indifferent
        Location = place }

let private anything = opened.Items.Values |> Seq.head
let private somewhere = opened.Locations[town]

let private stamp: Item =
    { anything with
        Id = ItemId "stamp"
        Name = "a wooden owl stamp with a crack"
        Holder = HeldBy(CharacterId "orra") }

let private hook inView : Hook =
    { Key = HookKey "h1"
      Title = "The Stamp"
      Goal = "Go to the kiln and bring back the owl stamp."
      Holder = ContactPerson(CharacterId "wend")
      Pay = Small
      Taken = None
      Place =
        Some
            { At = kiln
              Why = "Wend needs it."
              Wants =
                [ CharacterId "orra", "To keep the stamp on her own shelf."; CharacterId "pell", "To see it gone." ]
              Really = "The owls are a map."
              Against = CharacterId "orra"
              Thing = Some stamp.Id
              Shown = shown
              InView = inView } }

let private page number events : Page =
    { NotebookPromptTests.blank number with
        Events = events
        Summary = "They went on."
        Narration = "They went on. Orra and Pell are at the kiln." }

/// The job taken on page 0 in the town.
let private taken inView =
    let place =
        { somewhere with
            Id = kiln
            Name = "The Kiln"
            Exits = [] }

    page
        0
        (setup
         @ [ LocationCreated place
             ExitAdded(
                 town,
                 { To = kiln
                   Label = "the way to the kiln"
                   Tags = Set.empty }
             )
             CharacterCreated(someone "wend" "Wend" town)
             CharacterCreated(someone "orra" "Orra" kiln)
             CharacterCreated(someone "pell" "Pell" kiln)
             ItemCreated stamp
             HooksSeeded(town, 0, [ hook inView ])
             QuestStarted
                 { Id = quest
                   Title = "The Stamp"
                   Goal = "Bring back the owl stamp."
                   Notes = []
                   Status = Active }
             HookTaken(HookKey "h1", quest, 0) ])

let private walkIn number = page number [ PartyMoved(kiln, opened.Party) ]

let private look: PlannedAction =
    { Actor = miraId
      Intent = "Mira studies the shelf"
      Kind = Check("it is dusty", SkillCheck Investigation, Hard, Normal, None) }

let private talk: PlannedAction =
    { Actor = miraId
      Intent = "Mira asks Pell for the stamp"
      Kind = NoRoll "talking" }

let private play pages action (edit: Resolution -> Resolution) =
    ReplyTests.playWith
        (new Cassette.Handler(Cassette.Replay "no-such-folder"))
        pages
        action
        (edit (ReplyTests.resolutionWith None))
        "Mira looks round the kiln."

let private rolledOn (pages: Page list) face action =
    let world = Evolve.ofPages pages
    let rolls = (Mechanics.run (Rng.fixedRolls [ face ]) world [ action ]).Rolls
    JobVisit.told world pages world rolls

let private heldOn pages = JobVisit.held (Evolve.ofPages pages) pages |> List.map _.By

let private context (pages: Page list) : Decide.Context =
    let world = Evolve.ofPages pages

    { Rng = Rng.seeded 7UL
      AttackedThisPage = Set.empty
      Denials =
        Some
            { Denials.ofPage world [] with
                Held = JobVisit.held world pages }
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

let private refused pages op =
    match Decide.applyOps (context pages) (Evolve.ofPages pages) [ op ] with
    | _, _, rejected ->
        rejected
        |> List.exists (fun refusal -> refusal.Errors |> List.exists _.Contains("Orra stands in the way"))

[<Tests>]
let tests =
    testList
        "at a job's place (#334)"
        [ test "whoever is against the goal has the first page that begins there, and no other" {
              let atHome = [ taken true ]
              let arrived = atHome @ [ walkIn 1 ]
              let speaker pages = JobVisit.speaker (Evolve.ofPages pages) pages |> Option.map _.Name
              Expect.equal (speaker atHome) None "not from afar"
              Expect.equal (speaker arrived) (Some "Orra") "once they are in"
              let heard = arrived @ [ page 2 [] ]
              Expect.equal (speaker heard) None "once"
              Expect.equal (heldOn atHome) [ CharacterId "orra" ] "held from the start"
              Expect.equal (heldOn arrived) [ CharacterId "orra" ] "and while she has the page"
              Expect.isEmpty (heldOn heard) "then the party does as it likes"

              let left = arrived @ [ page 2 [ PartyMoved(town, opened.Party) ]; page 3 [] ]
              Expect.isEmpty (heldOn left) "also after they have gone home"
          }

          test "nobody is held by the dead or by somebody who has gone" {
              let arrived = [ taken true; walkIn 1 ]
              let orra = CharacterId "orra"
              let dead = arrived @ [ page 2 [ LifeChanged(orra, Dead) ] ]
              Expect.isEmpty (heldOn dead) "dead"
              let away = [ taken true; page 1 [ CharacterMoved(orra, town) ] ]
              Expect.isEmpty (heldOn away) "gone"
          }

          test "while she is not heard, the goal is not met: no ending, no stamp, no second stamp; other things go" {
              let arrived = [ taken true; walkIn 1 ]
              let heard = arrived @ [ page 2 [] ]
              let mira = Destination "mira"

              let made name =
                  CreateItem
                      { Name = name
                        Description = name
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = mira
                        Quantity = 1 }

              for op in [ CompleteQuest(quest, "done"); TransferItem(stamp.Id, mira); made "Wooden Owl Stamp" ] do
                  Expect.isTrue (refused arrived op) $"%A{op}"
                  Expect.isFalse (refused heard op) $"later: %A{op}"

              Expect.isFalse (refused arrived (made "Clay Cup")) "a cup is no stamp"
              Expect.isFalse (refused arrived (TransferItem(stamp.Id, Destination "pell"))) "among themselves"
          }

          test "what is in view is told when they walk in, once, and again when a look fails" {
              let atHome = [ taken true ]
              let world = Evolve.ofPages atHome
              let inside = Evolve.fold world [ PartyMoved(kiln, world.Party) ]
              Expect.equal (JobVisit.told world atHome inside []) [ $"In plain view there: {shown}" ] "on the way in"
              let arrived = atHome @ [ walkIn 1 ]
              Expect.isEmpty (rolledOn arrived 20 look) "a good look is the storyteller's"
              Expect.equal (rolledOn arrived 1 look) [ $"Still in plain view: {shown}" ] "a bad one hides nothing"
              Expect.isEmpty (rolledOn arrived 1 talk) "no look"
          }

          test "what is not in view takes a good look, and then no bad one hides it" {
              let atHome = [ taken false ]
              let world = Evolve.ofPages atHome
              let inside = Evolve.fold world [ PartyMoved(kiln, world.Party) ]
              Expect.isEmpty (JobVisit.told world atHome inside []) "nothing on the way in"
              let arrived = atHome @ [ walkIn 1 ]
              Expect.isEmpty (rolledOn arrived 1 look) "a bad look finds nothing"
              Expect.isEmpty (JobVisit.inSight (Evolve.ofPages arrived) arrived) "and says nothing"
              Expect.equal (rolledOn arrived 20 look) [ $"The look finds this: {shown}" ] "a good one does"

              let rolls = (Mechanics.run (Rng.fixedRolls [ 20 ]) (Evolve.ofPages arrived) [ look ]).Rolls

              let found = arrived @ [ { page 2 [] with Rolls = rolls } ]
              Expect.equal (rolledOn found 1 look) [ $"Still in plain view: {shown}" ] "it is there now"
          }

          test "both writers are told that a failed look leaves it where it is" {
              let arrived = [ taken true; walkIn 1 ]
              let world = Evolve.ofPages arrived

              let note face =
                  OutcomePrompts.note world world (Mechanics.run (Rng.fixedRolls [ face ]) world [ look ]) arrived

              Expect.stringContains (note 1) shown "it is in the note"
              Expect.equal (note 20) "" "no failed look, no note"
          }

          testTask "a whole page: she answers though Pell is asked, and the ending is refused" {
              let! (page: Page), _, (resolving: string list), (narrating: string list) =
                  play [ taken true; walkIn 1 ] talk (fun resolution ->
                      { resolution with
                          Reply =
                              Some
                                  { Who = ReplierId "orra"
                                    Says = "That stamp stays with me." }
                          Ops = [ CompleteQuest(quest, "done") ] })

              let asked = resolving |> List.head
              Expect.stringContains asked "IN THE WAY: Orra [orra]" "the note"

              Expect.stringContains
                  asked
                  "\"Who\":{\"type\":\"string\",\"enum\":[\"orra\"]}"
                  "she alone, and never nobody"

              Expect.isFalse (page.Events |> List.exists _.IsQuestEnded) "not over"
              Expect.hasLength page.Rejected 1 "refused"
              Expect.stringContains page.Narration "That stamp stays with me." "on the page"
              Expect.isTrue (narrating |> List.exists _.Contains("That stamp stays with me.")) "told to the storyteller"
          }

          testTask "a whole page: her words are left out, so code says that she is in the way" {
              let! (page: Page), _, _, _ =
                  play [ taken true; walkIn 1 ] talk (fun resolution ->
                      { resolution with
                          Reply = Some { Who = ReplierId "orra"; Says = "" } })

              Expect.stringContains page.Beat "Orra stands in the party's way" "in the beat"
          }

          testTask "a whole page: they walk in, and the storyteller is told what is to be seen" {
              let! (page: Page), _, _, (narrating: string list) =
                  play [ taken true ] talk (fun resolution ->
                      { resolution with
                          Ops = [ MoveParty kiln ] })

              Expect.stringContains page.Beat shown "in the beat"
              Expect.stringContains page.Summary shown "and in the summary, for later pages"
              Expect.isTrue (narrating |> List.exists _.Contains(shown)) "told"
          } ]
