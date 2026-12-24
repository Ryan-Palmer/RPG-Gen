/// The sample jobs (#272, docs/design/jobs.md section 6): two jobs rolled for each of ten frozen towns, worded by the
/// model, and the first of each town played for a few pages. The sheets are for readers who have not seen the design.
module RPGGen.Eval.JobSamples

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Town =
    {
        /// A key of `situations.json`.
        Situation: string
        Tasks: JobTask list
    }

type Set = { seed: uint64; towns: Town list }

let load (path: string) : Set =
    File.ReadAllText path
    |> Json.deserialize<Set>
    |> Result.defaultWith (fun error -> failwith $"{path}: {error}")

/// The town's jobs, the same on every run.
let rolls (seed: uint64) (world: World) (town: Town) =
    let givers =
        World.present world
        |> List.filter (fun person -> person.Kind = NonPlayer && person.Attitude <> Hostile)
        |> List.map _.Id

    Jobs.rollAll (Rng.forKey seed 0 town.Situation) Jobs.rows (JobStep.taken world) givers town.Tasks

/// One rolled job and its words. `Tries`: what each call wrote, kept so that a refusal can be read.
type Worded =
    {
        Situation: string
        /// Its place among the town's jobs, from 1.
        Number: int
        Roll: JobRoll
        Job: JobDraft.Job option
        Tries: Result<JobDraft.Job, string> list
        Error: string option
        Seconds: float
    }

/// Page 0 with the job taken: its parts in the world, the quest in the journal, and what the page's note says of the
/// person there. `template`: any page, for the fields that do not matter here.
let opening (template: Page) (situation: SideQuestSet.Situation) (roll: JobRoll) (job: JobDraft.Job) : Page =
    let setup = SideQuestSet.opening situation
    let world = Evolve.fold Evolve.empty setup

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let made, events =
        match Decide.applyOps context world (Jobs.parts world roll job) with
        | made, events, [] -> made, events
        | _, _, rejected -> failwithf "%s: %A" situation.Key rejected

    let hidden =
        match job.Hidden with
        | Some truth when truth.Trim() <> "" -> $" What the party does not know yet: {truth.Trim()}"
        | _ -> ""

    // Whoever is at the place, a hunted creature apart, knows it: the note shows it only when they are with the party.
    let agendas =
        made.Characters
        |> Map.filter (fun id who -> not (world.Characters.ContainsKey id) && who.Attitude <> Hostile)
        |> Map.map (fun _ who ->
            if StoryArc.sameName who.Name job.PersonName then job.PersonWants.Trim() + hidden else hidden.Trim())
        |> Map.filter (fun _ line -> line <> "")

    let giver = world.Characters[roll.Giver].Name

    { template with
        Number = 0
        Input = ""
        Events =
            setup
            @ events
            @ [ QuestStarted
                    { Id = QuestId(Slug.ofName job.Title)
                      Title = job.Title
                      Goal = job.Goal
                      Notes = [ $"Asked by {giver}, at {situation.Place.Name}. {job.Why}" ]
                      Status = Active }
                NotebookUpdated
                    { DmNotebook.Empty with
                        Agendas = agendas } ]
        Summary = $"{situation.``Story so far``} {giver} has asked them for help: {job.Goal}"
        Narration =
            $"{situation.``Story so far``} They are at {situation.Place.Name} now. {situation.Place.Description} {giver} has just asked them for help. \"{job.Goal}\" {job.Why}" }

/// The first turn is written for every story: whether the party goes is not what the samples test.
let firstLine (job: JobDraft.Job) = $"We take the job. We set out for {job.PlaceName} at once, and go in."

let private offer (situation: SideQuestSet.Situation) (world: World) (roll: JobRoll) (job: JobDraft.Job) =
    [ $"**{job.Title}**, asked by {world.Characters[roll.Giver].Name}, {world.Characters[roll.Giver].Concept}, at {situation.Place.Name}"
      ""
      $"> {job.Goal}"
      $"> Why: {job.Why}"
      $"> Pay: {roll.Pay}" ]

let private facts (roll: JobRoll) (job: JobDraft.Job) =
    [ $"- Place: {job.PlaceName} ({job.Kind}). {job.PlaceLook}"
      $"- There: {job.PersonName}. {job.PersonLook} Wants: {job.PersonWants}"
      match job.Object with
      | Some about -> $"- About: {about.Name}. {about.Look}"
      | None -> ()
      $"""- Hidden: {job.Hidden |> Option.defaultValue "nothing"}""" ]

/// Every worded job, the offer first and what only the game master knows after it.
let wordsSheet (situations: SideQuestSet.Situation list) (outcomes: Worded list) =
    [ "# The jobs as offered"
      ""
      for outcome in outcomes do
          let situation = situations |> List.find (fun known -> known.Key = outcome.Situation)
          let world = Evolve.fold Evolve.empty (SideQuestSet.opening situation)

          match outcome.Job with
          | Some job ->
              $"## {outcome.Situation}-{outcome.Number}"
              ""
              yield! offer situation world outcome.Roll job
              ""
              "What only the game master knows:"
              ""
              yield! facts outcome.Roll job
              ""
          | None -> () ]
    |> String.concat "\n"

/// One played job: the offer and its pages, then the facts.
let storySheet (situation: SideQuestSet.Situation) (roll: JobRoll) (job: JobDraft.Job) (pages: Page list) =
    let world = Evolve.fold Evolve.empty (SideQuestSet.opening situation)

    [ $"## {situation.Key}"
      ""
      yield! offer situation world roll job
      ""
      for page in pages do
          if page.Number > 0 then
              $"**Page {page.Number}.** The player: *{page.Input}*"
              ""
              page.Narration
              ""

              for event in Evolve.pageEvents page do
                  match event with
                  | QuestEnded(_, status) ->
                      $"[The game ended the job here: {status}]"
                      ""
                  | _ -> ()
      "What only the game master knows:"
      ""
      yield! facts roll job
      "" ]
    |> String.concat "\n"
