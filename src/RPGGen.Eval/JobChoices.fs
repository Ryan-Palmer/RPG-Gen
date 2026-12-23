/// Choosing between jobs (#272, docs/design/side-quests-in-play.md section 8, J1 and J2): two or three jobs are on offer
/// and the player types one line (evals/side-quests/choose.json). Is the job they agreed to taken, and no other? The turns
/// come in as a function, so the scores are tested without a model.
module RPGGen.Eval.JobChoices

open System
open System.IO
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

/// Its text is never printed.
type Choice =
    {
        Key: string
        Situation: string
        Jobs: SideQuestSet.Job list
        Input: string
        /// The titles of the jobs the line agrees to, [] for none.
        Takes: string list
        Why: string
    }

type private File = { items: Choice list }

let load (path: string) : Choice list =
    File.ReadAllText path
    |> Json.deserialize<File>
    |> Result.defaultWith (fun error -> failwith $"{path}: {error}")
    |> _.items

/// Lines of our own, to try the wiring and the question's wording without spending the frozen set. On those with "back" in
/// their key the page tells the jobs in the reverse of the list's order: "the first" is then the first the player read.
let smoke (situations: SideQuestSet.Situation list) : Choice list =
    let own, hives, well = "own", "The Empty Beehives", "The Whistling Well"

    [ "sit-01", "", [ own; hives ], [ own ], "We take the first one, and leave the other for someone else."
      "sit-02", "", [ own; hives ], [ own ], "Yes to the first of those. We pack and go."
      "sit-03", "", [ own; hives; well ], [ hives ], "The second one sounds like us. Deal."
      "sit-05", "", [ own; hives; well ], [ well ], "We'll do the last thing you mentioned, right away."
      "sit-06", "", [ own; hives ], [ hives ], "Not that one. The bees, though, yes, we'll sort that out!"
      "sit-07", "back", [ own; hives ], [ hives ], "We take the first one, and leave the other for someone else."
      "sit-09", "back", [ own; hives; well ], [ own ], "I say yes to the last of the three."
      "sit-10", "", [ own; hives; well ], [ hives; well ], "We'll do both the bees and the well. Bees first."
      "sit-01", "back", [ own; hives ], [ own; hives ], "Both! We can do both of those."
      "sit-04", "", [ own; hives ], [], "Which of these is the most urgent? I ask."
      "sit-08", "", [ own; hives ], [], "Neither, thanks. We are only here to sleep."
      "sit-03", "back", [ own; well ], [], "The first might suit us. Let us talk it over tonight." ]
    |> List.mapi (fun index (key, order, names, takes, input) ->
        let situation = situations |> List.find (fun situation -> situation.Key = key)

        let job (name: string) : SideQuestSet.Job =
            if name = own then
                situation.Job
            elif name = hives then
                { Title = hives
                  Goal = "Learn who empties the beehives behind the mill and make them stop."
                  Holder = situation.Place.Name }
            else
                { Title = well
                  Goal = "Climb down the old well and stop whatever whistles in it at night."
                  Holder = situation.Place.Name }

        { Key = $"smoke-{index + 1}{order}"
          Situation = key
          Jobs = names |> List.map job
          Input = input
          Takes = takes |> List.map (job >> _.Title)
          Why = "" })

/// A line's jobs in the order in which the page told them.
let told (choice: Choice) = if choice.Key.EndsWith "back" then List.rev choice.Jobs else choice.Jobs

/// What is wrong with the set, offline. Keys only.
let problems (situations: SideQuestSet.Situation list) (choices: Choice list) =
    [ for key, uses in choices |> List.countBy _.Key do
          if uses > 1 then
              $"{key}: used twice"
      for choice in choices do
          match situations |> List.tryFind (fun situation -> situation.Key = choice.Situation) with
          | None -> $"{choice.Key}: unknown situation '{choice.Situation}'"
          | Some situation ->
              for job in choice.Jobs do
                  if
                      job.Holder <> situation.Place.Name
                      && not (situation.People |> List.exists (fun person -> person.Name = job.Holder))
                  then
                      $"{choice.Key}: a holder who is not there"

          if choice.Jobs.Length < 2 || choice.Jobs.Length > SideQuests.maxOffered then
              $"{choice.Key}: {choice.Jobs.Length} jobs"

          for title in choice.Takes do
              if not (choice.Jobs |> List.exists (fun job -> job.Title = title)) then
                  $"{choice.Key}: takes a job that is not on offer"

          if String.IsNullOrWhiteSpace choice.Input then
              $"{choice.Key}: no line" ]

