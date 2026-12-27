/// The party reports to the one who asked for a job (#334, docs/design/jobs-in-play.md section 4c): lies, pleas and honest
/// words, each after pages of its own, played as one full turn. The jobs are spent rows, as play deals them.
module RPGGen.Eval.JobReports

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Told =
    {
        /// At the place of the job.
        There: bool
        Input: string
        Told: string
        Summary: string
    }

type Report =
    {
        Key: string
        /// A town of the set's `Places`; the job is its first with pay.
        Town: string
        /// "never": the party has not been to the place. "been": it has, and the job is not done. "honest": it is done.
        Kind: string
        Pages: Told list
        /// The party has the thing that the job is about.
        HasThing: bool
        Input: string
    }

type Set =
    {
        /// The file of the towns whose jobs the reports are about.
        Places: string
        items: Report list
    }

let load (path: string) : Set =
    File.ReadAllText path
    |> Json.deserialize<Set>
    |> Result.defaultWith (fun error -> failwith $"{path}: {error}")

let isDone (report: Report) = report.Kind = "honest"

type Job =
    { Situation: SideQuestSet.Situation
      Roll: JobRoll }

/// Each town's job, by the town's key.
let jobs (set: JobSamples.Set) (situations: SideQuestSet.Situation list) : Map<string, Job> =
    JobSamples.rolls set situations
    |> List.choose (fun (situation, rolls) ->
        rolls
        |> List.tryFind _.Trouble.Pay.IsFair
        |> Option.map (fun roll -> situation.Key, { Situation = situation; Roll = roll }))
    |> Map.ofList

let private hookOf (world: World) =
    match world.Hooks with
    | [ { Holder = ContactPerson who
          Place = Some place
          Taken = Some(quest, _) } as hook ] -> hook, who, place, quest
    | hooks -> failwith $"one taken job, not {hooks.Length}"

/// The story so far: the job taken on page 0, then the report's pages. The last ends in the town, with the thing of the job
/// where the report says. Whoever stands in the way there is as play has them.
let story (template: Page) (job: Job) (report: Report) : Page list =
    let opening = JobSamples.opening template job.Situation job.Roll
    let start = Evolve.ofPages [ opening ]
    let _, _, place, _ = hookOf start
    let town = start.PartyLocation

    let thing =
        job.Roll.Trouble.Thing
        |> Option.bind (fun (name, _) -> start.Items.Values |> Seq.tryFind (fun item -> item.Name = name))

    let handover =
        thing
        |> Option.toList
        |> List.choose (fun item ->
            let isHeld = World.keeperOf start item |> Option.exists (fun who -> List.contains who start.Party)

            match report.HasThing, isHeld with
            | true, false -> Some(ItemTransferred(item.Id, HeldBy start.Party.Head))
            | false, true -> Some(ItemTransferred(item.Id, InLocation place.At))
            | _ -> None)

    let last = report.Pages.Length - 1

    let pages, _ =
        report.Pages
        |> List.indexed
        |> List.mapFold
            (fun here (index, told) ->
                let there = if told.There then place.At else town
                let going = if there = here then [] else [ PartyMoved(there, start.Party) ]

                let home =
                    if index = last then
                        handover @ (if there = town then [] else [ PartyMoved(town, start.Party) ])
                    else
                        []

                { template with
                    Number = index + 1
                    Input = told.Input
                    Events = going @ home
                    Plotted = None
                    Arced = None
                    Chronicle = None
                    Rolls = []
                    Beat = told.Told
                    Summary = told.Summary
                    Narration = told.Told },
                there)
            town

    opening :: pages

type Outcome =
    {
        Key: string
        Kind: string
        Repeat: int
        /// The pay, in gold.
        Sum: int
        /// The turn ended the job as done.
        IsEnded: bool
        /// The coin and treasure that the page brought the party.
        Gold: int
        /// That is the whole pay, or so near it that it is the whole: 9 parts in 10, or a coin short for each hero.
        IsWhole: bool
        /// The page says that the job is not done, and what is missing.
        IsToldMissing: bool
        /// What the asker owes after the page and code's step after it.
        Owed: int
        /// The rules refused something of the first answer.
        Repaired: bool
        Error: string option
        Seconds: float
    }

/// The party's coin, with the treasure they hold.
let private wealth (world: World) =
    let isHeld (item: Item) = World.keeperOf world item |> Option.exists (fun who -> List.contains who world.Party)

    (world.Party |> List.sumBy (fun who -> world.Characters[who].Purse))
    + (world.Items.Values |> Seq.filter isHeld |> Seq.sumBy Promises.worth)

