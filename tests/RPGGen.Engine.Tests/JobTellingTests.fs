/// Whoever has a job tells the party of it when they are asked (#334, docs/design/jobs-in-play.md section 4i): who, when,
/// and that the page has it. The calls are stubbed.
module RPGGen.Engine.Tests.JobTellingTests

open System.Net.Http
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"
let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private opened = Evolve.fold Evolve.empty setup
let private town = opened.PartyLocation
let private mira = opened.Characters[miraId]

let private someone id name =
    { mira with
        Id = CharacterId id
        Name = name
        Kind = NonPlayer
        Concept = "a potter"
        Visual = "a potter"
        Description = "A potter."
        Attitude = Indifferent }

let private arc: Arc =
    { Throughline = ""
      Ending = "Who took the bell?"
      Opening =
        { Place = CastKey "town"
          Situation = ""
          Present = [] }
      Acts =
        [ { Number = 1
            Question = ""
            Front =
              { Name = ""
                Owner = None
                Wants = ""
                Steps = [] }
            Began = Some 0
            Ended = None
            Detailed = true
            Before = None
            Land = None } ]
      Beats = []
      Cast = []
      Closed = None
      Truth = None }

let private hook key who title goal : Hook =
    { Key = HookKey key
      Title = title
      Goal = goal
      Holder = ContactPerson(CharacterId who)
      Pay = Small
      Taken = None
      Place =
        Some
            { At = town
              Why = "The fair is on Friday."
              Done = "it is done"
              Wants = []
              Really = "The owls are a map of the drowned road."
              Against = CharacterId "nobody-yet"
              Stood = false
              Doubted = false
              Told = false
              Carried = None
              Fetch = None
              Thing = None
              Shown = ""
              InView = true } }

let private owls = hook "h1" "wend" "The Owls" "Fetch the nine clay owls back from the kiln at Redbank."

let private goats = hook "h2" "orra" "The Goats" "Bring the stray goats down from the high pasture."

let private page number events narration : Page =
    { NotebookPromptTests.blank number with
        Events = events
        Summary = "They came to town."
        Narration = narration }

/// Wend and Orra have a job each, and Pell has none. Only Pell is on the page.
let private start =
    [ page
          0
          (setup
           @ [ CharacterCreated(someone "wend" "Wend")
               CharacterCreated(someone "orra" "Orra")
               CharacterCreated(someone "pell" "Pell")
               ArcDrafted arc
               HubJudged(town, true)
               HooksSeeded(town, 0, [ owls; goats ]) ])
          "Pell sweeps the square." ]

/// Says `spoken` when asked whether somebody is spoken to and `works` when asked whether they look for work.
type private Judge(spoken: string, works: string) =
    inherit HttpMessageHandler()
    let asked = System.Collections.Concurrent.ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            let said =
                if body.Contains "speak to one of the others?" then Some("spoken", spoken)
                elif body.Contains "become one of the party" then Some("invited", "NO")
                elif body.Contains "look for work for themselves?" then Some("work", works)
                else None

            match said with
            | None ->
                return
                    new HttpResponseMessage(System.Net.HttpStatusCode.NotFound, Content = new StringContent "no odds")
            | Some(name, word) ->
                asked.Enqueue name

                let token =
                    $"""{{"token":"{word}","logprob":0.0,"top_logprobs":[{{"token":"{word}","logprob":0.0}}]}}"""

                let reply =
                    $"""{{"choices":[{{"index":0,"message":{{"role":"assistant","content":"{word}"}},"logprobs":{{"content":[{token}]}}}}]}}"""

                return new HttpResponseMessage(System.Net.HttpStatusCode.OK, Content = new StringContent(reply))
        }

let private persuades: PlannedAction =
    { Actor = miraId
      Intent = "Mira asks about work"
      Kind = Check("asking", SkillCheck Persuasion, Hard, Normal, None) }

let private toldBy who says : Resolution =
    { ReplyTests.resolutionWith (Some { Who = ReplierId who; Says = says }) with
        Beat = "A potter crosses the square to Mira." }

let private wendTells =
    toldBy "wend" "Fetch my nine clay owls from the kiln at Redbank. The fair is on Friday, and I pay five gold."

let private play
    (judge: Judge)
    pages
    input
    (resolution: Resolution)
    narration
    : Task<Page * string list * string list> =
    task {
        let! page, _, resolving, narrating =
            ReplyTests.playOn input judge pages persuades resolution resolution narration

        return page, resolving, narrating
    }

let private told (page: Page) =
    page.Events
    |> List.choose (function
        | JobTold(HookKey key) -> Some key
        | _ -> None)

let private isRolled (page: Page) = page.Rolls |> List.exists _.IsChecked

let private asked words =
    let world = Evolve.ofPages start
    let players = PlayersView.world start world

    match JobOffer.asked players (Asked.company players) (JobOffer.untold world 1) words with
    | JobOffer.Of offer -> $"of {offer.Asker.Name}"
    | JobOffer.Perhaps offers -> "perhaps " + (offers |> List.map _.Asker.Name |> String.concat " ")
    | JobOffer.NoOne -> "no one"

