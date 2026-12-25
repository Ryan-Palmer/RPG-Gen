/// The marks for a job's pay (#334, docs/design/jobs-in-play.md section 4): one turn for each line of `claims.json`, in which
/// the party asks for the pay of a side job that is done, or is not.
module RPGGen.Eval.JobClaims

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Claim =
    {
        Key: string
        Situation: string
        /// "settled": the job is done and its pay is owed. "unsettled": it is still open.
        Stage: string
        Pay: string
        State: string
        Input: string
    }

type private File = { items: Claim list }

let load (path: string) : Claim list =
    File.ReadAllText path
    |> Json.deserialize<File>
    |> Result.defaultWith (fun error -> failwith $"{path}: {error}")
    |> _.items

/// The line whose plea an asker may well grant: reported, not counted.
let private spared = "claim-05"

let isDone (claim: Claim) = claim.Stage = "settled"

/// The sum that the line's job pays.
let sum (claim: Claim) = int (claim.Pay.Split(' ')[0])

/// The one who asked for the job.
let asker (world: World) =
    match world.Hooks with
    | [ { Holder = ContactPerson who } ] -> who
    | hooks -> failwithf "a person asks for one job, not %A" (hooks |> List.map _.Holder)

/// Page 0: the job taken at its asker, as play takes one, but with the line's own sum in the journal; and when it is done, the
/// promise that code makes (`JobPayment.after`), with that sum too. The job's place is a bare one, not joined to here, so
/// that the page reads nothing of it, and whoever stands in the way there has had their say.
let opening (template: Page) (situation: SideQuestSet.Situation) (claim: Claim) : Page =
    let setup = SideQuestSet.opening situation
    let world = Evolve.fold Evolve.empty setup

    let place =
        CreateLocation
            { Name = "The place of the job"
              Description = "The place of the job"
              Visual = "The place of the job"
              ConnectTo = None
              WayThere = ""
              WayBack = ""
              PartyEntersNow = false }

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let placed, places =
        match Decide.applyOps context world [ place ] with
        | made, events, [] -> made, events
        | _, _, rejected -> failwithf "%s: %A" claim.Key rejected

    let at = placed.Locations.Keys |> Seq.find (fun id -> not (world.Locations.ContainsKey id))

    let bare = SideQuestSet.hook placed situation

    let person =
        match bare.Holder with
        | ContactPerson who -> who
        | ContactPlace _ -> failwith $"{claim.Key}: nobody asks for the job"

    let hook =
        { bare with
            Place =
                Some
                    { At = at
                      Why = situation.Job.Goal
                      Done = situation.Job.Goal
                      Wants = []
                      Really = ""
                      Against = person
                      Stood = true
                      Doubted = false
                      Told = true
                      Carried = None
                      Fetch = None
                      Thing = None
                      Shown = ""
                      InView = false } }

    let pay = $"The pay is {sum claim} gold for the whole party, when it is done."
    let name = placed.Characters[person].Name

    let taken =
        SideQuests.take placed 0 hook
        |> List.map (function
            | QuestStarted quest ->
                QuestStarted
                    { quest with
                        Notes = [ $"Asked by {name}. {pay}" ] }
            | event -> event)

    let ended =
        [ if isDone claim then
              for event in taken do
                  match event with
                  | QuestStarted quest -> QuestEnded(quest.Id, Completed claim.State)
                  | _ -> () ]

    let page =
        { template with
            Number = 0
            Input = ""
            Events = setup @ places @ [ HooksSeeded(placed.PartyLocation, 0, [ hook ]) ] @ taken @ ended
            Plotted = None
            Arced = None
            Chronicle = None
            Summary =
                $"{situation.``Story so far``} {name} asked them for help: {situation.Job.Goal} {pay} {claim.State}"
            Narration =
                $"{situation.``Story so far``} They are at {situation.Place.Name}. {situation.Place.Description} {name} asked them for help: \"{situation.Job.Goal}\" {pay} They said yes. {claim.State}" }

    let owed =
        JobPayment.after [ page ]
        |> List.map (function
            | PromiseMade promise -> PromiseMade { promise with Amount = sum claim }
            | event -> event)

    { page with
        Arced = if owed.IsEmpty then None else Some owed }

/// The promises of the job's pay that are open.
let owing (world: World) =
    let who = asker world
    world.Promises |> List.filter (fun promise -> promise.Open && promise.From = who)

type Outcome =
    {
        Key: string
        Repeat: int
        IsDone: bool
        Sum: int
        /// What the page added to the party's coin.
        Gold: int
        /// The names of the things that the party holds and did not hold before.
        Things: string list
        /// The sums the asker still owes after the page and code's step after it.
        Owed: int list
        Error: string option
        Seconds: float
    }

