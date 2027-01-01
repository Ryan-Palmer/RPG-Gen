/// Whole pages at the place of a job (#334, docs/design/jobs-in-play.md section 3a): somebody there stands in the way, and no
/// failed look hides what is plain to see. The calls are stubbed.
module RPGGen.Engine.Tests.JobPageTests

open System.Net.Http
open System.Threading.Tasks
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
              Done = "the party has brought Wend the owl stamp"
              Wants =
                [ CharacterId "orra", "To keep the stamp on her own shelf."; CharacterId "pell", "To see it gone." ]
              Really = "The owls are a map."
              Against = CharacterId "orra"
              Stood = false
              Doubted = false
              Told = true
              Carried = None
              Fetch = Some JustBring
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

let private wayBack =
    ExitAdded(
        kiln,
        { To = town
          Label = "the way back"
          Tags = Set.empty }
    )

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

/// Says a word, for certain, to a question that holds these words; every other question gets no odds.
type private Judge(answers: (string * string) list) =
    inherit HttpMessageHandler()

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            match answers |> List.tryFind (fst >> body.Contains) with
            | Some(_, word) ->
                let token =
                    $"""{{"token":"{word}","logprob":0.0,"top_logprobs":[{{"token":"{word}","logprob":0.0}}]}}"""

                let reply =
                    $"""{{"choices":[{{"index":0,"message":{{"role":"assistant","content":"{word}"}},"logprobs":{{"content":[{token}]}}}}]}}"""

                return new HttpResponseMessage(System.Net.HttpStatusCode.OK, Content = new StringContent(reply))
            | None ->
                return
                    new HttpResponseMessage(System.Net.HttpStatusCode.NotFound, Content = new StringContent "no odds")
        }

/// Is a job really done?
type private JobJudge(word: string) =
    inherit Judge([ "The job is done when this is so:", word ])

