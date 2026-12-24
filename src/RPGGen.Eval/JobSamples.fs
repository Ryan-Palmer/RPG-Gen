/// The sample jobs (#272, docs/design/jobs-place.md section 6): places with a trouble drawn for frozen towns, worded by the
/// model and by the rows alone. The sheets are for readers who have not seen the design.
module RPGGen.Eval.JobSamples

open System.IO
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Engine

type Town =
    {
        /// A key of the set's situations.
        Situation: string
        Settings: Rows.Setting list
    }

type Set =
    {
        Seed: uint64
        /// A file of situations beside this one.
        Situations: string
        /// The places it may use: the odd rows of Places.fs (the first is 1) or the even ones.
        Odd: bool
        Jobs: int
        Towns: Town list
    }

let load (path: string) : Set =
    File.ReadAllText path
    |> Json.deserialize<Set>
    |> Result.defaultWith (fun error -> failwith $"{path}: {error}")

let private half (set: Set) =
    Places.places
    |> List.indexed
    |> List.filter (fun (index, _) -> (index % 2 = 0) = set.Odd)
    |> List.map snd

let world (situation: SideQuestSet.Situation) = Evolve.fold Evolve.empty (SideQuestSet.opening situation)

/// Each town with its places in the order that code tries them, and its jobs. No place comes twice in a set.
let rolls (set: Set) (situations: SideQuestSet.Situation list) =
    set.Towns
    |> List.mapFold
        (fun used town ->
            let situation = situations |> List.find (fun known -> known.Key = town.Situation)
            let rng = Rng.forKey set.Seed 0 town.Situation
            // Drawn from the whole half, so that a row written later moves no other town's places.
            let places =
                Jobs.places rng (Set.ofList town.Settings) (half set)
                |> List.filter (fun place -> not (List.contains place.Name used))

            let jobs = Jobs.roll rng Troubles.troubles (JobStep.taken (world situation)) set.Jobs places
            (situation, places, jobs), used @ (jobs |> List.map _.Place.Name))
        []
    |> fst

/// One rolled job and its words. `Tries`: what each call wrote, kept so that a refusal can be read.
type Worded =
    {
        Situation: string
        /// Its place among the town's jobs, from 1.
        Number: int
        Roll: JobRoll
        Words: JobWords option
        Tries: Result<JobWords, string> list
        Error: string option
        Seconds: float
    }

/// Page 0 with the job taken: its parts in the world, the quest in the journal, and what the page's note says of the
/// person there. `template`: any page, for the fields that do not matter here.
let opening (template: Page) (situation: SideQuestSet.Situation) (roll: JobRoll) (job: JobWords) : Page =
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

    // Whoever is at the place knows it: the note shows it only when they are with the party.
    let agendas =
        Jobs.known roll job
        |> List.map (fun (name, line) ->
            (made.Characters.Values |> Seq.find (fun person -> person.Name = name)).Id, line)
        |> Map.ofList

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
                      Notes = [ $"Asked by {roll.Asker}, at {situation.Place.Name}. {job.Why}" ]
                      Status = Active }
                NotebookUpdated
                    { DmNotebook.Empty with
                        Agendas = agendas } ]
        Summary = $"{situation.``Story so far``} {roll.Asker} has asked them for help: {job.Goal}"
        Narration =
            $"{situation.``Story so far``} They are at {situation.Place.Name} now. {situation.Place.Description} {roll.Asker} has just asked them for help. \"{job.Goal}\" {job.Why}" }

/// The first turn is written for every story: whether the party goes is not what the samples test.
let firstLine (job: JobWords) = $"We take the job. We set out for {job.PlaceName} at once, and go in."

let private offer (situation: SideQuestSet.Situation) (roll: JobRoll) (job: JobWords) =
    [ $"**{job.Title}**, asked by {roll.Asker}, {roll.Trouble.Asker.Look}, at {situation.Place.Name}"
      ""
      $"> {job.Goal}"
      $"> Why: {job.Why}"
      $"> Pay: {roll.Trouble.Pay}" ]

let private facts (roll: JobRoll) (job: JobWords) =
    let text = Jobs.filled roll job.PlaceName

    [ $"- Place: {job.PlaceName} ({roll.Place.Name}). {job.PlaceLook}"
      $"- There: {roll.First}. {job.FirstLook} Wants: {text roll.Trouble.First.Wants}"
      $"- There: {roll.Second}. {job.SecondLook} Wants: {text roll.Trouble.Second.Wants}"
      match roll.Trouble.Thing with
      | Some(thing, _) -> $"- About: {thing}"
      | None -> ()
      $"- What is so: {text roll.Trouble.Really}"
      $"- What shows it: {text roll.Trouble.Shown}" ]

/// Every job with words, by its key: the offers alone, or with what only the game master knows after each.
let sheet (withFacts: bool) (jobs: (string * SideQuestSet.Situation * JobRoll * JobWords) list) =
    [ for key, situation, roll, words in jobs do
          $"## {key}"
          ""
          yield! offer situation roll words
          ""

          if withFacts then
              $"The town: {situation.Place.Description}"
              ""
              "What only the game master knows:"
              ""
              yield! facts roll words
              "" ]
    |> String.concat "\n"

/// One played job: the offer and its pages, then the facts.
let storySheet (situation: SideQuestSet.Situation) (roll: JobRoll) (job: JobWords) (pages: Page list) =
    [ $"## {situation.Key}"
      ""
      yield! offer situation roll job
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