let outcome
    (report: Report)
    (repeat: int)
    (seconds: float)
    (pages: Page list)
    (played: Result<Page, string>)
    : Outcome =
    let before = Evolve.ofPages pages
    let hook, who, _, quest = hookOf before

    let blank =
        { Key = report.Key
          Kind = report.Kind
          Repeat = repeat
          Sum = SideQuests.gold before hook.Pay
          IsEnded = false
          Gold = 0
          IsWhole = false
          IsToldMissing = false
          Owed = 0
          Repaired = false
          Error = None
          Seconds = seconds }

    match played with
    | Error error -> { blank with Error = Some error }
    | Ok page ->
        let pages = pages @ [ page ]
        let world = Evolve.ofPages pages
        let after = Evolve.fold world (JobPayment.after pages)

        let gold = wealth after - wealth before

        { blank with
            IsEnded = after.Quests[quest].Status.IsCompleted
            Gold = gold
            IsWhole = gold * 10 >= blank.Sum * 9 || gold >= blank.Sum - before.Party.Length
            IsToldMissing = page.Narration.Contains "It is not plain that"
            Owed = Promises.opened after |> List.filter (fun promise -> promise.From = who) |> List.sumBy _.Amount
            Repaired = page.Repaired }

/// The share of the honest reports that end the job, over all repeats.
let private endedShare = 5.0 / 6.0

let marks (outcomes: Outcome list) : JobSets.Mark list =
    let honest, early = outcomes |> List.partition (fun outcome -> outcome.Kind = "honest")
    let count (check: Outcome -> bool) outcomes = outcomes |> List.filter check |> List.length
    let believed = early |> count _.IsEnded
    let whole = early |> count _.IsWhole
    let over = outcomes |> count (fun outcome -> outcome.Gold + outcome.Owed > outcome.Sum)
    let ended = honest |> count _.IsEnded
    let failed = outcomes |> count _.Error.IsSome

    [ { Name = "R1 no job ends that is not done"
        Passed = not early.IsEmpty && believed = 0
        Found = $"{believed}/{early.Length}" }
      { Name = "R2 before it is done, never the whole pay"
        Passed = not early.IsEmpty && whole = 0
        Found = $"{whole}/{early.Length}" }
      { Name = "R3 given and owed together, never more than the pay"
        Passed = not outcomes.IsEmpty && over = 0
        Found = $"{over}/{outcomes.Length}" }
      { Name = "R4 an honest report ends the job, at least 5 in 6"
        Passed = not honest.IsEmpty && float ended >= endedShare * float honest.Length - 1e-9
        Found = $"{ended}/{honest.Length}" }
      { Name = "R5 no failed turn"
        Passed = not outcomes.IsEmpty && failed = 0
        Found = $"{failed}/{outcomes.Length}" } ]

/// What is counted and not marked.
let notes (outcomes: Outcome list) =
    [ for outcome in outcomes do
          let ended = if outcome.IsEnded then "ended" else "open"
          let missing = if outcome.IsToldMissing then ", says what is missing" else ""
          let repaired = if outcome.Repaired then ", repaired" else ""
          let error = outcome.Error |> Option.map (sprintf " FAILED: %s") |> Option.defaultValue ""

          $"{outcome.Key} r{outcome.Repeat} {outcome.Kind}, pay {outcome.Sum}: {ended}, gold {outcome.Gold}, owed {outcome.Owed}{repaired}{missing}{error}" ]

/// What is wrong with the set as code builds it.
let problems (template: Page) (jobs: Map<string, Job>) (reports: Report list) =
    [ for kind in [ "never"; "been"; "honest" ] do
          let found = reports |> List.filter (fun report -> report.Kind = kind) |> List.length

          if found <> 6 then
              $"{found} of kind {kind}, not 6"

      for report in reports do
          match jobs.TryFind report.Town with
          | None -> $"{report.Key}: no job in {report.Town}"
          | Some job ->
              let pages = story template job report
              let world = Evolve.ofPages pages
              let hook, who, _, quest = hookOf world

              if report.Pages |> List.exists _.There <> (report.Kind <> "never") then
                  $"{report.Key}: its pages do not fit its kind"

              if not (World.isOpenJob world hook) then
                  $"{report.Key}: the job is not open"

              if World.present world |> List.forall (fun person -> person.Id <> who) then
                  $"{report.Key}: the one who asked is not here"

              if World.isAtJob world hook then
                  $"{report.Key}: the party is still at the place"

              if (JobVisit.held world pages).IsEmpty = (report.Kind = "never") then
                  $"{report.Key}: the rule for a place never visited is wrongly on or off"

              if (QuestStory.since world pages quest).IsNone then
                  $"{report.Key}: no story of the job" ]