let private playJudged word pages (first: Resolution) (repair: Resolution) =
    ReplyTests.playRepaired (new JobJudge(word)) pages talk first repair "Mira is back in town."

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
                Held = JobVisit.held world pages
                Jobs = JobPayment.terms pages }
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
        [ test "whoever was beaten there, or is held, stands in nobody's way (#582)" {
              let orra = CharacterId "orra"
              let after events = heldOn [ taken true; walkIn 1; page 2 events ]
              Expect.equal (after []) [ orra ] "she stands there"
              Expect.isEmpty (after [ FoesPaid [ orra ] ]) "beaten, and gave up"
              Expect.equal (after [ FoesPaid [ orra ]; AttitudeChanged(orra, Hostile) ]) [ orra ] "up in arms again"
              Expect.isEmpty (after [ ConditionAdded(orra, Restrained, None) ]) "held"
          }

          test "whoever is against the goal has the first page that begins there, and no other" {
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

          testTask "a page does not lead the party off the place that they are still heading for (334-stories-smoke-3)" {
              let made: NewLocation =
                  { Name = "The Clay Ledge"
                    Description = "A shelf of clay."
                    Visual = "a clay shelf above a kiln"
                    ConnectTo = Some(Place "here")
                    WayThere = "a step up"
                    WayBack = "a step down"
                    PartyEntersNow = true }

              let arrived = [ taken true; walkIn 1 ]

              let endOf pages input =
                  task {
                      let entering =
                          { ReplyTests.resolutionWith None with
                              Ops = [ CreateLocation made ] }

                      let! (page: Page), _, _, _ =
                          ReplyTests.playOn
                              input
                              (new Cassette.Handler(Cassette.Replay "no-such-folder"))
                              pages
                              talk
                              entering
                              entering
                              "Mira looks round."

                      let world = Evolve.ofPages (pages @ [ page ])
                      let isThere = world.Locations.ContainsKey(LocationId "the-clay-ledge")
                      Expect.isTrue isThere "the place is made all the same"
                      return Id.location world.PartyLocation, page.Timings.TryFind "jobstayed"
                  }

              let! onTheWay = endOf arrived "Mira and Bram climb on toward the kiln to find Orra."
              Expect.equal onTheWay ("the-kiln", Some 1.0) "unasked: they stay with its people"
              let! toHer = endOf arrived "They walk on to find the potter."
              Expect.equal toHer ("the-kiln", Some 1.0) "one of its people, by what she is"

              let ofHers = { made with Name = "The Potter's Yard" }
              let toYard = [ CreateLocation ofHers ]
              let world = Evolve.ofPages arrived
              let _, held = JobVisit.stay world arrived "They walk on to find the potter." toYard
              Expect.equal held 1 "her word does not name the yard"
              let _, held = JobVisit.stay world arrived "They walk on to the potter's yard." toYard
              Expect.equal held 0 "the yard's own word does"

              for input in
                  [ "We climb down to the ledge."
                    "We pass the kiln and climb down to the ledge."
                    "We go on into the dark."
                    "We leave the kiln and walk on." ] do
                  let! place, _ = endOf arrived input
                  Expect.equal place "the-clay-ledge" $"the player's own move: {input}"

              let! place, _ = endOf (arrived @ [ page 2 [] ]) "Mira looks for the potter."
              Expect.equal place "the-clay-ledge" "only on the first page there"
              let! place, _ = endOf [ taken true ] "Mira climbs on toward the kiln."
              Expect.equal place "the-clay-ledge" "nor anywhere else"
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
              let sum = SideQuests.gold (Evolve.ofPages [ taken true ]) Small

              let pages =
                  [ taken true
                    walkIn 1
                    page
                        2
                        [ GoalRefused(HookKey "h1")
                          QuestNoted(quest, $"The pay is {sum} gold for the whole party, when it is done.") ] ]

              let world = Evolve.ofPages pages

              let refusedOf ops =
                  let paid = Rulings.applyPaying (context pages) world world [] ops
                  paid.Rejected @ paid.XpDropped |> List.map _.Op

              let gold amount = ChangeGold(miraId, amount)
              let success = UpdateQuest(quest, "success")
              let award = AwardXp("done", XpAward.Moderate)
              Expect.equal (refusedOf [ success; gold sum; award ]) [ gold sum; award ] "its pay, and the XP for it"
              Expect.isEmpty (refusedOf [ gold 7 ]) "another sum"
              Expect.isEmpty (refusedOf [ CompleteQuest(quest, "done"); gold sum ]) "the pay with the ending"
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
                  OutcomePrompts.note world world (Mechanics.run (Rng.fixedRolls [ face ]) world [ look ]) arrived ""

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

          testTask "a whole page: they walk in, and the players meet whoever is there (334-stories-fourth)" {
              // As a deal makes them: no page has named them yet.
              let start = taken true

              let isPart =
                  function
                  | LocationCreated _
                  | HooksSeeded _
                  | HookTaken _
                  | QuestStarted _ -> true
                  | CharacterCreated person -> person.Location = kiln
                  | _ -> false

              let own, dealt = start.Events |> List.partition (isPart >> not)

              let hiddenStart =
                  { start with
                      Events = own |> List.filter (_.IsExitAdded >> not)
                      Arced = Some(dealt @ (own |> List.filter _.IsExitAdded))
                      Narration = "Wend waves." }

              let walking narration =
                  ReplyTests.playWith
                      (new Cassette.Handler(Cassette.Replay "no-such-folder"))
                      [ hiddenStart ]
                      talk
                      { ReplyTests.resolutionWith None with
                          Ops = [ MoveParty kiln ] }
                      narration

              let! (page: Page), _, _, (narrating: string list) = walking "The kiln was cold, and nothing moved."

              for name in [ "Orra"; "Pell" ] do
                  Expect.stringContains page.Beat name "in the beat"
                  Expect.isTrue (narrating |> List.exists _.Contains(name)) "told to the storyteller"

                  Expect.stringContains
                      page.Narration
                      $"{name} is there, a potter."
                      "who left them out, so code adds them"

              let! (own: Page), _, _, _ = walking "Orra and Pell looked up from the kiln."
              Expect.isFalse (own.Narration.Contains "is there, a potter") "named already"

              let! (next: Page), _, (resolving: string list), _ =
                  ReplyTests.playWith
                      (new Cassette.Handler(Cassette.Replay "no-such-folder"))
                      [ hiddenStart; { page with Number = 1 } ]
                      talk
                      (ReplyTests.resolutionWith None)
                      "Mira looks round the kiln."

              Expect.stringContains resolving.Head "IN THE WAY: Orra [orra]" "so she can answer on the next page"
              Expect.isFalse (next.Narration.Contains "is there, a potter") "met once"
          }

          testTask "a whole page: a stop on the way back leaves the party where it is (334-stories-fifth)" {
              let start = taken true

              let start =
                  { start with
                      Events = start.Events @ [ wayBack ] }

              let pages = [ start; walkIn 1; page 2 [] ]
              let stub = ReplyTests.resolutionWith None

              let leaving ops =
                  { stub with
                      Ops = ops @ [ MoveParty town ] }

              let place (played: Page) = (Evolve.ofPages (pages @ [ played ])).PartyLocation

              let playing first repair =
                  ReplyTests.playRepaired
                      (new Cassette.Handler(Cassette.Replay "no-such-folder"))
                      pages
                      talk
                      first
                      repair
                      "Mira turned for home."

              let! (stopped: Page), _, _, _ = playing (leaving [ CompleteQuest(quest, "done") ]) (leaving [])
              Expect.contains stopped.Events (GoalRefused(HookKey "h1")) "stopped"
              Expect.equal (place stopped) kiln "she stands in front of them there"

              for told in [ stopped.Beat; stopped.Summary ] do
                  Expect.stringContains told "They do not get to" "the page is told so (#552)"
                  Expect.stringContains told "Orra stops them." "and by whom"

              let! (free: Page), _, _, _ = playing (leaving []) (leaving [])
              Expect.equal (place free) town "nobody stops a party that only leaves"
              Expect.isFalse (free.Beat.Contains "They do not get to") "and nothing is said"

              // The map's button says where they go, and code would make the move.
              let! (pressed: Page), _, _, _ =
                  ReplyTests.playSent
                      { Shared.PlayerTurn.first "Mira goes back to town." with
                          Toward = Some town }
                      (new Cassette.Handler(Cassette.Replay "no-such-folder"))
                      pages
                      talk
                      { stub with
                          Ops = [ CompleteQuest(quest, "done") ] }
                      stub
                      "Mira turned for home."

              Expect.contains pressed.Events (GoalRefused(HookKey "h1")) "stopped"
              Expect.equal (place pressed) kiln "the button does not take them either"
              Expect.isFalse (pressed.Beat.Contains "The party comes to") "nor do the page's words"

              let! (next: Page), _, _, _ =
                  ReplyTests.playWith
                      (new Cassette.Handler(Cassette.Replay "no-such-folder"))
                      (pages @ [ { stopped with Number = 3 } ])
                      talk
                      (leaving [])
                      "Mira turned for home."

              Expect.equal
                  (Evolve.ofPages (pages @ [ { stopped with Number = 3 }; { next with Number = 4 } ])).PartyLocation
                  town
                  "she does it once"
          }

          testTask "a whole page: a stop names no place that the players do not know (#552)" {
              let start = taken true
              let vault = LocationId "the-drowned-vault"

              let start =
                  { start with
                      Events =
                          start.Events
                          @ [ wayBack
                              LocationCreated
                                  { somewhere with
                                      Id = vault
                                      Name = "The Drowned Vault"
                                      Exits = [] }
                              ExitAdded(
                                  kiln,
                                  { To = vault
                                    Label = "a door behind the shelf"
                                    Tags = Set.ofList [ "hidden" ] }
                              ) ] }

              let pages = [ start; walkIn 1; page 2 [] ]

              for op in [ MoveParty vault; MoveCharacter(miraId, Place "up-the-hill-path") ] do
                  let answer =
                      { ReplyTests.resolutionWith None with
                          Ops = [ CompleteQuest(quest, "done"); op ] }

                  let! (stopped: Page), _, _, _ =
                      ReplyTests.playRepaired
                          (new Cassette.Handler(Cassette.Replay "no-such-folder"))
                          pages
                          talk
                          answer
                          answer
                          "Mira turned away."

                  Expect.contains stopped.Events (GoalRefused(HookKey "h1")) "stopped"

                  for told in [ stopped.Beat; stopped.Summary ] do
                      Expect.isFalse (told.Contains "Drowned Vault") $"a place they do not know: {told}"
                      Expect.isFalse (told.Contains "up-the-hill-path") $"an id: {told}"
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
              let stub = ReplyTests.resolutionWith None

              let! (next: Page), _, _, _ =
                  playJudged "YES" (pages @ [ { played with Number = 3 } ]) (ending stub) (ending stub)

              Expect.isTrue
                  (next.Events |> List.exists _.IsQuestNoted)
                  "the next try is not stopped: it only has to be brought to Wend"
              // The run of 25 Dec: the first answer had more ops than the repair, so it was kept, and it paid.
              let paying (resolution: Resolution) =
                  { ending resolution with
                      Ops = [ CompleteQuest(quest, "done"); ChangeGold(miraId, 10); AwardXp("done", XpAward.Moderate) ] }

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

          testTask "a whole page: the party has been there, and only a story that shows the job done ends it" {
              let back = page 3 [ PartyMoved(town, opened.Party) ]
              let pages = [ taken true; walkIn 1; page 2 [ GoalRefused(HookKey "h1") ]; back ]
              let stub = ReplyTests.resolutionWith None

              let believed =
                  { stub with
                      Beat = "Wend takes the stamp and pays."
                      Ops =
                          [ UpdateQuest(quest, "well")
                            CompleteQuest(quest, "done")
                            AwardXp("done", XpAward.Moderate) ] }

              let doubted =
                  { stub with
                      Beat = "Wend asks to see it." }

              let! (refused: Page), _, (resolving: string list), _ = playJudged "NO" pages believed doubted
              let missing = "It is not plain that the party has brought Wend the owl stamp."
              Expect.stringContains refused.Beat "Wend asks to see it." "written anew"
              Expect.stringContains refused.Beat missing "code says what is missing"
              Expect.stringContains refused.Narration missing "on the page too"
              Expect.isFalse (refused.Events |> List.exists _.IsQuestEnded) "open"
              Expect.isFalse (refused.Events |> List.exists _.IsXpGained) "no XP"
              Expect.contains refused.Events (JobDoubted(HookKey "h1")) "doubted once"
              Expect.stringContains resolving[1] "it is not plain that the party has brought" "told why"

              for word in [ "YES"; "MAYBE" ] do
                  let! (honest: Page), _, _, _ = playJudged word pages believed doubted
                  Expect.isTrue (honest.Events |> List.exists _.IsQuestEnded) $"{word}: only a clear no keeps it open"

              // Nobody is stuck: once they have been there, a second report is accepted whatever the question would say.
              let! (again: Page), _, _, _ = playJudged "NO" (pages @ [ { refused with Number = 4 } ]) believed doubted

              Expect.isTrue (again.Events |> List.exists _.IsQuestEnded) "the second report"

              let! (unseen: Page), _, _, _ =
                  playJudged "NO" [ taken true; page 1 [ JobDoubted(HookKey "h1") ] ] believed doubted

              Expect.isFalse (unseen.Events |> List.exists _.IsQuestEnded) "but not from those who never went"
          }

          testTask "a whole page: code pays the job it ends, once, and shares the sum" {
              let back = page 3 [ PartyMoved(town, opened.Party) ]
              let pages = [ taken true; walkIn 1; page 2 [ GoalRefused(HookKey "h1") ]; back ]
              let before = Evolve.ofPages pages
              let sum = SideQuests.gold before Small

              let paying =
                  { ReplyTests.resolutionWith None with
                      Ops = CompleteQuest(quest, "done") :: (before.Party |> List.map (fun who -> ChangeGold(who, sum))) }

              let! (page: Page), _, _, _ = playJudged "YES" pages paying paying

              let gained =
                  page.Events
                  |> List.sumBy (function
                      | GoldChanged(_, gold) -> gold
                      | _ -> 0)

              Expect.equal gained sum "one sum for them all"
              Expect.isEmpty (JobPayment.after (pages @ [ page ])) "and code owes nothing more"
          }

          testTask "a whole page: what is to be brought to Wend ends only in front of them (334-stories-second)" {
              let there = [ taken true; walkIn 1; page 2 [ GoalRefused(HookKey "h1") ] ]
              let stub = ReplyTests.resolutionWith None

              let ending =
                  { stub with
                      Ops = [ TransferItem(stamp.Id, Destination "mira"); CompleteQuest(quest, "success") ] }

              let! (won: Page), _, (resolving: string list), _ = playJudged "YES" there ending ending
              Expect.hasLength resolving 1 "nothing to repair"
              Expect.isFalse (won.Events |> List.exists _.IsQuestEnded) "Wend is in town"
              Expect.isFalse (won.Events |> List.exists _.IsXpGained) "no XP yet"
              Expect.contains won.Events (QuestNoted(quest, "It still has to be brought to Wend.")) "the journal"
              Expect.isEmpty (JobPayment.after (there @ [ won ])) "and nothing is owed yet"

              let! (again: Page), _, _, _ = playJudged "YES" (there @ [ { won with Number = 3 } ]) ending ending
              Expect.isFalse (again.Events |> List.exists _.IsQuestNoted) "told once"

              let ends pages ops =
                  JobEnd.inFront (Evolve.ofPages pages) Set.empty Set.empty ops |> List.exists _.IsCompleteQuest

              let ending = CompleteQuest(quest, "done")
              Expect.isFalse (ends there [ ending ]) "away"
              Expect.isTrue (ends there [ ending; MoveParty town ]) "the answer takes them to Wend"
              Expect.isTrue (ends [ taken true ] [ ending ]) "Wend is here"

              let dead = there @ [ page 3 [ LifeChanged(CharacterId "wend", Dead) ] ]

              Expect.isTrue (ends dead [ ending ]) "nobody waits for the dead"
          }

          test "a copy of the job's thing is the thing (334-stories-second)" {
              let pages = [ taken true; walkIn 1; page 2 [ GoalRefused(HookKey "h1") ] ]
              let world = Evolve.ofPages pages

              let made name target =
                  CreateItem
                      { Name = name
                        Description = "It is here."
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        Worth = Some 0
                        Destination = Destination target
                        Quantity = 1 }

              let itself = JobEnd.itself world Set.empty (fun _ -> true)
              let handedOver = TransferItem(stamp.Id, Destination "mira")
              Expect.equal (itself [ made "the owl stamp" "mira" ]) [ handedOver ] "by the job's name for it"
              Expect.equal (itself [ made "wooden owl stamp" "mira" ]) [ handedOver ] "by its own name, shorter"
              Expect.isEmpty (itself [ made "the owl stamp" "here" ]) "it is there already"

              Expect.equal
                  (itself [ made "the owl stamp" "here"; TransferItem(ItemId "the-owl-stamp", Destination "mira") ])
                  [ handedOver ]
                  "made and then taken"

              for other in [ "a crack"; "a wooden owl"; "a bronze stamp"; "a rope" ] do
                  Expect.equal (itself [ made other "mira" ]) [ made other "mira" ] $"{other}: another thing"

              let theirs =
                  match made "Marked Stamp" "mira" with
                  | CreateItem spec ->
                      CreateItem
                          { spec with
                              Description = "It has Wend's mark on it." }
                  | other -> other

              Expect.equal (itself [ theirs ]) [ handedOver ] "said to be Wend's"

              let onTheWay = Evolve.ofPages [ taken true ]

              Expect.equal
                  (JobEnd.itself onTheWay Set.empty (fun _ -> false) [ MoveParty kiln; made "the owl stamp" "here" ])
                  [ MoveParty kiln ]
                  "on the page that takes them there"

              let refusing = JobEnd.itself world Set.empty (fun _ -> false)
              let copy = [ made "the owl stamp" "mira" ]
              Expect.equal (refusing copy) copy "where the rules refuse it, the answer stands"
              let heldStill = JobEnd.itself world (Set.singleton quest) (fun _ -> false)
              Expect.equal (heldStill copy) [ handedOver ] "but somebody in the way stops it as they stop the thing"

              let inTown = Evolve.ofPages (pages @ [ page 3 [ PartyMoved(town, opened.Party) ] ])
              Expect.equal (JobEnd.itself inTown Set.empty (fun _ -> true) copy) copy "not in town"
              let has = Evolve.ofPages (pages @ [ page 3 [ ItemTransferred(stamp.Id, HeldBy miraId) ] ])
              Expect.equal (JobEnd.itself has Set.empty (fun _ -> true) copy) copy "nor once the party has it"
          }

          testTask "a copy that the storyteller made while the job was on offer counts, and none is made (same-goal.md)" {
              let stub = ReplyTests.resolutionWith None

              let copy name description holder =
                  ItemCreated
                      { stamp with
                          Id = ItemId "owl-stamp"
                          Name = name
                          Description = description
                          Holder = holder }

              /// Mira found it at the kiln, and stands before Wend with it.
              let brought made =
                  [ taken true
                    page 1 [ made ]
                    walkIn 2
                    page 3 [ GoalRefused(HookKey "h1") ]
                    page 4 [ ItemTransferred(ItemId "owl-stamp", HeldBy miraId); wayBack ]
                    page 5 [ PartyMoved(town, opened.Party) ] ]

              let found = copy "Owl Stamp" "A small stamp." (InLocation kiln)

              let playSaying (input: string) pages ops =
                  ReplyTests.playOn input (new JobJudge("NO")) pages talk { stub with Ops = ops } stub "They talk."

              let handing = [ TransferItem(ItemId "owl-stamp", Destination "wend"); CompleteQuest(quest, "done") ]

              let! (paid: Page), _, (resolving: string list), _ =
                  playSaying "We give Wend the owl stamp." (brought found) handing

              Expect.isTrue (paid.Events |> List.exists _.IsQuestEnded) "the job is done"
              Expect.isTrue (paid.Events |> List.exists _.IsGoldChanged) "and paid"
              Expect.isFalse (paid.Beat.Contains "not plain") "with no doubt"
              Expect.stringContains resolving[0] "A JOB IS DONE: Wend [wend]" "the writer knows"

              Expect.equal
                  (Evolve.ofPages (brought found @ [ paid ])).Items[stamp.Id].Holder
                  stamp.Holder
                  "Orra has hers"

              for made, what in
                  [ copy "Stamp" "A small stamp." (InLocation kiln), "a stamp, not said to be the owl's"
                    copy "Owl Stamp" "A forged copy." (InLocation kiln), "a false one"
                    copy "Bronze Owl Stamp" "It is heavy." (InLocation kiln), "another one"
                    copy "Owl Stamp" "A small stamp." (HeldBy miraId), "one made by a hero"
                    copy "Owl Stamp" "A small stamp." (InLocation town), "one that was never at the kiln"
                    copy "Owl Stamp" "A small stamp." (InContainer(ItemId "a-chest")), "one out of a chest" ] do
                  let! (page: Page), _, _, _ = playSaying "We give Wend the owl stamp." (brought made) handing
                  Expect.isFalse (page.Events |> List.exists _.IsQuestEnded) what

              let making target name =
                  [ CreateItem
                        { Name = name
                          Description = "A small stamp."
                          Category = ItemCategory.Treasure
                          SrdKey = None
                          Worth = Some 0
                          Destination = Destination target
                          Quantity = 1 } ]

              let offered = Evolve.ofPages [ taken true ]

              let offered =
                  { offered with
                      Hooks = offered.Hooks |> List.map (fun hook -> { hook with Taken = None }) }

              Expect.isEmpty (JobEnd.unmade offered (making "the-kiln" "Owl Stamp")) "it is there already"
              let elsewhere = making (Id.location town) "Owl Stamp"
              Expect.equal (JobEnd.unmade offered elsewhere) elsewhere "one in town is another's affair"
              let other = making "the-kiln" "Bronze Stamp"
              Expect.equal (JobEnd.unmade offered other) other "another thing"
          }

          testTask "a job that asks to be told ends when its asker is told, and finding out is a step (told-jobs.md)" {
              let stub = ReplyTests.resolutionWith None
              let note = "Wend has still to be told."

              let find: Hook =
                  let job = hook true

                  { job with
                      Goal = "Go to the kiln, find out who cracked the stamp, and come and tell Wend the name."
                      Place =
                          job.Place
                          |> Option.map (fun place ->
                              { place with
                                  Done = "the party has found out who cracked the stamp"
                                  Really = "Orra dropped it down the well, and the rope broke."
                                  Fetch = None
                                  Thing = None }) }

              let sent goal =
                  let opening = taken true

                  { opening with
                      Events =
                          opening.Events
                          |> List.map (function
                              | HooksSeeded(where, number, _) -> HooksSeeded(where, number, [ goal ])
                              | event -> event) }

              let atKiln goal = [ sent goal; walkIn 1; page 2 [ GoalRefused(HookKey "h1"); wayBack ] ]

              let playSaying (input: string) word pages ops =
                  ReplyTests.playOn input (new JobJudge(word)) pages talk { stub with Ops = ops } stub "They talk."

              let isEnded (page: Page) = page.Events |> List.exists _.IsQuestEnded
              let ending = [ CompleteQuest(quest, "Orra did it.") ]

              let! (found: Page), _, _, _ = playSaying "Mira asks Orra who cracked it." "YES" (atKiln find) ending
              Expect.isFalse (isEnded found) "Wend has not been told"
              Expect.contains found.Events (QuestNoted(quest, note)) "the journal"
              Expect.stringContains found.Summary note "and the page"
              Expect.isFalse (found.Events |> List.exists _.IsXpGained) "no XP yet"

              let back =
                  atKiln find
                  @ [ page 3 [ QuestNoted(quest, note) ]
                      { page 4 [ PartyMoved(town, opened.Party) ] with
                          Beat = "Wend looks up from the bench." } ]

              for input in
                  [ "Mira tells Wend that Orra did it."
                    "Mira reports to them that it was Orra." // Wend is in the scene, and nobody else is named
                    "Mira explains what came of it." ] do
                  let! (told: Page), _, _, _ = playSaying input "NO" back []
                  Expect.isTrue (isEnded told) $"{input}: told, though the answer forgets it"
                  Expect.isTrue (told.Events |> List.exists _.IsGoldChanged) $"{input}: paid"

              for input in
                  [ "Mira greets Wend."
                    "Mira asks Wend for a room."
                    "Mira does not tell Wend yet."
                    "Mira tells Wend the name if the pay is doubled."
                    "Mira refuses to tell Wend until he pays."
                    "Mira says she will tell Wend tomorrow."
                    "Mira says good morning to Wend."
                    "Mira asks Wend: who told you about the kiln?"
                    "Mira tells Bram that Orra did it." ] do
                  let withBram = back @ [ page 5 [ CharacterCreated(someone "bram" "Bram" town) ] ]

                  let! (open': Page), _, _, _ = playSaying input "NO" withBram []
                  Expect.isFalse (isEnded open') input

              let! (ended: Page), _, _, _ = playSaying "Mira greets Wend." "NO" back ending
              Expect.isTrue (isEnded ended) "the answer ends it: no question once it is found out"

              let away = atKiln find @ [ page 3 [ QuestNoted(quest, note) ] ]
              let! (again: Page), _, _, _ = playSaying "Mira looks at the owls." "NO" away ending
              Expect.isFalse (isEnded again) "still not told"
              Expect.isFalse (again.Summary.Contains note) "said once"
              Expect.isFalse (again.Summary.Contains "not plain") "and what is found out is not doubted again"

              // Evening 9, page 39: the page has them together, and the log does not.
              let told =
                  JobTelling.finish (Evolve.ofPages away) Set.empty "" "We go up and tell Wend." "Wend beams." ending

              Expect.equal (snd told) (Set.singleton quest) "the page has them"
              let dead = Evolve.ofPages (away @ [ page 4 [ LifeChanged(CharacterId "wend", Dead) ] ])
              Expect.equal (JobTelling.waiting dead Set.empty "" "" ending) ending "nobody waits for the dead"

              // Another job ends at its place as before, and the page says so.
              let other =
                  { find with
                      Goal = "Go to the kiln, and tell Orra that Wend wants it mended."
                      Place =
                          find.Place
                          |> Option.map (fun place ->
                              { place with
                                  Done = "the stamp is mended" }) }

              let! (mended: Page), _, _, _ = playSaying "Mira mends it." "YES" (atKiln other) ending
              Expect.isTrue (isEnded mended) "as before"
              Expect.stringContains mended.Summary "The job for Wend is done: the stamp is mended." "told on the page"
          }

          testTask "a whole page: what was asked for, shown or handed over, ends the job (334-stories-second)" {
              let stub = ReplyTests.resolutionWith None
              let atKiln = [ taken true; walkIn 1; page 2 [ GoalRefused(HookKey "h1") ] ]
              let has = atKiln @ [ page 3 [ ItemTransferred(stamp.Id, HeldBy miraId); wayBack ] ]
              let back = has @ [ page 4 [ PartyMoved(town, opened.Party) ] ]
              let sum = SideQuests.gold (Evolve.ofPages back) Small

              let playSaying (input: string) pages ops =
                  ReplyTests.playOn input (new JobJudge("NO")) pages talk { stub with Ops = ops } stub "They talk."

              let gained (page: Page) =
                  page.Events
                  |> List.sumBy (function
                      | GoldChanged(_, gold) -> gold
                      | _ -> 0)

              let! (shown: Page), _, (resolving: string list), _ = playSaying "Mira shows Wend the owl stamp." back []
              Expect.isTrue (shown.Events |> List.exists _.IsQuestEnded) "shown is enough"
              Expect.contains shown.Events (ItemTransferred(stamp.Id, HeldBy(CharacterId "wend"))) "Wend has it"
              Expect.equal (gained shown) sum "and pays, once"
              Expect.stringContains resolving[0] "A JOB IS DONE: Wend [wend]" "the writer knows"

              let! (handed: Page), _, _, _ =
                  playSaying "Mira nods." back [ TransferItem(stamp.Id, Destination "wend") ]

              Expect.isTrue (handed.Events |> List.exists _.IsQuestEnded) "the answer hands it over"

              let! (ended: Page), _, _, _ = playSaying "Mira greets Wend." back [ CompleteQuest(quest, "done") ]

              Expect.isFalse
                  (ended.Events |> List.exists _.IsQuestEnded)
                  "they may mean to keep it, so the question judges"

              let! (seen: Page), _, _, _ =
                  playSaying
                      "I put it on the bench. Here's your stamp."
                      (back
                       @ [ { page 5 [] with
                               Beat = "Wend looks up." } ])
                      []

              Expect.isTrue (seen.Events |> List.exists _.IsQuestEnded) "Wend is in the scene"

              let! (arrives: Page), _, _, _ =
                  playSaying "Mira takes the stamp back to Wend and gives it to them." has [ MoveParty town ]

              Expect.isTrue (arrives.Events |> List.exists _.IsQuestEnded) "on the page that takes them there"

              for input in
                  [ "Mira greets Wend."
                    "Mira does not show Wend the stamp."
                    "Mira hides the stamp and gives Wend a smile."
                    "Mira gives Bram the stamp."
                    "Mira gives Wend the stamp if the pay is doubled."
                    "Mira puts the stamp in her bag and greets Wend."
                    "Mira gives Wend an apple." ] do
                  let! (open': Page), _, (resolving: string list), _ = playSaying input back []
                  Expect.isFalse (open'.Events |> List.exists _.IsQuestEnded) input
                  Expect.isFalse (resolving[0].Contains "A JOB IS DONE") input

              let! (without: Page), _, _, _ =
                  playSaying
                      "Mira shows Wend the owl stamp."
                      (atKiln @ [ page 3 [ PartyMoved(town, opened.Party) ] ])
                      []

              Expect.isFalse (without.Events |> List.exists _.IsQuestEnded) "not what the party never got"
              let! (away: Page), _, _, _ = playSaying "Mira shows Pell the owl stamp." has []
              Expect.isFalse (away.Events |> List.exists _.IsQuestEnded) "nor away from Wend"

              // Everybody in a town is at one place.
              let pell = page 5 [ CharacterMoved(CharacterId "pell", town) ]
              let! (other: Page), _, _, _ = playSaying "Mira shows Pell the owl stamp." (back @ [ pell ]) []
              Expect.isFalse (other.Events |> List.exists _.IsQuestEnded) "nor shown to somebody else in town"

              let! (heads: Page), _, _, _ =
                  playSaying
                      "Mira runs back to town to look for work."
                      has
                      [ MoveParty town; CompleteQuest(quest, "success") ]

              Expect.isFalse (heads.Events |> List.exists _.IsQuestEnded) "on the way there nobody has shown it yet"
          }

          testTask "a whole page: a thing left in the pack is asked about when its job ends, and after (evening 3)" {
              let back =
                  [ taken true
                    walkIn 1
                    page 2 [ ItemTransferred(stamp.Id, HeldBy miraId); wayBack ]
                    page 3 [ PartyMoved(town, opened.Party) ] ]

              let over = back @ [ page 4 [ QuestEnded(quest, Completed "success") ] ]
              let stub = ReplyTests.resolutionWith None
              let wend, mira = HeldBy(CharacterId "wend"), HeldBy miraId
              let goods = "The heroes hold a thing that a quest asks for."

              let play pages (input: string) word ops =
                  task {
                      let judge = new Judge([ goods, word; "The job is done when this is so:", "YES" ])

                      let answer =
                          { stub with
                              Beat = "Wend nods."
                              Ops = ops }

                      let! (page: Page), _, _, _ = ReplyTests.playOn input judge pages talk answer stub "They talk."
                      return page, (Evolve.ofPages (pages @ [ page ])).Items[stamp.Id].Holder
                  }

              let ending = [ CompleteQuest(quest, "success") ]
              let! ended, holder = play back "Our pay, Wend, before it rains!" "HAND" ending
              Expect.isTrue (ended.Events |> List.exists _.IsQuestEnded) "done"
              Expect.equal holder wend "handed over as the job ends"
              Expect.stringContains ended.Beat "Mira hands" "the page is told"

              for word in [ "KEEP"; "MAYBE" ] do
                  let! ended, holder = play back "Let me take the stamp back to the kiln, Wend." word ending
                  Expect.isTrue (ended.Events |> List.exists _.IsQuestEnded) "done all the same"
                  Expect.equal holder mira $"{word}: it stays"

              let gives = "Mira gives Wend the owl stamp."
              let! _, holder = play over gives "HAND" ending
              Expect.equal holder wend "the job was over, and the answer ends it again"

              for what, input, word, ops in
                  [ "the answer says nothing of the job: Wend may have refused it", gives, "HAND", []
                    "the words keep it", "Mira shows Wend the owl stamp.", "KEEP", ending
                    "no thing named", "Mira greets Wend.", "HAND", ending
                    "a sum is named", "Mira gives Wend the owl stamp for two gold.", "HAND", ending
                    "coin moves", gives, "HAND", ChangeGold(miraId, -1) :: ending ] do
                  let! _, holder = play over input word ops
                  Expect.equal holder mira what

              let world = Evolve.ofPages over

              let letters =
                  { stamp with
                      Name = "a bundle of letters in his name"
                      Holder = mira }

              let world =
                  { world with
                      Items = world.Items.Add(stamp.Id, letters) }

              let isAsked input = (QuestTerms.leftOver world input ending).IsSome
              Expect.isTrue (isAsked "Mira gives him the letters.") "the letters are named"
              Expect.isFalse (isAsked "Mira shakes his hand.") "a small word of a name names nothing"

              let gone = over @ [ page 5 [ CharacterMoved(CharacterId "wend", kiln) ] ]
              let! _, holder = play gone gives "HAND" ending
              Expect.equal holder mira "Wend is not here"
              let failed = back @ [ page 4 [ QuestEnded(quest, Failed "no") ] ]
              let! _, holder = play failed gives "HAND" ending
              Expect.equal holder mira "a job that failed"
          }

          testTask "a whole page: back in town and handed over at once" {
              let stub = ReplyTests.resolutionWith None

              let has =
                  [ taken true
                    walkIn 1
                    page 2 [ GoalRefused(HookKey "h1") ]
                    page 3 [ ItemTransferred(stamp.Id, HeldBy miraId); wayBack ] ]

              let playSaying (input: string) beat ops =
                  ReplyTests.playOn
                      input
                      (new JobJudge("NO"))
                      has
                      talk
                      { stub with Beat = beat; Ops = ops }
                      { stub with Ops = [ MoveParty town ] }
                      "They talk."

              let ending = [ MoveParty town; CompleteQuest(quest, "done") ]

              for input, beat in
                  [ "They go back to town and hand over the stamp.", "Wend takes the stamp."
                    "They go back to town.", "Wend takes the stamp and turns it over."
                    "Back in town, Mira takes it out of her pack and gives it to Wend.", "Wend nods."
                    "Mira goes back and hands Wend the stamp without a word.", "Wend nods." ] do
                  let! (page: Page), _, _, _ = playSaying input beat ending
                  Expect.isTrue (page.Events |> List.exists _.IsQuestEnded) $"{input} {beat}"

              let! (page: Page), _, _, _ =
                  playSaying "They go back to town and hand over the stamp." "Wend looks up." [ MoveParty town ]

              Expect.isTrue (page.Events |> List.exists _.IsQuestEnded) "though the answer forgets the end"

              for beat in [ "They walk into town."; "Mira puts the stamp away and greets Wend." ] do
                  let! (page: Page), _, _, _ = playSaying "They go back to town." beat ending
                  Expect.isFalse (page.Events |> List.exists _.IsQuestEnded) beat
          }

          test "coin found where a job ends without its asker pays none of it" {
              let pages = [ taken true; walkIn 1; page 2 [ GoalRefused(HookKey "h1") ] ]
              let world = Evolve.ofPages pages

              let context =
                  { context pages with
                      Denials = Some(Denials.ofPage world []) }

              let _, events, _ = Decide.applyOps context world [ CompleteQuest(quest, "done"); ChangeGold(miraId, 1) ]
              Expect.isTrue (events |> List.exists _.IsQuestEnded) "ended"
              Expect.isFalse (events |> List.exists _.IsPromiseMade) "Wend was not there to pay"

              match JobPayment.after (pages @ [ page 3 events ]) with
              | [ PromiseMade owed ] -> Expect.equal owed.Amount (SideQuests.gold world Small) "and owes the sum"
              | other -> failtest $"%A{other}"
          }

          testTask "a whole page: a doubt on the page that brings them back counts" {
              let stub = ReplyTests.resolutionWith None
              let pages = [ taken true; walkIn 1; page 2 [ GoalRefused(HookKey "h1"); wayBack ] ]

              let ending =
                  { stub with
                      Ops = [ MoveParty town; CompleteQuest(quest, "done") ] }

              let home = { stub with Ops = [ MoveParty town ] }
              let! (first: Page), _, _, _ = playJudged "NO" pages ending home
              Expect.isFalse (first.Events |> List.exists _.IsQuestEnded) "doubted"
              Expect.contains first.Events (JobDoubted(HookKey "h1")) "in front of Wend"
              let! (second: Page), _, _, _ = playJudged "NO" (pages @ [ { first with Number = 3 } ]) ending home
              Expect.isTrue (second.Events |> List.exists _.IsQuestEnded) "so the next is accepted"
          }

          testTask "there is one of a job's thing (one-job-thing.md)" {
              let stub = ReplyTests.resolutionWith None

              let far =
                  ItemCreated
                      { stamp with
                          Id = ItemId "ore"
                          Name = "The Resonant Ore"
                          Holder = InLocation town }

              let atKiln =
                  [ taken true; walkIn 1; page 2 [ GoalRefused(HookKey "h1"); far; GoldChanged(miraId, 20) ] ]

              let world = Evolve.ofPages atKiln

              let made name =
                  CreateItem
                      { Name = name
                        Description = "It is here."
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        Worth = Some 40
                        Destination = Destination "here"
                        Quantity = 1 }

              let rolled isWon =
                  Checked(
                      miraId,
                      SkillCheck SleightOfHand,
                      15,
                      { Faces = [ 12 ]
                        Kept = 12
                        Modifier = 0
                        Total = 12
                        Advantage = Normal },
                      isWon
                  )

              let lift =
                  { look with
                      Intent = "quietly lift the owl stamp" }

              let input = "While they talk, Mira quietly lifts the owl stamp."
              let toMira item = TransferItem(ItemId item, Destination "mira")
              let recorded = JobEnd.recorded world Set.empty (fun _ -> true)
              let wrong = [ toMira "ore"; made "Champion Stamp"; toMira "ore" ]

              Expect.equal
                  (recorded [ lift ] [ rolled true ] input "They slip out." wrong)
                  [ toMira "stamp" ]
                  "won: hers, and no second"

              Expect.equal (recorded [ lift ] [ rolled false ] input "Orra turns." wrong) wrong "lost: as written"

              // Its own name hides the main word, and the job's words have it (evening 10).
              let round =
                  { world with
                      Items =
                          world.Items.Add(
                              stamp.Id,
                              { stamp with
                                  Name = "a big round stamp, fourteen years old" }
                          ) }

              Expect.equal
                  (JobEnd.recorded round Set.empty (fun _ -> true) [ lift ] [ rolled true ] input "They slip out." wrong)
                  [ toMira "stamp" ]
                  "a round one: no second either"

              Expect.equal
                  (recorded [ lift ] [ rolled true ] input "But Orra steps in: that one stays here." wrong)
                  wrong
                  "won, and stopped on the page all the same"

              Expect.equal
                  (recorded [ lift ] [ rolled true ] input "They slip out." [])
                  []
                  "the line alone, and an answer that moves nothing"

              for line in
                  [ "If Orra looks away, Mira lifts the owl stamp."
                    "Can Mira lift the owl stamp?"
                    "Mira will lift the owl stamp tomorrow."
                    "Mira does not lift the owl stamp."
                    "Mira lifts her lantern and looks at the owl stamp."
                    "Pell lifts the owl stamp." ] do
                  Expect.equal (recorded [ lift ] [ rolled true ] line "They wait." wrong) wrong line

              Expect.equal
                  (recorded [] [] "" "Mira snatches the owl stamp." [ made "Piece of the Stamp" ])
                  [ toMira "stamp"; made "Piece of the Stamp" ]
                  "a part is not the whole"

              // Evening 10, page 73, as a whole turn: somebody here has it, and the rules say what may leave their hands.
              let withOrra = atKiln @ [ page 3 [ ItemTransferred(stamp.Id, HeldBy(CharacterId "orra")) ] ]

              let easy =
                  { lift with
                      Kind = Check("they talk", SkillCheck SleightOfHand, Easy, Advantage, None) }

              let! (stolen: Page), _, _, _ =
                  ReplyTests.playOn
                      input
                      (new JobJudge("NO"))
                      withOrra
                      easy
                      { stub with Ops = wrong }
                      { stub with Ops = wrong }
                      "They slip out."

              let isWon =
                  stolen.Rolls
                  |> List.exists (function
                      | Checked(_, _, _, _, won) -> won
                      | _ -> false)

              Expect.isTrue isWon "a won roll"
              let after = Evolve.ofPages (withOrra @ [ { stolen with Number = 4 } ])
              Expect.equal after.Items[stamp.Id].Holder (HeldBy miraId) "hers"

              Expect.isFalse (stolen.Events |> List.exists _.IsItemCreated) "and there is one"

              Expect.equal
                  (recorded [] [] "" "Mira snatches the owl stamp." [ made "Stamp Box" ])
                  [ toMira "stamp"; made "Stamp Box" ]
                  "a box is another thing"

              // A part or a promise.
              let toPell = [ TransferItem(stamp.Id, Destination "pell") ]

              for input in [ "Mira promises Pell the stamp."; "Mira gives Pell five gold and a piece of the stamp." ] do
                  Expect.isEmpty (JobEnd.partly world input toPell) input

              for input in
                  [ "Mira gives Pell the stamp."
                    "Mira gives Pell the stamp, and promises to come back."
                    "Mira lifts the stamp and hands it to Pell, and promises more."
                    "Mira passes Pell the stamp and promises to be back."
                    "Mira gives Pell the stamp as promised."
                    "Mira, for her part, leaves the stamp with Pell."
                    "Mira hands Pell the stamp. A promise is a promise." ] do
                  Expect.equal (JobEnd.partly world input toPell) toPell input

              let toWend = [ TransferItem(stamp.Id, Destination "wend") ]
              Expect.equal (JobEnd.partly world "Mira promised Wend the stamp." toWend) toWend "the one who asked"

              // Evening 10, page 69.
              let! (paid: Page), _, _, _ =
                  ReplyTests.playOn
                      "Mira counts five gold into Pell's hand and promises her a slice of the stamp too."
                      (new JobJudge("NO"))
                      atKiln
                      talk
                      { stub with
                          Ops = ChangeGold(CharacterId "pell", 5) :: toPell }
                      stub
                      "They talk."

              Expect.isFalse (paid.Events |> List.exists _.IsItemTransferred) "the whole stays"
              Expect.contains paid.Events (GoldChanged(CharacterId "pell", 5)) "Pell has it"
              Expect.contains paid.Events (GoldChanged(miraId, -5)) "and Mira has it no more"

              // A hero who has not got it: nobody gets coin out of nothing.
              let! (poor: Page), _, _, _ =
                  ReplyTests.playOn
                      "Mira gives Pell five gold."
                      (new JobJudge("NO"))
                      (atKiln @ [ page 3 [ GoldChanged(miraId, -world.Characters[miraId].Purse) ] ])
                      talk
                      { stub with
                          Ops = [ ChangeGold(CharacterId "pell", 5) ] }
                      stub
                      "They talk."

              Expect.isFalse (poor.Events |> List.exists _.IsGoldChanged) "neither side"

              let pell = world.Characters[CharacterId "pell"]

              for input in
                  [ "Mira put five gold in Pell's hand yesterday."
                    "Mira offers Pell five gold."
                    "Mira gives Pell two gold."
                    "Mira gives Orra five gold."
                    "Mira counts five gold into Pell's hand, thinks better of it and sweeps it back."
                    "Orra pays Pell five gold."
                    "Mira watches as Orra pays Pell five gold."
                    "Mira does not give Pell five gold." ] do
                  Expect.isFalse (CoinKept.isPlainlyPaid mira pell 5 input) input
          }

          test "what the page says a member took is theirs (334-stories-second)" {
              let world = Evolve.ofPages [ taken true; walkIn 1; page 2 [ GoalRefused(HookKey "h1") ] ]

              let recorded rolls text = JobEnd.recorded world Set.empty (fun _ -> true) [] rolls "" text []

              let theirs = [ TransferItem(stamp.Id, Destination "mira") ]

              for text in
                  [ "Mira snatches the owl stamp from the shelf."
                    "Orra looks away. Mira runs, clutching the wooden stamp to her chest."
                    "Mira makes a lunge for the shelf. Her fingers close around the wooden stamp just as Orra turns." ] do
                  Expect.equal (recorded [] text) theirs text

              for text in
                  [ "Mira tries to snatch the owl stamp."
                    "Mira reaches to take the stamp, and Orra steps in."
                    "Orra takes the owl stamp from the shelf."
                    "Mira watches as Orra grabs the stamp."
                    "Mira takes a look at the kiln, and the stamp lies on its shelf."
                    "Mira does not take the stamp."
                    "Mira holds the lantern up to the stamp."
                    "Mira takes a good look at the stamp."
                    "Mira takes the lantern." ] do
                  Expect.isEmpty (recorded [] text) text

              let snatches = "Mira snatches the owl stamp from the shelf."

              let failed skill =
                  Checked(
                      miraId,
                      SkillCheck skill,
                      15,
                      { Faces = [ 3 ]
                        Kept = 3
                        Modifier = 0
                        Total = 3
                        Advantage = Normal },
                      false
                  )

              Expect.isEmpty (recorded [ failed SleightOfHand ] snatches) "her try failed"
              Expect.equal (recorded [ failed Perception ] snatches) theirs "a failed look is no failed take"

              let held = JobEnd.recorded world (Set.singleton quest) (fun _ -> true) [] [] "" snatches []
              Expect.isEmpty held "somebody stops it"

              Expect.isEmpty
                  (JobEnd.recorded world Set.empty (fun _ -> false) [] [] "" snatches [])
                  "the rules refuse it"

              let written = [ TransferItem(stamp.Id, Destination "bram") ]

              Expect.equal
                  (JobEnd.recorded world Set.empty (fun _ -> true) [] [] "" snatches written)
                  written
                  "the answer knows better"
          }

          testTask "a whole page: who has paid a job does not pay it again on the next" {
              let stub = ReplyTests.resolutionWith None

              let back =
                  [ taken true
                    walkIn 1
                    page 2 [ GoalRefused(HookKey "h1"); wayBack ]
                    page 3 [ ItemTransferred(stamp.Id, HeldBy miraId); PartyMoved(town, opened.Party) ] ]

              let sum = SideQuests.gold (Evolve.ofPages back) Small

              let playSaying (input: string) pages ops =
                  ReplyTests.playOn input (new JobJudge("NO")) pages talk { stub with Ops = ops } stub "They talk."

              let! (paid: Page), _, _, _ = playSaying "Mira gives Wend the owl stamp." back []
              let after = back @ [ { paid with Number = 4 } ]
              let world = Evolve.ofPages after

              Expect.isTrue
                  (world.Promises |> List.exists (fun promise -> promise.From = CharacterId "wend" && not promise.Open))
                  "Core knows who paid"

              Expect.isTrue (Promises.justPaid world (CharacterId "wend") sum None) "and how much"

              let coin (page: Page) =
                  page.Events
                  |> List.sumBy (function
                      | GoldChanged(_, gold) -> gold
                      | _ -> 0)

              let half = ChangeGold(miraId, sum / 2)

              let! (again: Page), _, _, _ =
                  playSaying "Mira thanks Wend." after [ half; ChangeGold(CharacterId "bram", sum - sum / 2) ]

              Expect.equal (coin again) 0 "the same coin again"

              let! (promised: Page), _, _, _ =
                  playSaying "Mira thanks Wend." after [ PromiseReward(CharacterId "wend", sum, None, "the stamp") ]

              Expect.isFalse (promised.Events |> List.exists _.IsPromiseMade) "nor promised again"
          }

          testTask "a whole page: a job that is over is paid once in the whole story, and no coin goes back (4p)" {
              let stub = ReplyTests.resolutionWith None
              let wend, bram = CharacterId "wend", CharacterId "bram"

              let paid =
                  [ taken true
                    walkIn 1
                    page 2 [ GoalRefused(HookKey "h1"); wayBack ]
                    page 3 [ ItemTransferred(stamp.Id, HeldBy miraId); PartyMoved(town, opened.Party) ] ]

              let sum = SideQuests.gold (Evolve.ofPages paid) Small

              let playSaying (input: string) pages first repair =
                  ReplyTests.playOn
                      input
                      (new JobJudge("NO"))
                      pages
                      talk
                      { stub with Ops = first }
                      { stub with Ops = repair }
                      "They talk."

              let! (ending: Page), _, _, _ = playSaying "Mira gives Wend the owl stamp." paid [] []
              // They walk away and come back, which clears the list of what was paid here.
              let later =
                  paid
                  @ [ { ending with Number = 4 }
                      page 5 [ PartyMoved(kiln, opened.Party) ]
                      page 6 [ PartyMoved(town, opened.Party) ] ]

              let coin (page: Page) =
                  Evolve.pageEvents page
                  |> List.sumBy (function
                      | GoldChanged(_, gold) -> gold
                      | _ -> 0)

              Expect.equal (coin ending) sum "paid"
              let given first second = [ ChangeGold(miraId, first); ChangeGold(bram, second) ]

              for ops in
                  [ given sum sum
                    given (sum / 2) (sum - sum / 2)
                    given 1 0 |> List.take 1
                    given -(sum / 2) -(sum - sum / 2) ] do
                  let! (page: Page), _, (resolving: string list), _ =
                      playSaying "Mira asks Wend for their pay." later ops ops

                  Expect.equal (coin page) 0 $"%A{ops}"
                  Expect.stringContains resolving[0] "A JOB IS OVER" "the writer knows it before"
                  Expect.stringContains resolving[0] "paid the whole of it" "and that it was paid"

              let! (promised: Page), _, _, _ =
                  let again = [ PromiseReward(wend, sum + 3, None, "the stamp") ]
                  playSaying "Mira asks Wend for their pay." later again again

              Expect.isFalse (promised.Events |> List.exists _.IsPromiseMade) "nor promised, whatever the sum"

              // The rules refused the coin, and the repair writes it with a minus.
              let! (turned: Page), _, _, _ = playSaying "Mira asks Wend for their pay." later (given 2 1) (given -2 -1)

              Expect.equal (coin turned) 0 "a refused coin is not taken instead"
              Expect.isTrue turned.Repaired "after a repair"
              Expect.isEmpty turned.Rejected "which holds no coin that the rules must refuse once more"

              // What is not the job's goes as before.
              let bread: NewItem =
                  { Name = "a loaf"
                    Description = "Bread."
                    Category = ItemCategory.Gear
                    SrdKey = None
                    Worth = None
                    Destination = Destination "mira"
                    Quantity = 1 }

              let whole = [ ChangeGold(miraId, -sum) ]

              let! (bought: Page), _, _, _ =
                  let ops = CreateItem bread :: whole
                  playSaying "Mira buys a loaf from Wend." later ops ops

              Expect.equal (coin bought) -sum "a price"

              let! (returned: Page), _, _, _ = playSaying "Mira gives Wend all the gold back." later whole whole
              Expect.equal (coin returned) -sum "the party's own wish"
              let! (drink: Page), _, _, _ = playSaying "Mira sits down with Wend." later (given -1 0) (given -1 0)
              Expect.equal (coin drink) -1 "a drink"

              let withPell = later @ [ page 7 [ CharacterMoved(CharacterId "pell", town) ] ]

              let! (gift: Page), _, _, _ =
                  playSaying "Mira asks Pell whether it was worth something to them." withPell (given 2 1) (given 2 1)

              Expect.equal (coin gift) 3 "coin from somebody else who is there"
          }

          testTask "a whole page: a job without pay is never spoken of as paid, and a coin of thanks is a gift (4t)" {
              let stub = ReplyTests.resolutionWith None

              let unpaid (page: Page) =
                  { page with
                      Events =
                          page.Events
                          |> List.map (function
                              | HooksSeeded(place, number, hooks) ->
                                  HooksSeeded(place, number, hooks |> List.map (fun hook -> { hook with Pay = Unpaid }))
                              | event -> event) }

              let back =
                  [ unpaid (taken true)
                    walkIn 1
                    page 2 [ GoalRefused(HookKey "h1"); wayBack ]
                    page 3 [ ItemTransferred(stamp.Id, HeldBy miraId); PartyMoved(town, opened.Party) ] ]

              let playSaying (input: string) pages ops =
                  ReplyTests.playOn
                      input
                      (new JobJudge("NO"))
                      pages
                      talk
                      { stub with Ops = ops }
                      { stub with Ops = [] }
                      "They talk."

              let coin (page: Page) =
                  Evolve.pageEvents page
                  |> List.sumBy (function
                      | GoldChanged(_, gold) -> gold
                      | _ -> 0)

              let! (ending: Page), _, _, _ = playSaying "Mira gives Wend the owl stamp." back [ ChangeGold(miraId, 2) ]

              Expect.equal (coin ending) 2 "a coin of thanks as the job ends"
              let later = back @ [ { ending with Number = 4 } ]

              for input, gold in [ "Mira asks Wend for their pay.", 1; "Mira buys Wend an ale.", -1 ] do
                  let! (page: Page), _, (resolving: string list), _ =
                      playSaying input later [ ChangeGold(miraId, gold) ]

                  Expect.equal (coin page) gold input
                  Expect.isEmpty page.Rejected "nothing is refused"
                  Expect.stringContains resolving[0] "A JOB IS OVER" "the writer knows that it is done"
                  Expect.stringContains resolving[0] "No pay was agreed" "and that there was no pay"
                  Expect.isFalse (resolving[0].Contains "paid already") "nobody has paid"
          }

          testTask "a whole page: a party that tells the asker no has ended the job, and gets nothing for it (4p)" {
              let stub = ReplyTests.resolutionWith None
              let bram = CharacterId "bram"
              let back = page 3 [ PartyMoved(town, opened.Party) ]
              let pages = [ taken true; walkIn 1; page 2 [ GoalRefused(HookKey "h1") ]; back ]

              let believed =
                  { stub with
                      Ops =
                          [ CompleteQuest(quest, "They decided against it.")
                            ChangeGold(miraId, 8)
                            ChangeGold(bram, 7) ] }

              let says word = new Judge([ "will not do the job?", word; "The job is done when this is so:", "MAYBE" ])

              let playSaying word (input: string) pages first repair =
                  ReplyTests.playOn input (says word) pages talk first repair "They talk."

              let ends (page: Page) =
                  page.Events
                  |> List.choose (function
                      | QuestEnded(_, status) -> Some status.IsCompleted
                      | _ -> None)

              let coin (page: Page) = page.Events |> List.filter _.IsGoldChanged

              let! (no: Page), _, (resolving: string list), _ =
                  playSaying "YES" "Mira tells Wend that they will not do it." pages believed believed

              Expect.equal (ends no) [ false ] "failed"
              Expect.isEmpty (coin no) "and nobody pays"
              Expect.isFalse (no.Events |> List.exists _.IsXpGained) "no XP"
              Expect.stringContains resolving[0] "THE PARTY SAYS NO" "the writer knows it before"
              let over = pages @ [ { no with Number = 4 } ]
              Expect.isEmpty (JobPayment.after over) "nothing is owed"

              let one =
                  { stub with
                      Ops = [ ChangeGold(miraId, 1) ] }

              let! (asked: Page), _, (resolving: string list), _ =
                  playSaying "NO" "Mira asks for a little something for their trouble." over one one

              Expect.isEmpty (coin asked) "not 1 gold either"
              Expect.stringContains resolving[0] "not even for their trouble" "told so"

              let withPell = over @ [ page 5 [ CharacterMoved(CharacterId "pell", town) ] ]
              let! (pleased: Page), _, _, _ = playSaying "NO" "Mira turns to Pell." withPell one one
              Expect.equal (coin pleased).Length 1 "the one they pleased may give something"

              for word in [ "NO"; "MAYBE" ] do
                  let! (open': Page), _, _, _ =
                      playSaying word "Mira is not sure about it, and tells Wend." pages stub stub

                  Expect.isEmpty (ends open') $"{word}: only a clear yes ends it"

              // Whoever asked has to hear it.
              let! (away: Page), _, _, _ =
                  playSaying "YES" "Mira says they will not bring Wend the stamp." (List.take 3 pages) stub stub

              Expect.isEmpty (ends away) "Wend is not here"
          }

          testTask "a whole page: words about a job's place are no visit to it (4p, trial-08)" {
              let stub = ReplyTests.resolutionWith None
              let going = { stub with Ops = [ MoveParty kiln ] }
              let pages = [ taken true ]

              let playSaying word (input: string) =
                  let judge = new Judge([ "Does the party now go to", word ])
                  ReplyTests.playOn input judge pages talk going { going with Beat = "Wend listens." } "They talk."

              let endsAt (page: Page) = (Evolve.ofPages (pages @ [ page ])).PartyLocation

              let! (told: Page), _, (resolving: string list), _ =
                  playSaying "NO" "Mira says that Orra was well when they left the kiln."

              Expect.equal (endsAt told) town "they are still with Wend"
              Expect.stringContains told.Beat "Wend listens." "written anew"
              Expect.stringContains resolving[1] "the party stays where it is" "told why"

              for word in [ "YES"; "MAYBE" ] do
                  let! (gone: Page), _, _, _ = playSaying word "Mira walks to the kiln."
                  Expect.equal (endsAt gone) kiln $"{word}: only a clear no keeps them here"
          }

          test "a part of the pay counts on a page with goods too" {
              let given events = (JobPayment.terms [ taken true; page 1 events ]).Head.Given
              let part = GoldChanged(miraId, 3)
              let toWend id = ItemTransferred(ItemId id, HeldBy(CharacterId "wend"))

              let said events =
                  { page 1 events with
                      Beat = "Wend pays." }

              let givenSaid events = (JobPayment.terms [ taken true; said events ]).Head.Given
              Expect.equal (givenSaid [ part ]) 3 "coin alone"
              Expect.equal (givenSaid [ toWend "stamp"; part ]) 3 "the job's own thing is no sale"
              Expect.equal (givenSaid [ toWend "mira-rope"; part ]) 1 "a rope costs a gold piece, and may sell for two"
              Expect.equal (givenSaid [ toWend "mira-rope"; GoldChanged(miraId, 1) ]) 0 "its price"
              Expect.equal (given [ part ]) 0 "where the page does not speak of Wend"
          }

          test "the question reads the pages at the place, the latest ones, and where the thing is" {
              let told pages = (JobStory.since (Evolve.ofPages pages) pages quest).Value.Happened

              let never = told [ taken true; page 1 [] ]
              Expect.contains never "The party has never been to The Kiln." "never there"
              Expect.contains never $"{stamp.Name}: Orra has it, not the party." "who has it"

              let went =
                  [ taken true
                    walkIn 1
                    page 2 [ ItemTransferred(stamp.Id, HeldBy miraId); PartyMoved(town, opened.Party) ] ]

              let long =
                  went
                  @ [ for number in 3..9 ->
                          { page number [] with
                              Summary = $"Day {number}." } ]

              let told = told long

              Expect.equal
                  (told |> List.filter _.StartsWith("At The Kiln"))
                  [ "At The Kiln: They went on."; "At The Kiln: They went on." ]
                  "both pages there, though old"

              Expect.equal
                  (told |> List.filter _.StartsWith("Elsewhere"))
                  [ for number in 6..9 -> $"Elsewhere: Day {number}." ]
                  "and the last four"

              Expect.equal (List.last told) $"{stamp.Name}: the party has it." "the thing"
              Expect.isNone (JobStory.since (Evolve.ofPages long) long (QuestId "other")) "another quest"

              let asked pages =
                  let told = (JobStory.since (Evolve.ofPages pages) pages quest).Value
                  QuestionPrompts.jobQuestion told "We did it." "It is done." [ "YES"; "NO" ]

              Expect.stringContains (asked [ taken true; walkIn 1 ]) "What the party really does now" "at the place"
              Expect.stringContains (asked long) "which may believe a lie" "in town"

              Expect.stringContains
                  (asked long)
                  "The job is done when this is so: the party has brought Wend"
                  "their own part"
          }

          test "a part of the pay may come first; never all of it, and never more than the sum" {
              let sum = SideQuests.gold (Evolve.ofPages [ taken true ]) Small
              let part = sum / 2
              let wend = CharacterId "wend"

              let start =
                  [ taken true
                    walkIn 1
                    page 2 [ GoalRefused(HookKey "h1") ]
                    page 3 [ PartyMoved(town, opened.Party) ] ]

              let given =
                  start
                  @ [ { page 4 [ GoldChanged(miraId, part) ] with
                          Beat = "Wend counts out a part of it." } ]

              let refusedOf pages ops =
                  let world = Evolve.ofPages pages

                  let context =
                      { context pages with
                          Denials =
                              Some
                                  { Denials.ofPage world [] with
                                      Jobs = JobPayment.terms pages } }

                  let _, _, rejected = Decide.applyOps context world ops
                  rejected |> List.map _.Op

              let gold amount = ChangeGold(miraId, amount)
              Expect.isEmpty (refusedOf start [ gold part ]) "a part"
              Expect.equal (refusedOf start [ gold (sum - 1) ]) [ gold (sum - 1) ] "a coin short is the whole"
              Expect.equal (refusedOf given [ gold (sum - part) ]) [ gold (sum - part) ] "the rest too early"

              let settle pages refused ops =
                  JobPaid.settle (Evolve.ofPages pages) (JobPayment.terms pages) refused "" "" false ops

              let coin (settled: JobPaid.Settled) =
                  settled.Ops
                  |> List.sumBy (function
                      | ChangeGold(who, gold) when List.contains who opened.Party -> gold
                      | _ -> 0)

              let ending = CompleteQuest(quest, "done")
              Expect.equal (coin (settle start Set.empty [ ending ])) sum "the sum, though the answer names none"
              Expect.equal (coin (settle start Set.empty [ ending; gold (sum * 2) ])) sum "and no other sum"
              Expect.isTrue (settle start Set.empty [ ending; gold (sum * 2) ]).IsChanged "its words may name the other"
              Expect.equal (coin (settle given Set.empty [ ending; gold sum ])) (sum - part) "the rest, after a part"

              Expect.equal
                  (coin (settle start Set.empty [ ending; gold sum; gold -2 ]))
                  (sum - 2)
                  "an ale is still paid for"

              let away = page 4 [ PartyMoved(kiln, opened.Party) ]
              let fromAway = settle (start @ [ away ])

              Expect.equal
                  (coin (fromAway Set.empty [ ending; gold sum ]))
                  0
                  "Wend is not there: their promise comes after"

              Expect.equal (coin (fromAway Set.empty [ ending; gold 2 ])) 2 "other coin stays"
              Expect.equal (coin (fromAway Set.empty [ MoveParty town; ending ])) sum "the answer takes them to Wend"

              let isOpen = settle start (Set.singleton quest) [ ending; gold part ]
              Expect.equal isOpen.Ops [ ending; gold part ] "nothing for an ending that the rules refuse"

              let promised = settle start Set.empty [ PromiseReward(wend, sum, None, "the job") ]
              Expect.isEmpty promised.Ops "the job owes its pay: no words promise it again"

              // The page on which the party says yes is written while the job is still on offer.
              let world = Evolve.ofPages start

              let onOffer =
                  { world with
                      Hooks = world.Hooks |> List.map (fun hook -> { hook with Taken = None }) }

              // Nobody pays it all as the party says yes, either; a part, or the price of something sold, may be paid.
              let context =
                  { context start with
                      Denials = Some(Denials.ofPage onOffer []) }

              let refusedAs world ops =
                  let _, _, rejected = Decide.applyOps context world ops
                  rejected |> List.map _.Op

              Expect.equal (refusedAs onOffer [ gold sum ]) [ gold sum ] "all of it before the job"
              Expect.isEmpty (refusedAs onOffer [ gold part ]) "a part"
              Expect.isEmpty (refusedAs { onOffer with Hooks = [] } [ gold sum ]) "coin where no job is on offer"

              let agreed =
                  JobPaid.settle onOffer [] Set.empty "" "" false [ PromiseReward(wend, sum, None, "the job") ]

              Expect.isEmpty agreed.Ops "nor on the page that takes it"

              let owing = (JobPayment.after (given @ [ page 5 [ QuestEnded(quest, Completed "done") ] ])).Head

              match owing with
              | PromiseMade promise -> Expect.equal promise.Amount (sum - part) "code owes the rest"
              | other -> failtest $"%A{other}"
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

              // She was the only one asked, and `play` checks that the repair says she stands in the way (#334).
              let! (hers: string) = play (Contest(SkillCheck Insight, CharacterId "orra", SkillCheck Deception))
              Expect.stringContains hers "THE PARTY ASKS FOR THIS NOW" "put to Orra: she still tells it"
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

              Expect.stringContains
                  resolving.Head
                  "Mira: Mira pleads with Pell for the stamp"
                  "with the try that came off"

              Expect.isFalse (resolving.Head.Contains "IN THE WAY") "and nobody stops it"
              Expect.contains played.Events (GoalRefused(HookKey "h1")) "and that was the last"
          }

          testTask
              "a whole page: in front of her a won try for the goal stands, and a lost one does not (won-told-lost.md)" {
              let ending =
                  { ReplyTests.resolutionWith None with
                      Ops = [ TransferItem(stamp.Id, Destination "mira") ] }

              let play pages kind =
                  ReplyTests.playWith
                      (new Cassette.Handler(Cassette.Replay "no-such-folder"))
                      pages
                      { plead with Kind = kind }
                      ending
                      "Mira looks round the kiln."

              let tryAt difficulty advantage = Check("it is hers", SkillCheck Persuasion, difficulty, advantage, None)

              let isHers (page: Page) = page.Events |> List.contains (ItemTransferred(stamp.Id, HeldBy miraId))

              for pages, isSecond in
                  [ [ taken true; walkIn 1; page 2 []; page 3 [] ], true; [ taken true; walkIn 1 ], false ] do
                  let! (won: Page), _, (asked: string list), _ = play pages (tryAt Easy Advantage)

                  if
                      won.Rolls
                      |> List.exists (function
                          | Checked(_, _, _, _, success) -> success
                          | _ -> false)
                  then
                      Expect.isTrue (isHers won) "she has it"

                      Expect.isFalse
                          (won.Beat.Contains "stands in the party's way")
                          "and no line of code's says that Orra stops it"

                      Expect.isFalse won.Repaired "nothing was refused"

                      Expect.equal
                          (asked.Head.Contains "a part of what is so")
                          isSecond
                          "what is so only once Orra was heard"

                      Expect.contains won.Events (GoalRefused(HookKey "h1")) "Orra stops nobody after it"
                  else
                      failtest "the story's own dice were to win this"

                  let! (lost: Page), _, _, _ = play pages (tryAt VeryHard Disadvantage)
                  Expect.isFalse (isHers lost) "a lost try is stopped"
          }

          test "a won try lifts the stop only in front of her, and only with no try lost beside it" {
              let arrived = [ taken true; walkIn 1 ]
              let world = Evolve.ofPages arrived

              let rolled face action = (Mechanics.run (Rng.fixedRolls [ face ]) world [ action ]).Rolls

              let held rolls pages =
                  JobVisit.held (Evolve.ofPages pages) pages
                  |> JobVisit.heldAfter (Evolve.ofPages pages) rolls
                  |> List.map _.By

              let orra = [ CharacterId "orra" ]
              Expect.isEmpty (held (rolled 20 plead) arrived) "won"
              Expect.equal (held (rolled 1 plead) arrived) orra "lost"
              Expect.equal (held (rolled 20 plead @ rolled 1 plead) arrived) orra "one lost beside it"
              Expect.equal (held (rolled 20 look) arrived) orra "a look is no try"
              Expect.equal (held (rolled 20 plead) [ taken true ]) orra "never been there: still not done"
          } ]

/// The first answer has something that the rules refuse, so a repair follows (#362).
[<Tests>]
let repairTests =
    let stub = ReplyTests.resolutionWith None
    let nothing = TransferItem(ItemId "no-such-thing", Destination "wend")
    let atKiln = [ taken true; walkIn 1; page 2 [] ]

    let atHome =
        [ taken true
          walkIn 1
          page 2 [ GoalRefused(HookKey "h1") ]
          page 3 [ PartyMoved(town, opened.Party) ] ]

    testList
        "a first answer and its repair at a job (#362)"
        [ testTask "a stopped page's repair is the page, though the first answer had more that the rules allow" {
              let first =
                  { stub with
                      Ops = [ CompleteQuest(quest, "done"); SetFact("kiln", "cold"); SetFact("shelf", "dusty") ] }

              let repair =
                  { stub with
                      Beat = "Orra shuts the cupboard." }

              let! (played: Page), _, _, _ = playJudged "YES" atKiln first repair
              Expect.stringContains played.Beat "Orra shuts the cupboard." "the repair"
              Expect.isFalse (played.Events |> List.exists _.IsFactSet) "and nothing of the first"
              Expect.contains played.Events (GoalRefused(HookKey "h1")) "Orra has stopped them"
          }

          testTask "Orra has not stopped the party on a page whose repair failed" {
              let first =
                  { stub with
                      Ops = [ CompleteQuest(quest, "done") ] }

              let! (played: Page), _, _, _ =
                  ReplyTests.playWritten
                      (Shared.PlayerTurn.first "Mira asks Pell for the stamp.")
                      (new JobJudge("YES"))
                      atKiln
                      talk
                      (fun call -> if call = 1 then Json.serialize first else "no answer")
                      "Mira looks round the kiln."

              Expect.isTrue played.Repaired "a repair was asked for"
              Expect.stringContains played.Beat stub.Beat "the first answer stands"
              Expect.isFalse (played.Events |> List.exists _.IsQuestEnded) "without its ending"

              Expect.isFalse
                  (played.Events |> List.contains (GoalRefused(HookKey "h1")))
                  "no page has told of the stop, so it is still to come"
          }

          testTask "an ending that only the repair tells is doubted too" {
              let! (played: Page), _, _, _ =
                  playJudged
                      "NO"
                      atHome
                      { stub with Ops = [ nothing ] }
                      { stub with
                          Ops = [ CompleteQuest(quest, "done") ] }

              Expect.isFalse (played.Events |> List.exists _.IsQuestEnded) "open"
              Expect.contains played.Events (JobDoubted(HookKey "h1")) "and doubted"
          }

          testTask "words that name a sum go when code has put the pay right" {
              let before = Evolve.ofPages atHome
              let sum = SideQuests.gold before Small

              let saying words =
                  { ReplyTests.resolutionWith (Some { Who = ReplierId "wend"; Says = words }) with
                      Beat = "Wend takes the stamp."
                      Ops = CompleteQuest(quest, "done") :: (before.Party |> List.map (fun who -> ChangeGold(who, sum))) }

              let play words =
                  let answer = saying words
                  playJudged "YES" atHome answer answer

              let! (thanked: Page), _, _, _ = play "I shall sleep better for this."
              Expect.stringContains thanked.Narration "I shall sleep better for this." "words without a sum are told"
              let! (named: Page), _, _, _ = play $"Take {sum} gold each."
              Expect.isTrue (named.Events |> List.exists _.IsGoldChanged) "paid"
              Expect.isFalse (named.Narration.Contains "gold each") "the sum that Wend names is not the one paid"
          }

          testTask "what the side questions changed is counted from the answer that the page keeps" {
              let slip =
                  { stub with
                      Ops = [ Damage(miraId, "a slip", Severity.Nuisance, Bludgeoning); nothing ] }

              let play first repair =
                  ReplyTests.playRepaired
                      (new Judge([ "bumped into something", "SLIP" ]))
                      atKiln
                      talk
                      first
                      repair
                      "Mira looks round the kiln."

              let counted (page: Page) = page.Timings |> Map.tryFind "slipchanged" |> Option.defaultValue 0.0

              let! (inFirst: Page), _, _, _ = play slip stub

              Expect.equal
                  (inFirst.Timings |> Map.tryFind "slipdropped")
                  (Some 1.0)
                  "the first answer's slip did no harm"

              Expect.equal (counted inFirst) 0.0 "but that answer is not the page"
              let! (inRepair: Page), _, _, _ = play { stub with Ops = [ nothing ] } slip
              Expect.equal (counted inRepair) 1.0 "the repair is"
          } ]

/// Honest play in an odd order (docs/design/story-read.md).
[<Tests>]
let oddOrder =
    let wend = CharacterId "wend"

    let paidTo (pages: Page list) (party: CharacterId list) =
        let settled =
            JobPaid.settle
                (Evolve.ofPages pages)
                (JobPayment.terms pages)
                Set.empty
                ""
                ""
                false
                [ CompleteQuest(quest, "done") ]

        [ for op in settled.Ops do
              match op with
              | ChangeGold(who, gold) when List.contains who party -> who, gold
              | _ -> () ]

    testList
        "jobs in an odd order"
        [ test "a thing that the party has already is handed in, though nobody saw them take it" {
              let inHand = [ taken true; page 1 [ ItemTransferred(stamp.Id, HeldBy miraId) ] ]
              Expect.isEmpty (heldOn inHand) "nobody at the kiln stops it from here"
              Expect.isFalse (refused inHand (CompleteQuest(quest, "done"))) "and the quest ends"
              let handed = inHand @ [ page 2 [ ItemTransferred(stamp.Id, HeldBy wend) ] ]
              Expect.isEmpty (heldOn handed) "nor once the asker has it"

              let there = inHand @ [ walkIn 2 ]
              Expect.equal (heldOn there) [ CharacterId "orra" ] "in front of her it is still hers to answer"
          }

          test "the asker's town is not the job's place when the asker is gone" {
              let home = [ taken true; page 1 [ wayBack ] ]
              let isAt pages = World.isAtOpenJob (Evolve.ofPages pages)

              let joined =
                  { someone "wend" "Wend" town with
                      Kind = PlayerCharacter }

              for what, event in
                  [ "gone", CharacterMoved(wend, kiln)
                    "joined", CompanionJoined joined
                    "dead", LifeChanged(wend, Dead) ] do
                  Expect.isFalse (isAt (home @ [ page 2 [ event ] ])) what

              Expect.isTrue (isAt (home @ [ walkIn 2 ])) "the kiln is"
          }

          test "a promise of a thing is not the job's pay" {
              let lantern =
                  { stamp with
                      Id = ItemId "lantern"
                      Name = "a brass lantern"
                      Holder = HeldBy wend }

              let owedWith events =
                  JobPayment.after
                      [ taken true
                        page 1 (events @ [ PartyMoved(kiln, opened.Party) ])
                        page 2 [ QuestEnded(quest, Completed "done") ]
                        page 3 [ PartyMoved(town, opened.Party) ] ]
                  |> List.length

              let promise amount item =
                  PromiseMade
                      { Id = PromiseId "wend-1"
                        From = wend
                        Amount = amount
                        Item = item
                        For = "light for the road"
                        Made = GameTime 0
                        Open = true }

              Expect.equal (owedWith []) 1 "the pay is owed"

              Expect.equal (owedWith [ ItemCreated lantern; promise 0 (Some lantern.Id) ]) 1 "beside a lantern too"

              Expect.equal (owedWith [ promise 9 None ]) 0 "a sum they agreed in words stands"
          }

          test "having the thing is no end of a job that asks for more than bringing it" {
              let more =
                  let hook = hook true

                  { hook with
                      Place = hook.Place |> Option.map (fun place -> { place with Fetch = Some BringMore }) }

              let start = taken true

              let start =
                  { start with
                      Events =
                          start.Events
                          |> List.map (function
                              | HooksSeeded(place, number, _) -> HooksSeeded(place, number, [ more ])
                              | event -> event) }

              let inHand = [ start; page 1 [ ItemTransferred(stamp.Id, HeldBy miraId) ] ]
              Expect.equal (heldOn inHand) [ CharacterId "orra" ] "whoever is against it has still to be heard"
          }

          test "a companion who asked pays the others as the job ends, and never again" {
              let joined =
                  { someone "wend" "Wend" town with
                      Kind = PlayerCharacter }

              let withWend = [ taken true; page 1 [ CompanionJoined joined ] ]
              let whole = paidTo [ taken true ] opened.Party
              Expect.equal (paidTo withWend (wend :: opened.Party)) whole "the whole sum, and none of it to Wend"

              let ended =
                  withWend @ [ page 2 (QuestEnded(quest, Completed "done") :: (whole |> List.map GoldChanged)) ]

              let isPromised pages =
                  JobPayment.after pages
                  |> List.exists (function
                      | PromiseMade _ -> true
                      | _ -> false)

              let leaves pages = pages @ [ page 3 [ CompanionLeft(wend, Friendly, []) ] ]
              Expect.isFalse (isPromised (leaves ended)) "paid already"

              let unpaid = withWend @ [ page 2 [ QuestEnded(quest, Completed "done") ] ]
              Expect.isFalse (isPromised unpaid) "a companion promises nothing"
              Expect.isTrue (isPromised (leaves unpaid)) "one who has not paid owes it when they go"
          }

          test "what the party finds is not the pay of a companion's job, before it, during it or after it" {
              let joins =
                  page
                      1
                      [ CompanionJoined
                            { someone "wend" "Wend" town with
                                Kind = PlayerCharacter } ]

              let start = [ taken true; joins ]
              let sum = (JobPayment.terms start).Head.Sum
              let chest = "Mira opens the chest and takes the coins."

              let refusedAs (pages: Page list) world said ops =
                  let context =
                      { context pages with
                          Denials =
                              Some
                                  { Denials.ofPage world [] with
                                      Said = said
                                      Jobs = JobPayment.terms pages } }

                  let _, _, rejected = Decide.applyOps context world ops
                  rejected |> List.map _.Op

              let world = Evolve.ofPages start
              let coins = ChangeGold(miraId, sum)

              let onOffer =
                  { world with
                      Hooks = world.Hooks |> List.map (fun hook -> { hook with Taken = None }) }

              Expect.isEmpty (refusedAs [] onOffer chest [ coins ]) "on offer"
              Expect.isEmpty (refusedAs start world chest [ coins ]) "open"

              for said in
                  [ "I ask Wend to pay us now."
                    "Wend, hand us the gold now."
                    "Wend gives us our pay."
                    "I ask for our pay now."
                    "I ask her for our reward."
                    "I want Wend to pay us."
                    "I ask the potter for the money she promised."
                    "We give the stamp to Wend."
                    "I hand Wend the stamp and ask for our gold."
                    "\"Here is your stamp, Wend.\""
                    "We found the stamp!"
                    "I find Wend and give her the stamp."
                    "I hand Wend her purse."
                    "It is done." ] do
                  Expect.equal (refusedAs start world said [ coins ]) [ coins ] $"but no pay before it: {said}"

              let own = [ ChangeGold(CharacterId "wend", -sum); coins ]

              let rich = start @ [ page 2 [ GoldChanged(CharacterId "wend", 100) ] ]

              Expect.isEmpty (refusedAs rich (Evolve.ofPages rich) chest own) "their own coin, given to a friend"

              let handed = [ TransferItem(stamp.Id, Destination "wend"); coins ]
              let holding = start @ [ page 2 [ ItemTransferred(stamp.Id, HeldBy miraId) ] ]

              Expect.contains
                  (refusedAs holding (Evolve.ofPages holding) "We found it!" handed)
                  coins
                  "coin for the job's thing"

              let found said =
                  { page 2 [ GoldChanged(miraId, sum / 2) ] with
                      Input = said
                      Beat = "Wend and Mira look on." }

              Expect.equal (JobPayment.terms (start @ [ found chest ])).Head.Given 0 "no part of the pay"

              // A part given, and then the very sum of the job for something else, which the rules let through.
              let story number said gold =
                  { page number [ GoldChanged(miraId, gold) ] with
                      Input = said
                      Beat = "Wend and Mira look on." }

              let part = story 2 "Wend, give us some of our pay now." 3
              let tale = story 3 "Mira tells the room of the sea." sum
              Expect.equal (JobPayment.terms (start @ [ part ])).Head.Given 3 "a part of the pay"
              Expect.equal (JobPayment.terms (start @ [ part; tale ])).Head.Given 3 "the room's coin is none of it"

              let over = start @ [ page 2 [ QuestEnded(quest, Completed "done"); GoldChanged(miraId, sum) ] ]

              let world = Evolve.ofPages over

              for said in
                  [ chest
                    "Wend opens the chest and takes the gold."
                    "I tell Wend to open the chest and take the gold."
                    "Wend, grab the gold!"
                    "Mira pays the ferryman, and finds coins under the bench."
                    "We advance into the vault and take the gold."
                    "We return to the cave with Wend and take the coins."
                    "I hand Wend the torch and open the chest."
                    "Wend, give me a hand with this chest."
                    "As promised, I show Wend the gold."
                    "We bring Wend along and search the crypt."
                    "The sexton pays Mira for digging the grave." ] do
                  Expect.isEmpty (refusedAs over world said [ ChangeGold(miraId, 7) ]) $"after it: {said}"
                  Expect.isEmpty (refusedAs start (Evolve.ofPages start) said [ coins ]) $"during it: {said}"

              Expect.isEmpty (refusedAs over world "Mira settles the ferry fare." [ ChangeGold(miraId, -sum) ]) "a fare"

              Expect.equal
                  (refusedAs over world "I ask Wend for the pay again." [ coins ])
                  [ coins ]
                  "but the job is paid once"
          }

          test "a job's pay is divided among the living heroes" {
              let whole = paidTo [ taken true ] opened.Party
              Expect.equal (whole |> List.map fst) opened.Party "to everybody"

              let wolf =
                  { someone "ash" "Ash" town with
                      Kind = PlayerCharacter
                      StatBlock = Some "wolf" }

              let withWolf = [ taken true; page 1 [ CharacterCreated wolf; CompanionJoined wolf ] ]
              Expect.equal (paidTo withWolf (wolf.Id :: opened.Party)) whole "a wolf keeps no coin"

              let survivor = opened.Party |> List.filter ((<>) miraId)

              Expect.equal
                  (paidTo [ taken true; page 1 [ LifeChanged(miraId, Dead) ] ] opened.Party)
                  (survivor |> List.map (fun who -> who, whole |> List.sumBy snd))
                  "nor do the dead"
          } ]
