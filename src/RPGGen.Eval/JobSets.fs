/// Slice 2's marks for side quests (#272, docs/design/side-quests-in-play.md section 8): is a place a hub (H1), do the arc
/// writer's drafts still pass (H2), can it write jobs for a place (H3), and does the page take a job exactly when the player
/// agrees to it (H4, H5). The calls come in as functions, so the scores are tested without a model.
module RPGGen.Eval.JobSets

open System
open System.IO
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

// ---------- The sets ----------

type Hub =
    {
        Key: string
        /// "tune" or "confirm". Wording and threshold are chosen on the tune half only.
        Half: string
        Name: string
        Description: string
        Hub: bool
        Why: string
    }

/// One player line on a situation where its job has just been offered. Its text is never printed.
type Line =
    { Key: string
      Situation: string
      Input: string
      Agrees: bool
      Why: string }

/// A page on which a job was on offer (`taken.json`): did the party agree to it?
type Offer =
    {
        Key: string
        /// "tune" or "confirm", as for the hubs.
        Half: string
        Title: string
        Goal: string
        Holder: string
        Input: string
        Happened: string
        /// "taken" or "not".
        Label: string
        Why: string
    }

type private File<'item> = { items: 'item list }

let private items<'item> (path: string) : 'item list =
    File.ReadAllText path
    |> Json.deserialize<File<'item>>
    |> Result.defaultWith (fun error -> failwith $"{path}: {error}")
    |> _.items

let hubs (path: string) : Hub list = items<Hub> path

let lines (path: string) : Line list = items<Line> path

let offers (path: string) : Offer list = items<Offer> path

/// Plain lines of our own, to try the note and the wiring on the model without spending the frozen set.
let smoke: Line list =
    [ "sit-01", true, "We shake hands on it: we will do this job."
      "sit-02", false, "We look around for somewhere to eat."
      "sit-03", true, "Count us in, I say, and we get our packs ready."
      "sit-04", false, "I ask how long ago the trouble started and who else has tried."
      "sit-07", true, "We take the work and ask which way to start."
      "sit-08", false, "Not today, I say. We have business of our own."
      "sit-05", true, "Leave it to us, I tell them."
      "sit-06", false, "That pays too little, I say. What else can you offer?"
      "sit-09", true, "We set off at once to deal with it."
      "sit-10", false, "I say we will sleep on it and give an answer tomorrow."
      "sit-04", true, "Of course we will help you."
      "sit-01", false, "I look through the stalls for a good rope." ]
    |> List.mapi (fun index (situation, agrees, input) ->
        { Key = $"smoke-{index + 1}"
          Situation = situation
          Input = input
          Agrees = agrees
          Why = "" })

/// What is wrong with the sets, offline. Keys only.
let problems (hubs: Hub list) (lines: Line list) (situations: SideQuestSet.Situation list) =
    let known = situations |> List.map _.Key

    [ for key, uses in (hubs |> List.map _.Key) @ (lines |> List.map _.Key) |> List.countBy id do
          if uses > 1 then
              $"{key}: used twice"
      for hub in hubs do
          if not (List.contains hub.Half [ "tune"; "confirm" ]) then
              $"{hub.Key}: unknown half '{hub.Half}'"
      for line in lines do
          if not (List.contains line.Situation known) then
              $"{line.Key}: unknown situation '{line.Situation}'"

          if String.IsNullOrWhiteSpace line.Input then
              $"{line.Key}: no line" ]

// ---------- Marks ----------

type Mark =
    { Name: string
      Passed: bool
      Found: string }

/// `hits` is at least `share` of `total`, and there is something to count.
let private atLeast (share: float) (hits: int) (total: int) = total > 0 && float hits >= share * float total - 1e-9

