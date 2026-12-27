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
              Stood = false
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

let private plead: PlannedAction =
    { Actor = miraId
      Intent = "Mira pleads with Pell for the stamp"
      Kind = Check("it is hers", SkillCheck Persuasion, Hard, Normal, None) }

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
    JobVisit.told world pages world rolls |> List.map _.Says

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

              let speakerOn face action pages =
                  let world = Evolve.ofPages pages
                  let rolls = (Mechanics.run (Rng.fixedRolls [ face ]) world [ action ]).Rolls

                  JobVisit.speaker world pages rolls
                  |> Option.map (fun speaker -> Id.character speaker.Person, speaker.IsLast)

              let speaker = speakerOn 1 plead
              Expect.equal (speaker atHome) None "not from afar"
              Expect.equal (speaker arrived) (Some("orra", false)) "once they are in"
              let heard = arrived @ [ page 2 [] ]
              Expect.equal (speaker heard) None "once"
              Expect.equal (speakerOn 20 plead heard) (Some("orra", true)) "and again when the party wins a roll"
              Expect.equal (speakerOn 20 look heard) None "a good look is no try"
              Expect.equal (heldOn atHome) [ CharacterId "orra" ] "held from the start"
              Expect.equal (heldOn arrived) [ CharacterId "orra" ] "and while she has the page"
              Expect.equal (heldOn heard) [ CharacterId "orra" ] "she still stops the first try in front of her"
              let stopped = heard @ [ page 3 [ GoalRefused(HookKey "h1") ] ]
              Expect.isEmpty (heldOn stopped) "then the party does as it likes"
              Expect.equal (speakerOn 20 plead stopped) None "and hears no more from her"

              let left = arrived @ [ page 2 [ PartyMoved(town, opened.Party) ]; page 3 [] ]
              Expect.isEmpty (heldOn left) "also after they have gone home"
          }

          test "whoever has the page tells an earned truth only if it was put to them (#507)" {
              let world = Evolve.ofPages [ taken true; walkIn 1 ]
              let person id = world.Characters[CharacterId id]

              let speaker =
                  JobVisit.speaker world [ taken true; walkIn 1 ] []
                  |> Option.map (fun speaker -> world.Characters[speaker.Person])

              let tellers who =
                  let asked: Truths.Asked =
                      { Truth = "The owls are a map."
                        People = who |> List.map person }

                  speaker
                  |> Option.bind (fun speaker -> Truths.whoStillTells [ speaker ] asked)
                  |> Option.map (fun asked -> asked.People |> List.map (_.Id >> Id.character))

              Expect.equal (speaker |> Option.map _.Name) (Some "Orra") "Orra steps in"
              Expect.equal (tellers [ "pell" ]) None "Pell was asked: nobody tells it on her page"
              Expect.equal (tellers [ "pell"; "orra" ]) (Some [ "orra" ]) "she was asked too"

              let asked: Truths.Asked =
                  { Truth = "The owls are a map."
                    People = [ person "pell"; person "orra" ] }

              Expect.equal
                  (Truths.whoStillTells [ person "pell" ] asked |> Option.map (fun asked -> asked.People.Length))
                  (Some 1)
                  "off her page: those the dice left able to answer"
          }

          test "a spot that a page made at the place is the place, with its people and without the one who asked" {
              let shelf = LocationId "the-shelf"

              let moved who =
                  [ LocationCreated
                        { somewhere with
                            Id = shelf
                            Name = "The Shelf"
                            Exits = [] }
                    PartyMoved(shelf, opened.Party) ]
                  @ (who |> List.map (fun who -> CharacterMoved(CharacterId who, shelf)))

              let at who = [ taken true; walkIn 1; page 2 (moved who) ]
              Expect.equal (heldOn (at [ "orra" ])) [ CharacterId "orra" ] "with her"
              Expect.equal (rolledOn (at [ "orra" ]) 1 look) [ $"Still in plain view: {shown}" ] "it is in sight there"
              Expect.isTrue (World.isCalm (Evolve.ofPages (at [ "orra" ]))) "no clock moves"
              Expect.isEmpty (heldOn (at [])) "alone they are elsewhere"

              let leading =
                  at []
                  @ [ page
                          3
                          [ ExitAdded(
                                kiln,
                                { To = shelf
                                  Label = "the shelf"
                                  Tags = Set.empty }
                            ) ] ]

              Expect.equal
                  (heldOn leading)
                  [ CharacterId "orra" ]
                  "a spot that leads off it, though she was left behind"

              Expect.isEmpty (heldOn (at [ "orra"; "wend" ])) "with the one who asked they are not at work"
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
              let stopped = arrived @ [ page 2 [ GoalRefused(HookKey "h1") ] ]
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
                  Expect.isFalse (refused stopped op) $"later: %A{op}"

              Expect.isFalse (refused arrived (made "Clay Cup")) "a cup is no stamp"
              Expect.isFalse (refused arrived (TransferItem(stamp.Id, Destination "pell"))) "among themselves"
          }

          test "an open job pays nothing, though the answer never asks to end it" {
              // The run of 25 Dec: "success" as the job's note, and its pay to each hero in plain coin.
              let pages =
                  [ taken true
                    walkIn 1
                    page 2 [ GoalRefused(HookKey "h1"); QuestNoted(quest, "The pay is 10 gold for the whole party.") ] ]

              let world = Evolve.ofPages pages

              let refusedOf ops =
                  let paid = Rulings.applyPaying (context pages) world world [] ops
                  paid.Rejected @ paid.XpDropped |> List.map _.Op

              let gold amount = ChangeGold(miraId, amount)
              let success = UpdateQuest(quest, "success")
              let award = AwardXp("done", XpAward.Moderate)
              Expect.equal (refusedOf [ success; gold 10; award ]) [ gold 10; award ] "its pay, and the XP for it"
              Expect.isEmpty (refusedOf [ gold 7 ]) "another sum"
              Expect.isEmpty (refusedOf [ CompleteQuest(quest, "done"); gold 10 ]) "the pay with the ending"
          }

          test "what is in view is told when they walk in, once, and again when a look fails" {
              let atHome = [ taken true ]
              let world = Evolve.ofPages atHome
              let inside = Evolve.fold world [ PartyMoved(kiln, world.Party) ]

              Expect.equal
                  (JobVisit.told world atHome inside [] |> List.map _.Says)
                  [ $"In plain view there: {shown}" ]
                  "on the way in"

              let arrived = atHome @ [ walkIn 1 ]
              Expect.isEmpty (rolledOn arrived 20 look) "a good look is the storyteller's"
              Expect.equal (rolledOn arrived 1 look) [ $"Still in plain view: {shown}" ] "a bad one hides nothing"
              Expect.isEmpty (rolledOn arrived 1 talk) "no look"
          }

          test "what is not in view takes a good look, and then no bad one hides it" {
              let atHome = [ taken false ]
              let world = Evolve.ofPages atHome
              let inside = Evolve.fold world [ PartyMoved(kiln, world.Party) ]
              Expect.isEmpty (JobVisit.told world atHome inside [] |> List.map _.Says) "nothing on the way in"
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
              Expect.stringEnds page.Narration shown "the storyteller left it out, so code adds it"
          }

          test "a sight told in the storyteller's own words is not told again" {
              let told: JobVisit.Told =
                  { Shown = shown
                    Says = shown
                    IsNew = true }

              let own = "Nine owls of clay stood along the shelf, and every one had a single eye."
              Expect.isEmpty (JobVisit.leftOut own [ told ]) "it is there"
              Expect.equal (JobVisit.leftOut "The kiln was cold." [ told ]) [ shown ] "it is not"
              Expect.isEmpty (JobVisit.leftOut "The kiln was cold." [ { told with IsNew = false } ]) "an old one"
          }

          testTask "a whole page: a later try for the goal is stopped once, and the repair is hers to answer" {
              let pages = [ taken true; walkIn 1; page 2 [] ]

              let ending (resolution: Resolution) =
                  { resolution with
                      Ops = [ CompleteQuest(quest, "done") ] }

              let! (played: Page), _, (resolving: string list), _ = play pages talk ending
              Expect.hasLength resolving 2 "the answer and the repair"
              Expect.isFalse (resolving.Head.Contains "IN THE WAY") "not before the try"
              Expect.stringContains resolving[1] "IN THE WAY: Orra [orra]" "in the repair"
              Expect.stringContains played.Beat "Orra stands in the party's way" "she had no words, so code says so"
              Expect.contains played.Events (GoalRefused(HookKey "h1")) "kept"
              let! (next: Page), _, _, _ = play (pages @ [ { played with Number = 3 } ]) talk ending
              Expect.isTrue (next.Events |> List.exists _.IsQuestEnded) "the next try goes through"
              // The run of 25 Dec: the first answer had more ops than the repair, so it was kept, and it paid.
              let paying (resolution: Resolution) =
                  { ending resolution with
                      Ops = [ CompleteQuest(quest, "done"); ChangeGold(miraId, 10); AwardXp("done", XpAward.Moderate) ] }

              let stub = ReplyTests.resolutionWith None

              let! (unpaid: Page), _, _, _ =
                  ReplyTests.playRepaired
                      (new Cassette.Handler(Cassette.Replay "no-such-folder"))
                      pages
                      talk
                      (paying stub)
                      { stub with
                          Beat = "Orra shuts the cupboard."
                          Ops = [ ChangeGold(miraId, 10) ] }
                      "Mira looks round the kiln."

              Expect.stringContains unpaid.Beat "Orra shuts the cupboard." "the repair is the page"
              Expect.isFalse (unpaid.Events |> List.exists _.IsGoldChanged) "no gold for a goal not met"
              Expect.isFalse (unpaid.Events |> List.exists _.IsXpGained) "and no XP"
          }

          testTask "a whole page: the repair she steps into asks nobody else for an earned truth (#523)" {
              let truth = "The ferryman sank his own boat to hide the stolen bell."

              let earned =
                  NotebookUpdated
                      { DmNotebook.Empty with
                          Secrets =
                              [ { Truth = truth
                                  Clues = []
                                  EarnedOn = Some 1
                                  ToldOn = None } ] }

              let play kind =
                  task {
                      let! (_: Page), _, (resolving: string list), _ =
                          ReplyTests.playWith
                              (new ReplyTests.Spoken("YES", "ask one of these people for this truth?"))
                              [ taken true; walkIn 1; page 2 [ earned ] ]
                              { talk with Kind = kind }
                              { ReplyTests.resolutionWith None with
                                  Ops = [ CompleteQuest(quest, "done") ] }
                              "Mira looks round the kiln."

                      Expect.hasLength resolving 2 "the answer and the repair"
                      Expect.stringContains resolving[0] $"THE PARTY ASKS FOR THIS NOW: {truth}" "in the first request"
                      Expect.isFalse (resolving[0].Contains "IN THE WAY") "nobody steps in yet"
                      Expect.stringContains resolving[1] "IN THE WAY: Orra [orra]" "in the repair"
                      return resolving[1]
                  }

              let! (pells: string) = play (Contest(SkillCheck Insight, CharacterId "pell", SkillCheck Deception))
              Expect.isFalse (pells.Contains "THE PARTY ASKS FOR THIS NOW") "put to Pell, who may not answer: it waits"
              let! (both: string) = play (Check("they know", SkillCheck Insight, Medium, Normal, None))
              Expect.stringContains both "so Orra [orra], whomever" "put to them both: she alone tells it"
          }

          testTask "a whole page: the repair she steps into tells nobody else that they were won over (#444)" {
              let press who =
                  task {
                      let! (played: Page), _, (resolving: string list), _ =
                          ReplyTests.playWith
                              (new Cassette.Handler(Cassette.Replay "no-such-folder"))
                              [ taken true; walkIn 1; page 2 [] ]
                              // A won check brings her in before the first answer; a won contest does not.
                              { talk with
                                  Kind = Contest(SkillCheck Persuasion, CharacterId who, AbilityCheck Strength) }
                              { ReplyTests.resolutionWith None with
                                  Ops = [ CompleteQuest(quest, "done") ] }
                              "Mira looks round the kiln."

                      Expect.isTrue
                          (played.Rolls
                           |> List.exists (function
                               | Contested(_, _, _, _, actorWins) -> actorWins
                               | _ -> false))
                          "won, with the story's own dice"

                      Expect.hasLength resolving 2 "the answer and the repair"
                      Expect.stringContains resolving[0] "WON OVER ON THIS PAGE" "in the first request"
                      Expect.stringContains resolving[1] "IN THE WAY: Orra [orra]" "she steps in"
                      return resolving[1]
                  }

              let! (pells: string) = press "pell"
              Expect.isFalse (pells.Contains "WON OVER ON THIS PAGE") "Pell may not answer now"
              let! (orras: string) = press "orra"
              Expect.stringContains orras "WON OVER ON THIS PAGE:\n- Orra [orra]" "she was won over herself"
          }

          testTask "a whole page: a won roll brings her in before anything is told, and she says why" {
              let pages = [ taken true; walkIn 1; page 2 []; page 3 [] ]

              let! (played: Page), _, (resolving: string list), _ =
                  ReplyTests.playWith
                      (new Cassette.Handler(Cassette.Replay "no-such-folder"))
                      pages
                      { plead with
                          Kind = Check("it is hers", SkillCheck Persuasion, Easy, Advantage, None) }
                      (ReplyTests.resolutionWith None)
                      "Mira looks round the kiln."

              let won =
                  played.Rolls
                  |> List.exists (function
                      | Checked(_, _, _, _, success) -> success
                      | _ -> false)

              Expect.isTrue won "won, with the story's own dice"
              Expect.stringContains resolving.Head "a part of what is so" "in the first request"
              Expect.contains played.Events (GoalRefused(HookKey "h1")) "and that was the last"
          } ]
