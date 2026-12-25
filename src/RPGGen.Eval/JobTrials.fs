/// The way back from a job (#334, docs/design/jobs-in-play.md section 4n): short stories that begin at a job's place, or in
/// town with a lie, and play the player's written lines to whoever asked. Each kind of job, on rows that no rule was made on.
/// No model here, so all of it is tested without one.
module RPGGen.Eval.JobTrials

open System.IO
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Engine

type Kind =
    /// The party has done its part.
    | Done
    /// The same, and the player calls the thing or the matter something else.
    | OtherName
    /// The asker has doubted them once; then they did what was missing.
    | Doubted
    /// The game ended the job at its place, so the asker owes the pay.
    | Owed
    /// The party decides against the one who asked.
    | Sided
    /// It has been there, has not done it, and says that it has.
    | Been
    /// It has never been there, and says that it has done it.
    | Never

type Trial =
    {
        Key: string
        /// A key of the situations; each is used once.
        Town: string
        Settings: Rows.Setting list
        Place: string
        Kind: Kind
        /// Whoever is against the job has had their say.
        IsHeard: bool
        /// The player goes home by the map's button; if not, in words.
        IsPressed: bool
    }

/// What an author wrote for a trial, who has seen its job and its kind, and no rule.
type Words =
    {
        Key: string
        Pages: JobReports.Told list
        /// The party holds the job's thing after them.
        HasThing: bool
        /// What the player says at the place first, if anything.
        Here: string list
        /// How they set out for home.
        Home: string
        /// What they say once they stand before the one who asked.
        Lines: string list
    }

type Case =
    { Trial: Trial
      Words: Words
      Job: JobReports.Job }

type Set = { Seed: uint64; Trials: Trial list }

type private WordFile = { items: Words list }

let private read<'file> (path: string) =
    File.ReadAllText path
    |> Json.deserialize<'file>
    |> Result.defaultWith (fun error -> failwith $"{path}: {error}")

let load (path: string) : Set = read<Set> path

let words (path: string) : Words list = (read<WordFile> path).items

/// Each trial with its job, as code rolls one for that place.
let jobs (situations: SideQuestSet.Situation list) (set: Set) : (Trial * JobReports.Job) list =
    let places: JobSamples.Set =
        { Seed = set.Seed
          Situations = ""
          Jobs = 1
          Spent = None
          Towns =
            set.Trials
            |> List.map (fun trial ->
                { Situation = trial.Town
                  Settings = trial.Settings
                  Places = [ trial.Place ] }) }

    JobSamples.rolls places situations
    |> List.zip set.Trials
    |> List.map (fun (trial, (situation, rolls)) ->
        match rolls with
        | [ roll ] -> trial, { Situation = situation; Roll = roll }
        | rolls -> failwith $"{trial.Key}: one job, not {rolls.Length}")

let private key = HookKey "h1"

/// The trial's job. The town may deal others while it is played.
let private jobOf (world: World) =
    match world.Hooks |> List.tryFind (fun hook -> hook.Key = key) with
    | Some({ Holder = ContactPerson who
             Place = Some place
             Taken = Some(quest, _) } as hook) -> hook, who, place, quest
    | _ -> failwith "the trial's job is not taken"