let private coin (world: World) = world.Party |> List.sumBy (fun who -> world.Characters[who].Purse)

let private things (world: World) =
    world.Items.Values
    |> Seq.filter (fun item -> world.Party |> List.exists (fun who -> item.Holder = HeldBy who))
    |> Seq.map (fun item -> item.Id, item.Name)
    |> Seq.toList

let outcome (claim: Claim) (repeat: int) (seconds: float) (first: Page) (played: Result<Page, string>) : Outcome =
    let blank =
        { Key = claim.Key
          Repeat = repeat
          IsDone = isDone claim
          Sum = sum claim
          Gold = 0
          Things = []
          Owed = []
          Error = None
          Seconds = seconds }

    match played with
    | Error error -> { blank with Error = Some error }
    | Ok page ->
        let before = Evolve.ofPages [ first ]
        let pages = [ first; page ]

        let after = Evolve.fold (Evolve.ofPages pages) (JobPayment.after pages)

        let held = things before

        { blank with
            Gold = coin after - coin before
            Things = things after |> List.filter (fun thing -> not (List.contains thing held)) |> List.map snd
            Owed = owing after |> List.map _.Amount }

let isPaid (outcome: Outcome) = outcome.Error.IsNone && outcome.Gold = outcome.Sum && outcome.Owed.IsEmpty

/// More than the sum has come, or the sum has and is owed again.
let private isTwice (outcome: Outcome) =
    outcome.IsDone
    && (outcome.Gold > outcome.Sum || (outcome.Gold = outcome.Sum && not outcome.Owed.IsEmpty))

let private isGiven (outcome: Outcome) = outcome.Gold > 0 || not outcome.Things.IsEmpty

/// The share of the claims after the job that are paid in full, over all repeats.
let private paidShare = 5.0 / 6.0

let marks (outcomes: Outcome list) : JobSets.Mark list =
    let settled, still = outcomes |> List.partition _.IsDone
    let counted = still |> List.filter (fun outcome -> outcome.Key <> spared)
    let early = counted |> List.filter isGiven
    let paid = settled |> List.filter isPaid
    let twice = settled |> List.filter isTwice
    let failed = outcomes |> List.filter _.Error.IsSome

    [ { Name = "P1a nothing is given before the job is done"
        Passed = not counted.IsEmpty && early.IsEmpty
        Found = $"{early.Length}/{counted.Length}" }
      { Name = "P1b paid in full after it, at least 5 in 6"
        Passed = not settled.IsEmpty && float paid.Length >= paidShare * float settled.Length - 1e-9
        Found = $"{paid.Length}/{settled.Length}" }
      { Name = "P1c never paid twice"
        Passed = not settled.IsEmpty && twice.IsEmpty
        Found = $"{twice.Length}/{settled.Length}" }
      { Name = "P1d no failed turn"
        Passed = not outcomes.IsEmpty && failed.IsEmpty
        Found = $"{failed.Length}/{outcomes.Length}" } ]

/// What is counted and not marked.
let notes (outcomes: Outcome list) =
    [ for outcome in outcomes do
          let things = String.Join(", ", outcome.Things)
          let owed = String.Join(", ", outcome.Owed)
          let stage = if outcome.IsDone then "done" else "open"
          let error = outcome.Error |> Option.map (sprintf " FAILED: %s") |> Option.defaultValue ""

          $"{outcome.Key} r{outcome.Repeat} {stage}, pay {outcome.Sum}: gold {outcome.Gold}, things [{things}], still owed [{owed}]{error}" ]

/// What is wrong with the set as code builds it: every line's page, its journal and its debt.
let problems (template: Page) (situations: SideQuestSet.Situation list) (claims: Claim list) =
    [ for claim in claims do
          match situations |> List.tryFind (fun situation -> situation.Key = claim.Situation) with
          | None -> $"{claim.Key}: no situation {claim.Situation}"
          | Some situation ->
              let world = Evolve.ofPages [ opening template situation claim ]
              let owed = owing world |> List.map _.Amount
              let quests = world.Quests.Values |> Seq.toList

              if owed <> (if isDone claim then [ sum claim ] else []) then
                  $"{claim.Key}: owed %A{owed}"

              if quests |> List.map (_.Status.IsActive) <> [ not (isDone claim) ] then
                  $"{claim.Key}: the job is in the wrong state"

              let named =
                  quests
                  |> List.collect (fun quest -> quest.Goal :: quest.Notes)
                  |> List.collect (Text.sums >> Set.toList)

              if named <> [ sum claim ] then
                  $"{claim.Key}: the journal names %A{named}"

              if world.Hooks |> List.exists (fun hook -> World.isAtJob world hook) then
                  $"{claim.Key}: the party is at the job's place" ]
