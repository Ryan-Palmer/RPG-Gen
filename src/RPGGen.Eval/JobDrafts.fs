/// A job's own small story, drafted when the party takes it (#272, docs/design/side-quests-in-play.md section 8, D1 to D3).
/// The drafts come in as a function, so the scores are tested without a model.
module RPGGen.Eval.JobDrafts

open System
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

/// The story up to the page on which the party took the situation's job. `template`: any page.
let taken (template: Page) (situation: SideQuestSet.Situation) : Page list =
    let world = JobSets.world situation

    let opening =
        JobSets.openingPage
            template
            situation
            [ HooksSeeded(world.PartyLocation, 0, [ SideQuestSet.hook world situation ]) ]

    let offered = Evolve.ofPages [ opening ]

    [ opening
      { template with
          Number = 1
          Input = "We will do it."
          Events = []
          Beat = "The party agrees to do the job."
          Summary = "The party agreed to do the job."
          Narration = "They gave their word that they would do it."
          Arced = Some(SideQuests.take offered 1 offered.Hooks.Head) } ]

type Outcome =
    {
        Situation: string
        Repeat: int
        /// What play would get: the draft Core kept, after at most one retry.
        Side: SideQuest option
        Calls: int
        Error: string option
        Seconds: float
    }

/// The slowest draft D3 allows at p95: it holds the next turn once a job.
let private slowest = 30.0

let marks (outcomes: Outcome list) : JobSets.Mark list =
    let passed = outcomes |> List.filter _.Side.IsSome

    let slow =
        if outcomes.IsEmpty then infinity else outcomes |> List.map _.Seconds |> Stats.percentile 0.95

    [ { Name = "D1 drafts that pass within one retry, >= 9 in 10"
        Passed =
          JobSets.atLeast 0.9 passed.Length outcomes.Length
          && outcomes |> List.forall (fun outcome -> outcome.Calls <= 2)
        Found = $"{passed.Length}/{outcomes.Length}" }
      { Name = "D3 one draft, p95 <= 30 s"
        Passed = slow <= slowest
        Found = sprintf "%.1f s" slow } ]

/// `draft` returns the calls it made beside its result.
let run
    (draft: SideQuestSet.Situation -> Task<int * Result<SideQuest, string>>)
    (repeats: int)
    (record: Outcome -> unit)
    (situations: SideQuestSet.Situation list)
    =
    [ for repeat in 1..repeats do
          for situation in situations -> repeat, situation ]
    |> Shared.inOrder (fun (repeat, situation) ->
        task {
            let clock = Diagnostics.Stopwatch.StartNew()
            let! calls, drafted = draft situation

            let outcome =
                { Situation = situation.Key
                  Repeat = repeat
                  Side = Result.toOption drafted
                  Calls = calls
                  Error =
                    match drafted with
                    | Ok _ -> None
                    | Error error -> Some error
                  Seconds = clock.Elapsed.TotalSeconds }

            record outcome
            return outcome
        })

/// What the fresh reader of D2 is given: each situation's first draft.
let sheet (situations: SideQuestSet.Situation list) (outcomes: Outcome list) =
    String.concat
        "\n"
        [ "Each situation has a job that a party of adventurers took, and the small story a game wrote for it: an obstacle, a"
          "setback and a climax, then the reward. A situation passes when"
          "(1) each of the three is one situation, in one place, small enough for one page of a story, and is something that"
          "    happens or is there: never what the party does, decides or finds out;"
          "(2) the clues of each point toward it; and"
          "(3) the story is about the job that was asked, and doing it would get the job done."
          "Answer with one line a situation: its key, PASS or FAIL, and why. A situation with no draft fails."
          for situation in situations do
              ""
              $"## {situation.Key}: {situation.Place.Name}"
              situation.Place.Description
              $"The job: {situation.Job.Title} ({situation.Job.Holder}): {situation.Job.Goal}"

              match
                  outcomes
                  |> List.tryFind (fun outcome -> outcome.Situation = situation.Key && outcome.Repeat = 1)
                  |> Option.bind _.Side
              with
              | None -> "(no draft)"
              | Some side ->
                  let name key =
                      side.Cast
                      |> List.tryFind (fun entry -> entry.Key = key)
                      |> Option.map _.Name
                      |> Option.defaultValue "?"

                  $"Kind of job: {side.Shape}. It matters to {name side.Stakes.Who}, who may lose: {side.Stakes.Loses}"
                  "Who and what is in it:"

                  for entry in side.Cast do
                      $"- {entry.Name}: {entry.Role}"

                  for title, beat in List.zip [ "Obstacle"; "Setback"; "Climax"; "Reward" ] side.Beats do
                      $"{title}: {beat.What}"

                      for route in beat.Routes do
                          let where = route.Via |> Option.map name |> Option.defaultValue "anywhere"
                          $"  - clue ({where}): {route.Text}" ]