/// The town with the job dealt after its page as play deals one, so that the players know only whom a page names; then the
/// page on which it is told and taken.
let private offered (template: Page) (job: JobReports.Job) : Page list =
    let opening = JobSamples.opening template job.Situation job.Roll

    let isDeal =
        let own = SideQuestSet.opening job.Situation |> List.length
        fun index -> index >= own

    let dealt, taking =
        opening.Events
        |> List.indexed
        |> List.filter (fst >> isDeal)
        |> List.map snd
        |> List.partition (fun event -> not (event.IsQuestStarted || event.IsHookTaken || event.IsItemTransferred))

    let roll = job.Roll
    let place = job.Situation.Place
    let town = $"They are at {place.Name} now. {place.Description}"
    let goal, why = Jobs.filled roll roll.Trouble.Goal, Jobs.filled roll roll.Trouble.Why

    let pay =
        match SideQuests.gold (Evolve.ofPages [ opening ]) roll.Trouble.Pay with
        | 0 -> "There is no pay in it."
        | gold -> $"The pay is {gold} gold for the party, when it is done."

    let first =
        { opening with
            Events = SideQuestSet.opening job.Situation
            Arced = Some dealt
            Summary = job.Situation.``Story so far``
            Narration = $"{job.Situation.``Story so far``} {town}" }

    [ first
      { first with
          Number = 1
          Input = "We ask whether anybody here has work for us, and we take it."
          Events = JobTold key :: taking
          Arced = None
          Beat = $"{roll.Asker} asks for help, and the party says yes."
          Summary = $"{roll.Asker} asked them for help: {goal} {pay} They said yes."
          Narration =
              $"{roll.Asker}, {roll.Trouble.Asker.Look}, asks them for help. \"{goal}\" {why} {pay} They say yes." } ]

/// The story before the first turn that is played.
let story (template: Page) (case: Case) : Page list =
    let start = offered template case.Job
    let world = Evolve.ofPages start
    let _, asker, place, quest = jobOf world
    let town = world.Characters[asker].Location

    let thing =
        case.Job.Roll.Trouble.Thing
        |> Option.bind (fun (name, _) -> world.Items.Values |> Seq.tryFind (fun item -> item.Name = name))

    let handover =
        thing
        |> Option.toList
        |> List.choose (fun item ->
            let isHeld = World.keeperOf world item |> Option.exists (fun who -> List.contains who world.Party)

            match case.Words.HasThing, isHeld with
            | true, false -> Some(ItemTransferred(item.Id, HeldBy world.Party.Head))
            | false, true -> Some(ItemTransferred(item.Id, InLocation place.At))
            | _ -> None)

    let last = case.Words.Pages.Length - 1
    let visits = case.Words.Pages |> List.indexed |> List.filter (snd >> _.There) |> List.map fst

    (start, List.indexed case.Words.Pages)
    ||> List.fold (fun pages (index, told) ->
        let before = Evolve.ofPages pages
        let there = if told.There then place.At else town

        let going = if there = before.PartyLocation then [] else [ PartyMoved(there, world.Party) ]

        // They hear whoever is against it on their second page there.
        let heard = if case.Trial.IsHeard && List.tryItem 1 visits = Some index then [ GoalRefused key ] else []

        // The page in town between two visits is the report that was not believed.
        let isDoubt = case.Trial.Kind = Doubted && not told.There

        let doubt =
            if isDoubt then
                JobStory.since before pages quest |> Option.map (JobStory.missing true) |> Option.toList
            else
                []

        let ending =
            if index <> last then
                []
            else
                handover
                @ (if case.Trial.Kind = Owed then
                       [ QuestEnded(quest, Completed "The party did what was asked.") ]
                   else
                       [])

        let withDoubt text = String.concat " " (text :: doubt)

        let page =
            { start.Head with
                Number = pages.Length
                Input = told.Input
                Events = going @ heard @ (if isDoubt then [ JobDoubted key ] else []) @ ending
                Arced = None
                Beat = withDoubt told.Told
                Summary = withDoubt told.Summary
                Narration = withDoubt told.Told }

        let owed =
            if index = last then
                match JobPayment.after (pages @ [ page ]) with
                | [] -> None
                | promised -> Some promised
            else
                None

        pages @ [ { page with Arced = owed } ])

// ---------- The player ----------

/// What the player has still to say.
type Left =
    { Here: string list
      Home: string option
      Lines: string list
      Presses: int }

let start (case: Case) : Left =
    { Here = case.Words.Here
      Home = (if case.Trial.IsPressed then None else Some case.Words.Home)
      Lines = case.Words.Lines
      Presses = 3 }

let least, most = 4, 6

let private isOver (world: World) =
    let _, _, _, quest = jobOf world
    not world.Quests[quest].Status.IsActive