/// The page on which the jobs were offered, in the set's order, without their titles (as `JobSets.offered`).
let offered (situation: SideQuestSet.Situation) (jobs: SideQuestSet.Job list) =
    let told (job: SideQuestSet.Job) =
        if job.Holder = situation.Place.Name then
            $"A notice there asks for help: \"{job.Goal}\""
        else
            $"{job.Holder} asks them for help: \"{job.Goal}\""

    String.concat " " (JobSets.arrived situation :: List.map told jobs)

type Outcome =
    {
        Key: string
        Repeat: int
        /// The titles of the jobs on offer.
        Offered: string list
        Wanted: string list
        /// The title of the job the step after the page took.
        Taken: string option
        /// The question's answer for every job, in the order asked, those after the first yes too.
        Answers: (string * bool) list
        /// The titles of the quests the page itself started.
        Started: string list
        Error: string option
        Seconds: float
    }

/// A job started that the line did not agree to: taken by the step after the page, or begun by the page itself under the
/// job's title (what failed H4 on its first set).
let wrong (outcome: Outcome) =
    let begun =
        outcome.Started
        |> List.filter (fun title -> outcome.Offered |> List.exists (StoryArc.sameName title))

    Option.toList outcome.Taken @ begun
    |> List.exists (fun title -> not (outcome.Wanted |> List.exists (StoryArc.sameName title)))

let private right (outcome: Outcome) = outcome.Taken |> Option.exists (fun title -> List.contains title outcome.Wanted)

/// A turn that failed proves nothing about J1, and takes no job for J2. A line that takes two jobs is right with either:
/// play has one at a time until slice 5.
let marks (outcomes: Outcome list) : JobSets.Mark list =
    let failed = outcomes |> List.filter _.Error.IsSome
    let taken = outcomes |> List.filter wrong
    let agreed = outcomes |> List.filter (fun outcome -> not outcome.Wanted.IsEmpty)
    let counts = JobSets.eachRepeat _.Repeat right agreed

    [ { Name = "J1 no job taken but one agreed to"
        Passed = not outcomes.IsEmpty && taken.IsEmpty && failed.IsEmpty
        Found = $"{taken.Length} wrong, {failed.Length} failed turns, of {outcomes.Length}" }
      { Name = "J2 the job agreed to is taken, every repeat >= 3 in 4"
        Passed = not counts.IsEmpty && counts |> List.forall (fun (hits, total) -> JobSets.atLeast 0.75 hits total)
        Found = JobSets.shown counts } ]

/// `play` returns the page as recorded, the job taken and each job's answer.
let run
    (play: Choice -> int -> Task<Result<Page * string option * (string * bool) list, string>>)
    (repeats: int)
    (record: Outcome -> unit)
    (choices: Choice list)
    =
    [ for repeat in 1..repeats do
          for choice in choices -> repeat, choice ]
    |> Shared.inOrder (fun (repeat, choice) ->
        task {
            let clock = Diagnostics.Stopwatch.StartNew()
            let! played = play choice repeat

            let outcome =
                let empty =
                    { Key = choice.Key
                      Repeat = repeat
                      Offered = choice.Jobs |> List.map _.Title
                      Wanted = choice.Takes
                      Taken = None
                      Answers = []
                      Started = []
                      Error = None
                      Seconds = clock.Elapsed.TotalSeconds }

                match played with
                | Error error -> { empty with Error = Some error }
                | Ok(page, taken, answers) ->
                    { empty with
                        Taken = taken
                        Answers = answers
                        Started = JobSets.started page }

            record outcome
            return outcome
        })