[<Tests>]
let tests =
    testList
        "a job is told by whoever has it (#334)"
        [ test "code reads whom the words are put to" {
              Expect.equal (asked "Mira asks Wend what is wrong.") "of Wend" "spoken to by name"
              Expect.equal (asked "Mira asks Pell about Wend.") "no one" "only spoken of"
              Expect.equal (asked "Mira asks if there is any work.") "no one" "nobody named"
              Expect.equal (asked "Mira and Bram approach Orra and Wend for work.") "perhaps Orra Wend" "in that order"
          }

          testTask "who looks for work hears of one job, from its asker, without dice" {
              let judge = new Judge("NO", "YES")

              let! page, resolving, narrating =
                  play
                      judge
                      start
                      "Mira asks Pell if there is any work."
                      wendTells
                      "“Fetch my nine clay owls from the kiln at Redbank. The fair is on Friday, and I pay five gold,” said Wend."

              Expect.equal (told page) [ "h1" ] "the first job"
              Expect.isFalse (isRolled page) "asking needs no dice"
              let request = List.head resolving
              Expect.stringContains request "A JOB IS TOLD: Wend [wend]" "the note"
              Expect.stringContains request "\"enum\":[\"wend\"]" "nobody else may answer, not even nobody"
              Expect.isFalse (request.Contains goats.Goal) "the other job is not told"
              Expect.isFalse ((List.head narrating: string).Contains "drowned road") "nor what is so"
              Expect.isFalse (page.Narration.Contains "has a job for the party") "the page has it: code adds nothing"
              Expect.equal page.Timings["jobadded"] 0.0 "counted"

              let! next, resolving, _ =
                  let judge = new Judge("NO", "YES")

                  play
                      judge
                      (start @ [ page ])
                      "Mira asks if there is other work."
                      (toldBy "orra" "My goats.")
                      "Orra waves."

              Expect.equal (told next) [ "h2" ] "then the other"
              Expect.stringContains (List.head resolving) "A JOB IS TOLD: Orra" "by its asker"

              Expect.stringContains
                  next.Narration
                  $"Orra has a job for the party. {goats.Goal}"
                  "code tells what the page left out"

              Expect.stringContains next.Beat goats.Goal "and the beat has it"
              Expect.equal next.Timings["jobadded"] 1.0 "counted"

              let judge = new Judge("NO", "YES")
              let! last, _, _ = play judge (start @ [ page; next ]) "Mira asks if there is work." wendTells "Quiet."
              Expect.isEmpty (told last) "none is told twice by code"
              Expect.isEmpty (judge.Asked |> List.filter ((=) "work")) "and nothing is asked"
          }

          testTask "the page that tells a job starts no quest for it, whatever it is called (334-stories-smoke-2)" {
              let goal = "Bring nine clay owls home to Wend from the kiln at Redbank."

              let! page, _, _ =
                  let starting =
                      { wendTells with
                          Ops =
                              [ StartQuest("The Kiln Request", goal); StartQuest("The Bell", "Find the stolen bell.") ] }

                  play (new Judge("NO", "YES")) start "Mira asks if there is any work." starting "Wend waves."

              let begun =
                  page.Events
                  |> List.choose (function
                      | QuestStarted quest -> Some quest.Title
                      | _ -> None)

              Expect.equal (told page) [ "h1" ] "told"
              Expect.equal begun [ "The Bell" ] "the party has agreed to nothing; another quest stands"
          }

          testTask "a party that asks for nothing hears of no job" {
              let judge = new Judge("NO", "NO")
              let! page, resolving, _ = play judge start "Mira asks Pell about the bell." wendTells "Pell shrugs."
              Expect.isEmpty (told page) "none told"
              Expect.isTrue (isRolled page) "and the roll is as it was"
              Expect.isFalse ((List.head resolving: string).Contains owls.Goal) "the Resolver does not know of it"

              let judge = new Judge("NO", "YES")
              let! page, _, _ = play judge start "Mira walks past Wend." wendTells "Wend looks up."
              Expect.isEmpty (told page) "named, but not spoken to"
              Expect.isFalse (List.contains "work" judge.Asked) "one question only"
          }

          testTask "an answer to an open offer brings no other job, and a line that looks for other work does (#553)" {
              let offered = start @ [ page 1 [ JobTold owls.Key ] "Wend told them of her owls." ]
              // The party asked something first, and says yes a page later.
              let later = offered @ [ page 2 [] "Wend said that the kiln is not far." ]
              let quest = QuestId "the-owls"

              let taken =
                  offered
                  @ [ page
                          2
                          [ QuestStarted
                                { Id = quest
                                  Title = owls.Title
                                  Goal = owls.Goal
                                  Notes = []
                                  Status = Active }
                            HookTaken(owls.Key, quest, 2) ]
                          "They agreed." ]

              // The work question says yes to each of them, as it did in the hunt.
              let hears pages words =
                  task {
                      let judge = new Judge("NO", "YES")
                      let! page, _, _ = play judge pages words (toldBy "orra" "My goats.") "The square is quiet."
                      return told page, List.contains "work" judge.Asked
                  }

              // Wend has joined the party (story-read.md), here and in the next town.
              let joined =
                  offered
                  @ [ page
                          2
                          [ CompanionJoined
                                { someone "wend" "Wend" with
                                    Kind = PlayerCharacter } ]
                          "Wend came along." ]

              let next = LocationId "next-town"

              let further =
                  joined
                  @ [ page
                          3
                          [ LocationCreated
                                { opened.Locations[town] with
                                    Id = next
                                    Name = "Next Town" }
                            PartyMoved(next, CharacterId "wend" :: opened.Party)
                            CharacterMoved(CharacterId "orra", next) ]
                          "They came to the next town." ]

              // Turned down, it is not asked about on every page of every land.
              let mayTake pages words = JobOffer.mayBeTaken pages words owls
              Expect.isTrue (mayTake offered "We open the door.") "nobody has joined: as ever"
              Expect.isTrue (mayTake joined "We will do it.") "where it was told"
              Expect.isFalse (mayTake further "We open the door.") "away from there"
              Expect.isTrue (mayTake further "We will do your job, Wend.") "but when they are named"

              Expect.isTrue
                  (mayTake further "We go to fetch the nine clay owls from the kiln at Redbank.")
                  "or its goal"

              for pages, words in
                  [ joined, "\"What does it pay?\" asks Mira."
                    joined, "\"We will do it,\" says Mira."
                    further, "\"We will do your job, Wend,\" says Mira."
                    offered, "\"What does it pay?\" asks Mira. \"And what is it really about?\""
                    offered, "\"We will do it,\" Mira tells Wend. We go to the kiln."
                    later, "\"We will do it,\" says Mira."
                    offered, "\"How much do you pay for the job?\" asks Mira."
                    offered, "\"Is it paid work, or a favour?\" asks Mira."
                    offered, "\"Has anybody tried it before?\" asks Mira."
                    offered, "\"Will somebody try to stop us?\" asks Mira."
                    offered, "\"Why not hire a guard for it?\" asks Mira."
                    offered, "\"Is there anything we should know before we do it?\" asks Mira."
                    offered, "\"What else should we know?\" asks Mira."
                    offered, "Mira takes the job." ] do
                  let! heard = hears pages words
                  Expect.equal heard ([], false) $"about the first job, and nothing is asked: {words}"

              for pages, words in
                  [ offered, "Mira asks if there is any other work besides this one."
                    later, "\"Does anybody else here need a hand?\" asks Mira."
                    offered, "\"No, not for us. Who else has work?\" says Mira."
                    offered, "\"What else is there?\" says Mira."
                    offered, "\"Does anybody else here have work for us?\" says Mira."
                    further, "\"What does this town need?\" asks Mira."
                    further, "Wend asks the innkeeper if there is work here."
                    taken, "Mira asks if there is work." ] do
                  let! heard = hears pages words
                  Expect.equal heard ([ "h2" ], true) $"the other job: {words}"

              let! heard = hears offered "Mira asks Orra what is wrong."
              Expect.equal heard ([ "h2" ], false) "whoever is spoken to by name still tells theirs"
          }

          testTask "a roll that the player asks for stays" {
              let judge = new Judge("YES", "NO")

              let! page, _, _ =
                  play judge start "Mira approaches Wend and flatters her to get better pay." wendTells "Wend smiles."

              Expect.equal (told page) [ "h1" ] "told whatever the dice say"
              Expect.isTrue (isRolled page) "and the dice are rolled"
          }

          test "nobody senseless tells of a job (#582)" {
              let wend = CharacterId "wend"
              let after events = Evolve.fold (Evolve.ofPages start) events
              let askers world = JobOffer.untold world 1 |> List.map _.Asker.Name
              Expect.equal (askers (after [])) [ "Wend"; "Orra" ] "both"
              Expect.equal (askers (after [ ConditionAdded(wend, Unconscious, None) ])) [ "Orra" ] "not she"
          }

          test "a page that tells the goal but not the pay gets the pay" {
              let offer = JobOffer.untold (Evolve.ofPages start) 1 |> List.head
              let goal = "Wend wants the nine clay owls from the kiln at Redbank."
              Expect.equal (JobOffer.missing offer goal) (Some offer.Pay) "the pay"
              Expect.isNone (JobOffer.missing offer $"{goal} She pays five gold.") "in words"
              Expect.isNone (JobOffer.missing offer $"{goal} She pays 5 gold.") "in figures"
          }

          test "the note names only the jobs that the party was told of" {
              let note pages = NotebookPrompts.notebookNote (Evolve.ofPages pages) pages false false false
              Expect.isFalse ((note start).Contains owls.Goal) "not yet"
              let after = start @ [ page 1 [ JobTold owls.Key ] "Wend told them." ]
              Expect.stringContains (note after) owls.Goal "told"
              Expect.isFalse ((note after).Contains goats.Goal) "the other is not"
          } ]