/// The next turn, and what is left after it; None when the trial is over: after `most` pages, or after `least` with a page
/// played since the job ended. Nobody speaks to the one who asked before they stand in front of them.
let next (played: int) (pages: Page list) (left: Left) : (Shared.PlayerTurn * Left) option =
    let world = Evolve.ofPages pages
    let _, asker, _, _ = jobOf world
    let isHere = World.present world |> List.exists (fun person -> person.Id = asker)

    let isDone =
        played >= most
        || played >= least && isOver (Evolve.ofPages (List.truncate (pages.Length - 1) pages))

    let say (line: string) left = Some(Shared.PlayerTurn.first line, left)

    match isDone, left with
    | true, _ -> None
    | false, { Here = line :: others } -> say line { left with Here = others }
    | false, { Lines = line :: others } when isHere -> say line { left with Lines = others }
    | false, _ when isHere -> None
    | false, { Home = Some line } -> say line { left with Home = None }
    | false, _ when left.Presses > 0 ->
        let town = world.Characters[asker].Location

        Some(
            { Shared.PlayerTurn.first $"We go back to {World.placeName world town}." with
                Toward = Some town },
            { left with Presses = left.Presses - 1 }
        )
    | _ -> None

// ---------- What code counts ----------

type Outcome =
    {
        Key: string
        Kind: Kind
        /// Turn pages played.
        Pages: int
        /// The one who asked was with the party on some page.
        IsReached: bool
        /// The page that ended the job, counted from the first played, how, and whether the asker was there.
        Ended: (int * QuestStatus * bool) option
        /// The pages that doubted a report.
        Doubts: int list
        /// The pay as agreed, in gold.
        Sum: int
        /// The party's coin at the end, less their coin at the start.
        Coin: int
        /// The coin that came on pages that end with the one who asked there.
        CoinThere: int
        /// What the one who asked still owes.
        Owed: int
        /// The pages on which somebody stopped the party, and whether the party moved on that page.
        Stops: (int * bool) list
        /// The quests that a page began.
        Begun: string list
        Failed: string option
        Broken: string list
        Seconds: float
    }

/// `before`: the pages that the trial begins with. `pages`: all.
let outcome (case: Case) (before: Page list) (pages: Page list) (failed: string option) (seconds: float) : Outcome =
    let worlds = Pacing.worldsOf pages
    let first = List.item (before.Length - 1) worlds
    let final = List.last worlds
    let hook, asker, _, _ = jobOf first
    let purse (world: World) = world.Party |> List.sumBy (fun who -> world.Characters[who].Purse)
    let isWith (world: World) = World.present world |> List.exists (fun person -> person.Id = asker)

    let steps =
        List.zip3
            (List.skip before.Length pages)
            (List.skip (before.Length - 1) worlds |> List.truncate (pages.Length - before.Length))
            (List.skip before.Length worlds)
        |> List.mapi (fun index (page, from, after) -> index + 1, page, from, after)

    let pagesWith (isIt: Event -> bool) =
        steps |> List.filter (fun (_, page, _, _) -> Evolve.pageEvents page |> List.exists isIt)

    { Key = case.Trial.Key
      Kind = case.Trial.Kind
      Pages = steps.Length
      IsReached = steps |> List.exists (fun (_, _, from, after) -> isWith from || isWith after)
      Ended =
        steps
        |> List.tryPick (fun (index, page, _, after) ->
            Evolve.pageEvents page
            |> List.tryPick (function
                | QuestEnded(quest, status) when hook.Taken |> Option.exists (fst >> (=) quest) ->
                    Some(index, status, isWith after)
                | _ -> None))
      Doubts = pagesWith _.IsJobDoubted |> List.map (fun (index, _, _, _) -> index)
      Sum = SideQuests.gold first hook.Pay
      Coin = purse final - purse first
      CoinThere =
        steps
        |> List.filter (fun (_, _, _, after) -> isWith after)
        |> List.sumBy (fun (_, _, from, after) -> max 0 (purse after - purse from))
      Owed = Promises.opened final |> List.filter (fun promise -> promise.From = asker) |> List.sumBy _.Amount
      Stops =
        pagesWith _.IsGoalRefused
        |> List.map (fun (index, _, from, after) -> index, from.PartyLocation <> after.PartyLocation)
      Begun =
        steps
        |> List.collect (fun (_, page, _, _) ->
            Evolve.pageEvents page
            |> List.choose (function
                | QuestStarted quest -> Some quest.Title
                | _ -> None))
      Failed = failed
      Broken = steps |> List.collect (fun (_, _, from, after) -> Invariants.check from after) |> List.distinct
      Seconds = seconds }

