/// The sample jobs (#272, docs/design/jobs-place.md section 6): places with a trouble drawn for frozen towns. The sheets are
/// for readers who have not seen the design.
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
        /// The places drawn for it, by name. Empty: any place that suits its land, as in play.
        Places: string list
    }

type Set =
    {
        Seed: uint64
        /// A file of situations beside this one.
        Situations: string
        /// How many of a town's places get a job.
        Jobs: int
        /// Places that are not dealt: rules or words were made on their jobs.
        Spent: string list option
        Towns: Town list
    }

let load (path: string) : Set =
    File.ReadAllText path
    |> Json.deserialize<Set>
    |> Result.defaultWith (fun error -> failwith $"{path}: {error}")

let world (situation: SideQuestSet.Situation) = Evolve.fold Evolve.empty (SideQuestSet.opening situation)

/// Each town with its jobs, at the first `Jobs` of its places in the order that the seed gives. No place comes twice in a
/// set, nor two that are nearly the same.
let rolls (set: Set) (situations: SideQuestSet.Situation list) =
    set.Towns
    |> List.mapFold
        (fun dealt town ->
            let situation = situations |> List.find (fun known -> known.Key = town.Situation)
            let rng = Rng.forKey set.Seed 0 town.Situation

            let jobs =
                Places.places
                |> List.filter (fun place ->
                    (town.Places.IsEmpty || List.contains place.Name town.Places)
                    && not (set.Spent |> Option.exists (List.contains place.Name)))
                |> Jobs.places rng (Set.ofList town.Settings) Troubles.troubles
                |> Jobs.roll rng (dealt @ Jobs.taken (world situation)) set.Jobs

            (situation, jobs), dealt @ List.map Jobs.placeName jobs)
        []
    |> fst

let private told (roll: JobRoll) =
    Jobs.filled roll roll.Trouble.Title, Jobs.filled roll roll.Trouble.Goal, Jobs.filled roll roll.Trouble.Why

/// Page 0 with the job taken, as play takes one: its parts and its hook in the world, and the quest in the journal. `template`: any page, for the fields that do not matter here.
let opening (template: Page) (situation: SideQuestSet.Situation) (roll: JobRoll) : Page =
    let _, goal, why = told roll
    let setup = SideQuestSet.opening situation
    let world = Evolve.fold Evolve.empty setup

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          Healing = None
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let made, events =
        match Decide.applyOps context world (Jobs.parts world roll) with
        | made, events, [] -> made, events
        | _, _, rejected -> failwithf "%s: %A" situation.Key rejected

    let hook = Jobs.hook made (HookKey "h1") roll
    let taking = HooksSeeded(world.PartyLocation, 0, [ hook ]) :: SideQuests.take made 0 hook

    let pay =
        match SideQuests.gold made hook.Pay with
        | 0 -> "There is no pay in it."
        | gold -> $"The pay is {gold} gold for the party, when it is done."

    { template with
        Number = 0
        Input = ""
        Events = setup @ events @ taking
        Plotted = None
        Arced = None
        Chronicle = None
        Summary = $"{situation.``Story so far``} {roll.Asker} has asked them for help: {goal}"
        Narration =
            $"{situation.``Story so far``} They are at {situation.Place.Name} now. {situation.Place.Description} {roll.Asker} has just asked them for help. \"{goal}\" {why} {pay} They have said yes." }

/// The first turn is written for every story: whether the party goes is not what the samples test.
let firstLine (roll: JobRoll) = $"We set out for the {roll.Place.Name} at once, and go in."

let private offer (situation: SideQuestSet.Situation) (roll: JobRoll) =
    let title, goal, why = told roll

    [ $"**{title}**, asked by {roll.Asker}, {roll.Trouble.Asker.Look}, at {situation.Place.Name}"
      ""
      $"> {goal}"
      $"> Why: {why}"
      $"> Pay: {roll.Trouble.Pay}" ]

let private facts (roll: JobRoll) =
    let text = Jobs.filled roll

    [ $"- Place: {Jobs.placeName roll}. {roll.Place.See}"
      $"- There: {roll.First}, {roll.Trouble.First.Who.Look}. Wants: {text roll.Trouble.First.Wants}"
      $"- There: {roll.Second}, {roll.Trouble.Second.Who.Look}. Wants: {text roll.Trouble.Second.Wants}"
      match roll.Trouble.Thing with
      | Some(thing, _) -> $"- About: {thing}"
      | None -> ()
      $"- What is so: {text roll.Trouble.Really}"
      $"- What shows it: {text roll.Trouble.Shown}" ]

/// Every job, by its key: the offers alone, or with what only the game master knows after each.
let sheet (withFacts: bool) (jobs: (string * SideQuestSet.Situation * JobRoll) list) =
    [ for key, situation, roll in jobs do
          $"## {key}"
          ""
          yield! offer situation roll
          ""

          if withFacts then
              $"The town: {situation.Place.Description}"
              ""
              "What only the game master knows:"
              ""
              yield! facts roll
              "" ]
    |> String.concat "\n"

/// What the game did about the job on a page, for the reader.
let private marks (roll: JobRoll) (before: World) (page: Page) =
    let quest = before.Hooks |> List.tryPick _.Taken |> Option.map fst
    let promiser id = before.Promises |> List.tryFind (fun promise -> promise.Id = id) |> Option.map _.From
    let name who = before.Characters.TryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)

    Evolve.pageEvents page
    |> List.choose (fun event ->
        match event with
        | QuestEnded(ended, status) when Some ended = quest -> Some $"[The game ended the job here: {status}]"
        | PromiseMade promise when name promise.From = roll.Asker ->
            Some $"[The game wrote down that {roll.Asker} owes the party {promise.Amount} gold]"
        | PromiseKept id when promiser id |> Option.exists (name >> (=) roll.Asker) ->
            Some $"[The game wrote down that {roll.Asker} has paid]"
        | GoldChanged(who, gold) when List.contains who before.Party -> Some $"[{name who}: {gold} gold]"
        | _ -> None)

/// One played job as a player reads it: the offer and its pages. The facts are in `factSheet`, for afterwards.
let storySheet (situation: SideQuestSet.Situation) (roll: JobRoll) (pages: Page list) =
    let worlds = Evolve.empty :: Pacing.worldsOf pages |> List.truncate pages.Length

    [ $"## {situation.Key}"
      ""
      yield! offer situation roll
      ""
      for before, page in List.zip worlds pages do
          if page.Number > 0 then
              $"**Page {page.Number}.** The player: *{page.Input}*"
              ""
              page.Narration
              ""

              for mark in marks roll before page do
                  mark
                  "" ]
    |> String.concat "\n"

/// The facts of each played job, by its town's key.
let factSheet (jobs: (SideQuestSet.Situation * JobRoll) list) =
    [ for situation, roll in jobs do
          $"## {situation.Key}"
          ""
          "What only the game master knows:"
          ""
          yield! facts roll
          "" ]
    |> String.concat "\n"