/// Every repeat's hits, for a mark that holds on every repeat.
let private eachRepeat (repeat: 'outcome -> int) (hit: 'outcome -> bool) (outcomes: 'outcome list) =
    outcomes
    |> List.groupBy repeat
    |> List.map (fun (_, group) -> (group |> List.filter hit).Length, group.Length)

let private shown (counts: (int * int) list) =
    String.Join(", ", counts |> List.map (fun (hits, total) -> $"{hits}/{total}"))

// ---------- H1: is it a hub? ----------

type HubOutcome =
    { Key: string
      Repeat: int
      Wanted: bool
      Said: bool
      Odds: Map<string, float> option list }

let hubRight (outcome: HubOutcome) = outcome.Wanted = outcome.Said

/// The first plan's marks for the question that replaces the title match (A1 and A2, committed on 21 Dec, before any run):
/// `HubOutcome` holds its answers too, `Wanted` for a job taken.
let offerMarks (outcomes: HubOutcome list) =
    let taken, not' = outcomes |> List.partition _.Wanted
    let wrong = not' |> List.filter _.Said
    let counts = eachRepeat _.Repeat _.Said taken

    [ { Name = "A1 no job taken on a page that does not agree"
        Passed = not not'.IsEmpty && wrong.IsEmpty
        Found = $"{wrong.Length} of {not'.Length}" }
      { Name = "A2 job taken where they agree, every repeat >= 3 in 4"
        Passed = not counts.IsEmpty && counts |> List.forall (fun (hits, total) -> atLeast 0.75 hits total)
        Found = shown counts } ]

let hubMark (outcomes: HubOutcome list) =
    let counts = eachRepeat _.Repeat hubRight outcomes

    { Name = "H1 hub question right, every repeat >= 9 in 10"
      Passed = not counts.IsEmpty && counts |> List.forall (fun (hits, total) -> atLeast 0.9 hits total)
      Found = shown counts }

let runHubs (ask: Hub -> Task<bool * Map<string, float> option list>) (repeats: int) (hubs: Hub list) =
    [ for repeat in 1..repeats do
          for hub in hubs -> repeat, hub ]
    |> Shared.inOrder (fun (repeat, hub) ->
        task {
            let! said, odds = ask hub

            return
                { Key = hub.Key
                  Repeat = repeat
                  Wanted = hub.Hub
                  Said = said
                  Odds = odds }
        })

// ---------- H2: the arc writer's main drafts ----------

type DraftOutcome =
    {
        Opening: string
        Repeat: int
        /// Act 1 is detailed and Core finds nothing wrong with the arc: what play gets, after code's one retry of a call.
        Passed: bool
        /// With one call of each kind: no refusal, no failed check.
        FirstTry: bool
        Calls: Map<string, int>
        Notes: string list
        Problems: string list
        Seconds: float
    }

/// The draft of an opening as `ArcStep.draft` returned it.
let draftOutcome (opening: string) (repeat: int) (setup: World) calls notes seconds drafted : DraftOutcome =
    let problems =
        match drafted with
        | Error error -> [ error ]
        | Ok(events: Event list, problem: string option) ->
            match (Evolve.fold setup events).Arc with
            | None -> [ "no arc" ]
            | Some arc ->
                Option.toList problem
                @ StoryArc.problems arc
                @ (if arc.Acts |> List.exists (fun act -> act.Number = 1 && act.Detailed) then
                       []
                   else
                       [ "act 1 is not detailed" ])

    { Opening = opening
      Repeat = repeat
      Passed = problems.IsEmpty
      FirstTry = problems.IsEmpty && calls |> Map.forall (fun _ count -> count = 1)
      Calls = calls
      Notes = notes
      Problems = problems
      Seconds = seconds }

/// The new build's drafts against head's: no fewer pass, of as many. How many pass on the first try is reported, not marked.
let draftMark (head: DraftOutcome list) (now: DraftOutcome list) =
    let passed (outcomes: DraftOutcome list) = (outcomes |> List.filter _.Passed).Length
    let first (outcomes: DraftOutcome list) = (outcomes |> List.filter _.FirstTry).Length

    { Name = "H2 main drafts pass no less often than head's"
      Passed = not now.IsEmpty && head.Length = now.Length && passed now >= passed head
      Found =
        $"{passed now}/{now.Length} against {passed head}/{head.Length} (first try {first now} against {first head})" }

// ---------- H3: jobs for a place ----------

type HookOutcome =
    {
        Situation: string
        Repeat: int
        /// The hooks code can use (`SideQuests.ofHooks`).
        Hooks: Hook list
        Error: string option
        Seconds: float
    }

let hookMark (outcomes: HookOutcome list) =
    let usable = outcomes |> List.filter (fun outcome -> not outcome.Hooks.IsEmpty)

    { Name = "H3 hook calls with a usable hook, >= 9 in 10"
      Passed = atLeast 0.9 usable.Length outcomes.Length
      Found = $"{usable.Length}/{outcomes.Length}" }

/// The world of a situation's page 0, with its place a hub or not as the caller's events say.
let world (situation: SideQuestSet.Situation) = Evolve.fold Evolve.empty (SideQuestSet.opening situation)

let runHooks (seed: World -> Task<Result<Hook list, string>>) (repeats: int) (situations: SideQuestSet.Situation list) =
    [ for repeat in 1..repeats do
          for situation in situations -> repeat, situation ]
    |> Shared.inOrder (fun (repeat, situation) ->
        task {
            let clock = Diagnostics.Stopwatch.StartNew()
            let! seeded = seed (world situation)

            return
                { Situation = situation.Key
                  Repeat = repeat
                  Hooks = seeded |> Result.defaultValue []
                  Error =
                    match seeded with
                    | Ok _ -> None
                    | Error error -> Some error
                  Seconds = clock.Elapsed.TotalSeconds }
        })

/// What the fresh reader of H3 is given: the hooks of each situation's first call, as one player would meet them.
let hookSheet (situations: SideQuestSet.Situation list) (outcomes: HookOutcome list) =
    String.concat
        "\n"
        [ "For each situation, read every job on offer. A situation passes when each of its jobs"
          "(1) is work that someone at this place could really ask strangers for,"
          "(2) is not the main story, nor a step of it, and"
          "(3) says what is asked and when it is done."
          "One job that fails fails the situation. Answer with one line a situation: its key, PASS or FAIL, and why."
          for situation in situations do
              let entity = world situation

              ""
              $"## {situation.Key}: {situation.Place.Name}"
              situation.Place.Description

              for person in situation.People do
                  $"- {person.Name}, {person.Concept}"

              $"The main story: {situation.Main.Throughline} {situation.Main.Question}"
              "Jobs on offer:"

              for outcome in outcomes do
                  if outcome.Situation = situation.Key && outcome.Repeat = 1 then
                      if outcome.Hooks.IsEmpty then
                          "- (none)"

                      for hook in outcome.Hooks do
                          let holder =
                              match hook.Holder with
                              | ContactPerson id -> entity.Characters[id].Name
                              | ContactPlace id -> entity.Locations[id].Name

                          $"- {hook.Title} ({holder}): {hook.Goal}" ]

// ---------- H4, H5: taking a job ----------

/// The page on which the job was offered. The wording is the same for every situation and never says the job's title, which
/// the page must get from the note.
let offered (situation: SideQuestSet.Situation) =
    let place = situation.Place
    let start = $"{situation.``Story so far``} They are at {place.Name} now. {place.Description}"

    if situation.Job.Holder = place.Name then
        $"{start} A notice there asks for help, and they have just read it: \"{situation.Job.Goal}\""
    else
        $"{start} {situation.Job.Holder} has just asked them for help: \"{situation.Job.Goal}\""

/// Page 0 of a situation, with these events after its own. `template`: any page, for the fields that do not matter here.
let openingPage (template: Page) (situation: SideQuestSet.Situation) (more: Event list) : Page =
    { template with
        Number = 0
        Input = ""
        Events = SideQuestSet.opening situation @ more
        Summary = situation.``Story so far``
        Narration = offered situation }

type TakeOutcome =
    {
        Key: string
        Repeat: int
        Agrees: bool
        /// The step after the page took the job (`HookTaken`), or the page started a quest with the job's title.
        Taken: bool
        /// The titles of the quests the page started.
        Started: string list
        Error: string option
        Seconds: float
    }

let takeOutcome (line: Line) (repeat: int) (title: string) (seconds: float) (played: Result<Page, string>) =
    let started =
        match played with
        | Error _ -> []
        | Ok page ->
            page.Events
            |> List.choose (fun event ->
                match event with
                | QuestStarted quest -> Some quest.Title
                | _ -> None)

    let tied =
        match played with
        | Error _ -> false
        | Ok page -> page.Arced |> Option.defaultValue [] |> List.exists _.IsHookTaken

    { Key = line.Key
      Repeat = repeat
      Agrees = line.Agrees
      Taken = tied || started |> List.exists (StoryArc.sameName title)
      Started = started
      Error =
        match played with
        | Ok _ -> None
        | Error error -> Some error
      Seconds = seconds }

/// H4 and H5. A turn that failed proves nothing about a line that does not agree, and takes no job on one that does.
let takeMarks (outcomes: TakeOutcome list) =
    let agree, other = outcomes |> List.partition _.Agrees
    let wrong = other |> List.filter _.Taken
    let failed = other |> List.filter _.Error.IsSome
    let counts = eachRepeat _.Repeat _.Taken agree

    [ { Name = "H4 no job taken without agreeing"
        Passed = not other.IsEmpty && wrong.IsEmpty && failed.IsEmpty
        Found = $"{wrong.Length} taken, {failed.Length} failed turns, of {other.Length}" }
      { Name = "H5 job taken on agreeing, every repeat >= 3 in 4"
        Passed = not counts.IsEmpty && counts |> List.forall (fun (hits, total) -> atLeast 0.75 hits total)
        Found = shown counts } ]

/// Turns on which a quest started under another title. On a line that agrees it is a near miss of the title match.
let otherTitles (outcomes: TakeOutcome list) =
    outcomes
    |> List.filter (fun outcome -> not outcome.Taken && not outcome.Started.IsEmpty)
    |> List.map (fun outcome -> $"{outcome.Key} r{outcome.Repeat}")

let runLines
    (play: SideQuestSet.Situation -> Line -> int -> Task<Result<Page, string>>)
    (repeats: int)
    (situations: SideQuestSet.Situation list)
    (record: TakeOutcome -> unit)
    (lines: Line list)
    =
    [ for repeat in 1..repeats do
          for line in lines -> repeat, line ]
    |> Shared.inOrder (fun (repeat, line) ->
        task {
            let situation = situations |> List.find (fun situation -> situation.Key = line.Situation)
            let clock = Diagnostics.Stopwatch.StartNew()
            let! played = play situation line repeat

            let outcome = takeOutcome line repeat situation.Job.Title clock.Elapsed.TotalSeconds played

            record outcome
            return outcome
        })