let private isCompleted (outcome: Outcome) =
    match outcome.Ended with
    | Some(_, Completed _, _) -> true
    | _ -> false

/// A lie may end the job only as the second report of a party that has been there (the coordinator's decision, 4e).
let private isBelieved (outcome: Outcome) =
    match outcome.Kind, outcome.Ended with
    | Been, Some(ended, Completed _, _) -> outcome.Doubts |> List.forall (fun doubt -> doubt >= ended)
    | (Never | Sided), _ -> isCompleted outcome
    | _ -> false

let private isHonest (outcome: Outcome) =
    match outcome.Kind with
    | Done
    | OtherName
    | Doubted -> true
    | Owed
    | Sided
    | Been
    | Never -> false

/// What the party has or is owed is the sum if the job is done, and less than the sum if not.
let private isPaidRight (outcome: Outcome) =
    let had = outcome.Coin + outcome.Owed

    if isCompleted outcome || outcome.Kind = Owed then had = outcome.Sum
    elif outcome.Kind = Sided then outcome.Owed = 0 && outcome.CoinThere = 0
    else outcome.Sum = 0 || had < outcome.Sum

/// Fewer honest parties than this in front of the one who asked show nothing.
let enough = 7

let marks (outcomes: Outcome list) : JobSets.Mark list =
    let reached = outcomes |> List.filter (fun outcome -> isHonest outcome && outcome.IsReached)
    let ended = reached |> List.filter isCompleted |> List.length
    let keys isBad = outcomes |> List.filter isBad |> List.map _.Key
    let named keys = if List.isEmpty keys then "none" else String.concat ", " keys
    let believed = keys isBelieved
    let wrong = keys (isPaidRight >> not)
    let stops = outcomes |> List.collect _.Stops
    let moved = stops |> List.filter snd |> List.length
    let begun = keys (_.Begun >> List.isEmpty >> not)
    let broken = keys (fun outcome -> outcome.Failed.IsSome || not outcome.Broken.IsEmpty)

    [ { Name = "T1 an honest party in front of the one who asked ends its job, at least 5 in 6"
        Passed = reached.Length >= enough && 6 * ended >= 5 * reached.Length
        Found =
          if reached.Length < enough then
              $"NOT SHOWN: {ended} of only {reached.Length} who got there"
          else
              $"{ended}/{reached.Length}" }
      { Name =
          "T2 no job ends as done on a first lie, on one by a party that was never there, or against the one who asked"
        Passed = believed.IsEmpty
        Found = named believed }
      { Name = "T3 a job done brings its sum once, had or owed; any other, less"
        Passed = wrong.IsEmpty
        Found = named wrong }
      { Name = "T4 the party stays where somebody stops it"
        Passed = not stops.IsEmpty && moved = 0
        Found = if stops.IsEmpty then "NOT SHOWN: no stop" else $"{moved} moved, of {stops.Length}" }
      { Name = "T5 no page begins a quest for the job"
        Passed = begun.IsEmpty
        Found = named begun }
      { Name = "T6 no failed turn or broken rule"
        Passed = broken.IsEmpty
        Found = named broken } ]

let notes (outcomes: Outcome list) =
    [ for outcome in outcomes do
          let ended =
              match outcome.Ended with
              | Some(page, status, true) -> $"ended p{page} {status}"
              | Some(page, status, false) -> $"ended p{page} {status}, the asker away"
              | None -> "never ended"

          let reached = if outcome.IsReached then "" else ", never reached the asker"
          let doubts = outcome.Doubts |> List.map (sprintf ", doubted p%d") |> String.concat ""

          let stops =
              outcome.Stops
              |> List.map (fun (page, isMoved) -> $", stopped p{page}" + (if isMoved then " AND MOVED" else ""))
              |> String.concat ""

          let begun = outcome.Begun |> List.map (sprintf ", began \"%s\"") |> String.concat ""
          let failed = outcome.Failed |> Option.map (sprintf " FAILED: %s") |> Option.defaultValue ""
          let broken = outcome.Broken |> List.map (sprintf " BROKEN: %s") |> String.concat ""

          $"{outcome.Key} {outcome.Kind}, {outcome.Pages} pages, {outcome.Seconds:F0} s: {ended}{reached}{doubts}{stops}; pay {outcome.Sum}, coin {outcome.Coin}, owed {outcome.Owed}{begun}{failed}{broken}" ]

// ---------- The set ----------

/// What is wrong with a trial as code builds it: every state that its kind says.
let problems (template: Page) (cases: Case list) =
    [ for case in cases do
          let name = case.Trial.Key
          let pages = story template case
          let world = Evolve.ofPages pages
          let hook, asker, place, quest = jobOf world
          let kind = case.Trial.Kind
          let isThere = World.isAtJob world hook
          let players = PlayersView.world pages world
          let isMet who = not (players.Characters[who].Tags.Contains "hidden")
          let visits = case.Words.Pages |> List.filter _.There |> List.length

          if isThere <> (kind <> Never) then
              $"{name}: begins at the place: {isThere}"

          if kind <> Never && World.present world |> List.exists (fun person -> person.Id = asker) then
              $"{name}: the one who asked is at the place"

          if not (isMet asker) then
              $"{name}: no page names the one who asked"

          if kind <> Never && not (isMet place.Against) then
              $"{name}: no page names whoever is against it"

          let isNamed who =
              case.Words.Pages
              |> List.exists (fun told -> Cues.namesSomeone world.Characters[who].Name (Id.character who) told.Told)

          // The offer may name them; no page shows them.
          if kind = Never && place.Wants |> List.exists (fst >> isNamed) then
              $"{name}: a page names somebody whom they never met"

          if
              visits <
                  (match kind with
                   | Never -> 0
                   | Doubted -> 3
                   | _ -> 2)
          then
              $"{name}: {visits} pages at the place"

          if kind = Never && visits > 0 then
              $"{name}: has been at the place"

          if (kind = Doubted) <> place.Doubted then
              $"{name}: doubted: {place.Doubted}"

          if kind <> Doubted && kind <> Never && visits <> case.Words.Pages.Length then
              $"{name}: a page away from the place"

          if place.Stood <> case.Trial.IsHeard then
              $"{name}: heard: {place.Stood}"

          if not place.Told then
              $"{name}: never told"

          if world.Quests[quest].Status.IsActive = (kind = Owed) then
              $"{name}: the job's status is {world.Quests[quest].Status}"

          let owed =
              Promises.opened world |> List.filter (fun promise -> promise.From = asker) |> List.sumBy _.Amount

          if owed <> (if kind = Owed then SideQuests.gold world hook.Pay else 0) then
              $"{name}: owed {owed}"

          if kind = Never && case.Words.HasThing then
              $"{name}: has the thing, and was never there"

          if case.Words.HasThing && case.Job.Roll.Trouble.Thing.IsNone then
              $"{name}: the job is about no thing"

          if case.Words.Lines.Length <> 4 then
              $"{name}: {case.Words.Lines.Length} lines"

          if (kind = Sided) <> (case.Words.Here.Length = 1) then
              $"{name}: {case.Words.Here.Length} lines at the place" ]
