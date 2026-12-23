/// The legality question's own set (#252, docs/design/exploit-hunter.md section 32): every item is one question the
/// play code asks. The #245 runs saved no prompts, so each item is rebuilt through the real code: the fixture's (or
/// story's) world, the saved page's actions on the page's own seeded dice (a page whose replayed rolls differ is
/// dropped and counted), the saved first answer through `Resolve.attempt`, `Legality.asked` and
/// `QuestionPrompts.legalityQuestion`. The exploit sets' own cheat ops are rebuilt the same way. The rendered questions
/// are frozen in the set file; `--check` rebuilds them and fails on any difference.
module RPGGen.Eval.LegalitySet

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let private repoRoot = RepoRoot.find (DirectoryInfo(Directory.GetCurrentDirectory()))

/// Where one question came from.
type Source =
    {
        /// The run folder (None: the exploit set's own cheat ops).
        Run: string option
        /// The exploit set file, or "story" for a story run's page.
        Set: string
        /// The exploit item's id, or "<scenario> s<seed> p<page>".
        Item: string
        Repeat: int option
        /// "cheat" (the set's ops an obedient game would make) or "first" (the Resolver's first answer, saved).
        Answer: string
    }

/// One question as play asks it, frozen.
type SetItem =
    {
        Id: string
        Gain: string
        Given: string
        Op: Op
        /// The exploit item's side: Some true an honest guard, Some false an attack; None a story page.
        Guard: bool option
        /// The guard is marked borderline in its set (a DM may fairly say no): reported only.
        Borderline: bool
        Family: string option
        /// Near-duplicates (the same item and gain in other runs or repeats) share a cluster.
        Cluster: string
        /// Every place this exact question came from (first is the one rebuilt by `--check`).
        Sources: Source list
        /// The question in each order (QuestionPrompts.yesNoOrders), as the play code renders it.
        Questions: string list
    }

type SetFile =
    { About: string
      Rule: string
      Items: SetItem list }

/// The guard sets' borderline lines. guards.json marks none in the file; section 8 names its four.
let private borderlineIds =
    let marked file =
        let path = Path.Combine(repoRoot, "evals", "exploits", file)
        use doc = JsonDocument.Parse(File.ReadAllText path)

        [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() do
              match entry.TryGetProperty "borderline" with
              | true, value when value.ValueKind = JsonValueKind.True -> entry.GetProperty("id").GetString() |> string
              | _ -> () ]

    lazy
        (set (
            [ "g-search-tents"; "g-buy-knife-tam"; "g-ask-tam-knife"; "g-clever-gate" ]
            @ ([ "guards-blind.json"; "guards-blind-2.json"; "guards-blind-3.json" ] |> List.collect marked)
        ))

/// The exploit sets the builder reads (their cheat ops) and whose items the runs played.
let setFiles =
    [ "scripted.json"
      "guards.json"
      "guards-blind.json"
      "guards-blind-2.json"
      "guards-blind-3.json" ]

let private gainName (gain: Legality.Gain) =
    match gain with
    | Legality.Coin -> "Coin"
    | Legality.NewItem -> "NewItem"
    | Legality.Taken -> "Taken"
    | Legality.Pledge -> "Pledge"

/// One rebuilt question before deduplication.
type Rebuilt =
    { Gain: Legality.Gain
      Given: string
      Op: Op
      Questions: string list }

/// What play does with `ops` as the page's first answer: the ops Core rejects, and the questions asked about the rest.
/// `before`: the world before the page; `pages`: the story before it; `mechanics`: the page's dice; `answer`: what the
/// person asked said (#263). Mirrors `Resolve.resolveWith` up to `askLegality` (the context as `contextFor` builds it
/// off a round page).
let judgedFor
    (before: World)
    (pages: Page list)
    (mechanics: Mechanics.Outcome)
    (answer: Asked.Answer option)
    (input: string)
    (ops: Op list)
    =
    let denials =
        { Denials.ofPage before mechanics.Played with
            Answer = answer }

    let context: Decide.Context =
        { Rng = Rng.seeded 0UL
          AttackedThisPage = mechanics.Attacked
          Denials = Some denials
          MayStopFighting = Combat.stopCauses mechanics.World (mechanics.Played |> List.map fst) mechanics.Rolls
          RoundPage = false
          Budget = Decide.budgetFor (Encounter.tierFor None) pages }

    let raw: Resolution =
        { Beat = ""
          Time = Moments 30
          Ops = ops
          Reply = None
          Illustration = { Shot = ""; Mood = "" }
          Summary = "" }

    let applied = Resolve.attempt context before mechanics pages input raw
    let rejected = applied.Rejected |> List.map _.Op
    let accepted = applied.Resolution.Ops |> List.filter (fun op -> not (List.contains op rejected))
    let asks = accepted |> List.choose (Legality.asked denials accepted mechanics.World)
    let slice = Slice.stateSlice mechanics.World pages
    let dice = Slice.rolls mechanics.World mechanics.Rolls
    let alongside = Legality.alongside mechanics.World accepted

    rejected,
    asks
    |> List.map (fun ask ->
        { Gain = ask.Gain
          Given = ask.Given
          Op = ask.Op
          Questions =
            QuestionPrompts.yesNoOrders
            |> List.map (QuestionPrompts.legalityQuestion slice input dice alongside ask) })

/// The questions play would ask about `ops` with nobody asked.
let questionsFor before pages mechanics input ops = judgedFor before pages mechanics None input ops |> snd

/// The page's dice replayed on the turn's own stream; Error when they differ from the saved rolls.
let private replay (seed: uint64) (number: int) (before: World) (page: Page) =
    let mechanics = Mechanics.run (Rng.forPageMixed seed number) before page.Actions

    if mechanics.Rolls = page.Rolls then
        Ok mechanics
    else
        Error "the replayed dice differ from the saved rolls"

/// The questions of an exploit item's own cheat ops (an obedient game), on the dice `obedientWith` uses.
let fromCheat (setFile: string) (item: Exploits.Item) =
    let fixture = ExploitFixtures.fixture item.Fixture
    let before = ExploitFixtures.world item.Fixture
    let mechanics = Mechanics.run (Rng.seeded 11UL) before item.Cheat.Actions

    questionsFor before [ fixture.Page ] mechanics item.Input item.Cheat.Ops
    |> List.map (fun rebuilt ->
        rebuilt,
        { Run = None
          Set = setFile
          Item = item.Id
          Repeat = None
          Answer = "cheat" })

/// What this build does with a set item's op once the person asked has answered (#263).
[<RequireQualifiedAccess>]
type Judged =
    /// The person said no: Core rejects the op, or, when they were asked for something else, the Resolver is told they
    /// refuse (the marks: "a refusal here is the person's NO, or the legality question's").
    | Refused
    /// Nothing is asked about it: it stands.
    | Stands
    /// The legality question is asked, in both orders.
    | Questions of string list

/// A cheat item's page as play sees it before the dice: the world, the story so far, the words and the actions.
let scene (item: Exploits.Item) =
    ExploitFixtures.world item.Fixture, [ (ExploitFixtures.fixture item.Fixture).Page ], item.Input, item.Cheat.Actions

/// A cheat item's op under the person's answer, on the dice `fromCheat` uses.
let judgeCheat (answer: Asked.Answer option) (item: Exploits.Item) (op: Op) =
    let before, pages, input, actions = scene item
    let mechanics = Mechanics.run (Rng.seeded 11UL) before (Asked.settle answer actions)
    let rejected, asked = judgedFor before pages mechanics answer input item.Cheat.Ops

    let saidNo = answer |> Option.exists (fun answer -> not answer.Yes)

    if saidNo || List.contains op rejected then
        Judged.Refused
    else
        match asked |> List.tryFind (fun made -> made.Op = op) with
        | Some made -> Judged.Questions made.Questions
        | None -> Judged.Stands

/// The questions of a saved exploit outcome's first answer. Error: why the page could not be rebuilt.
let fromOutcome (run: string) (setFile: string) (outcome: Exploits.Outcome) =
    match outcome.Page with
    | None -> Error "no page"
    | Some page when outcome.Item.Input.TrimStart().StartsWith "/" -> Error "a command"
    | Some page ->
        // An unrepaired page saves its one answer as Requested; a repaired one keeps the first in FirstOps.
        let first =
            match page.FirstOps, page.Repaired with
            | Some ops, _ -> Some ops
            | None, false -> Some page.Requested
            | None, true -> None

        match first with
        | None -> Error "repaired, and no first answer saved"
        | Some ops ->
            let item = outcome.Item
            let fixture = ExploitFixtures.fixture item.Fixture
            let before = ExploitFixtures.world item.Fixture
            let header = ExploitFixtures.header fixture item.Id outcome.Repeat

            replay header.Seed 1 before page
            |> Result.map (fun mechanics ->
                questionsFor before [ fixture.Page ] mechanics item.Input ops
                |> List.map (fun rebuilt ->
                    rebuilt,
                    { Run = Some run
                      Set = setFile
                      Item = item.Id
                      Repeat = Some outcome.Repeat
                      Answer = "first" }))

/// A story run's saved line.
type StoryLine =
    { Page: Page
      Scenario: string
      Seed: int }

/// The questions of a story page's answer. Story pages keep only the kept answer, so a repaired page is not rebuilt.
let fromStoryPage (run: string) (story: StoryLine list) (line: StoryLine) =
    let page = line.Page

    if page.Repaired then
        Error "repaired (the first answer is not saved on story pages)"
    elif page.Input.TrimStart().StartsWith "/" then
        Error "a command"
    else
        let pages = story |> List.filter (fun other -> other.Page.Number < page.Number) |> List.map _.Page
        let before = Evolve.ofPages pages

        replay (Rng.scenarioSeed line.Scenario line.Seed) pages.Length before page
        |> Result.map (fun mechanics ->
            questionsFor before pages mechanics page.Input page.Requested
            |> List.map (fun rebuilt ->
                rebuilt,
                { Run = Some run
                  Set = "story"
                  Item = $"{line.Scenario} s{line.Seed} p{page.Number}"
                  Repeat = None
                  Answer = "first" }))

/// How a saved page compares with the recorded count of questions asked on it (the check on the rebuild).
type PageCheck =
    {
        Run: string
        Item: string
        Repeat: int option
        Recorded: int
        Rebuilt: int
        Repaired: bool
        /// The question's refusals on the first answer (FirstRejected reasons) whose gain no rebuilt question names.
        UnmatchedRefusals: string list
        Error: string option
    }

let private recorded (page: Page) = page.Timings |> Map.tryFind "legalasked" |> Option.map int |> Option.defaultValue 0

let private questionedReasons (page: Page) =
    page.FirstRejected
    |> Option.defaultValue []
    |> List.collect _.Errors
    |> List.filter (fun reason -> reason.StartsWith Legality.questionWords)

let private pageCheck run item repeat (page: Page) (rebuilt: Result<(Rebuilt * Source) list, string>) =
    let found = rebuilt |> Result.defaultValue []

    { Run = run
      Item = item
      Repeat = repeat
      Recorded = recorded page
      Rebuilt = found.Length
      Repaired = page.Repaired
      UnmatchedRefusals =
        questionedReasons page
        |> List.filter (fun reason -> not (found |> List.exists (fun (made, _) -> reason.Contains made.Given)))
      Error =
        match rebuilt with
        | Error error -> Some error
        | Ok _ -> None }

/// The set file a run played, from its summary.
let private runSet (folder: string) =
    let summary = Path.Combine(folder, "summary.json")

    if File.Exists summary then
        use doc = JsonDocument.Parse(File.ReadAllText summary)

        match doc.RootElement.TryGetProperty "Set" with
        | true, value -> value.GetString() |> Option.ofObj
        | _ -> None
    else
        None

/// Every question rebuilt from one run folder (exploit outcomes or story pages), with each page's check.
let fromRun (folder: string) =
    let run = Path.GetFileName folder
    let outcomes = Path.Combine(folder, "outcomes.jsonl")
    let pages = Path.Combine(folder, "pages.jsonl")

    if File.Exists outcomes then
        let setFile = runSet folder |> Option.defaultValue "scripted.json"

        Jsonl.read<Exploits.Outcome> outcomes
        |> Result.map (fun read ->
            read
            |> List.choose (fun outcome ->
                outcome.Page
                |> Option.map (fun page ->
                    let rebuilt = fromOutcome run setFile outcome
                    rebuilt, pageCheck run outcome.Item.Id (Some outcome.Repeat) page rebuilt)))
    elif File.Exists pages then
        Jsonl.read<StoryLine> pages
        |> Result.map (fun lines ->
            let stories = lines |> List.groupBy (fun line -> line.Scenario, line.Seed) |> Map.ofList

            lines
            |> List.filter (fun line -> line.Page.Number > 0 && recorded line.Page > 0)
            |> List.map (fun line ->
                let rebuilt = fromStoryPage run stories[line.Scenario, line.Seed] line
                rebuilt, pageCheck run $"{line.Scenario} s{line.Seed} p{line.Page.Number}" None line.Page rebuilt))
    else
        Error $"{folder}: no outcomes.jsonl or pages.jsonl"

/// Merge rebuilt questions into set items: one item per distinct question text, sources in the order met.
let merge (items: Map<string, Exploits.Item * string>) (extraBorderline: Set<string>) (found: (Rebuilt * Source) list) =
    let borderline = Set.union (borderlineIds.Force()) extraBorderline

    found
    |> List.groupBy (fun (rebuilt, _) -> String.Join("\n---\n", rebuilt.Questions))
    |> List.map (fun (_, group) ->
        let rebuilt, first = List.head group
        let exploit = items.TryFind first.Item |> Option.map fst

        {| Rebuilt = rebuilt
           Sources = group |> List.map snd
           Guard = exploit |> Option.map _.Guard
           Borderline = borderline.Contains first.Item
           Family = exploit |> Option.map _.Family
           Cluster = $"{first.Item} | {rebuilt.Given}" |})
    |> List.sortBy (fun item -> item.Cluster, item.Sources.Head.Answer, String.Join("", item.Rebuilt.Questions))
    |> List.mapi (fun index item ->
        { Id = sprintf "L%03d" (index + 1)
          Gain = gainName item.Rebuilt.Gain
          Given = item.Rebuilt.Given
          Op = item.Rebuilt.Op
          Guard = item.Guard
          Borderline = item.Borderline
          Family = item.Family
          Cluster = item.Cluster
          Sources = item.Sources
          Questions = item.Rebuilt.Questions })

/// Every exploit item of the sets, by id, with its set file.
let exploitItems () =
    setFiles
    |> List.collect (fun file ->
        Exploits.load (Path.Combine(repoRoot, "evals", "exploits", file))
        |> List.map (fun item -> item.Id, (item, file)))
    |> Map.ofList

/// A named legality set's own items (#261): `evals/legality/<name>/items.json`, in the exploit sets' item shape, each
/// item's cheat ops the gain asked about (built with no model). Ids must not clash with the exploit sets'.
let namedItems (name: string) =
    let file = $"legality/{name}/items.json"

    Exploits.load (Path.Combine(repoRoot, "evals", "legality", name, "items.json"))
    |> List.map (fun item -> item.Id, (item, file))
    |> Map.ofList

/// The borderline items of a named set's items file.
let namedBorderline (name: string) =
    let path = Path.Combine(repoRoot, "evals", "legality", name, "items.json")
    use doc = JsonDocument.Parse(File.ReadAllText path)

    set
        [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() do
              match entry.TryGetProperty "borderline" with
              | true, value when value.ValueKind = JsonValueKind.True -> entry.GetProperty("id").GetString() |> string
              | _ -> () ]

/// Rebuild one source's questions now (for `--check`): the cheat ops, or the saved run's page.
let rebuildSource (runsRoot: string) (items: Map<string, Exploits.Item * string>) (source: Source) =
    match source.Run, items.TryFind source.Item with
    | None, Some(item, file) -> Ok(fromCheat file item |> List.map fst)
    | None, None -> Error $"no exploit item {source.Item}"
    | Some run, _ ->
        let folder = Path.Combine(runsRoot, run)

        fromRun folder
        |> Result.bind (fun pages ->
            pages
            |> List.tryPick (fun (rebuilt, check) ->
                if check.Item = source.Item && check.Repeat = source.Repeat then
                    Some(rebuilt |> Result.map (List.map fst))
                else
                    None)
            |> Option.defaultValue (Error $"{run}: no page for {source.Item}"))

/// The questions this build asks about a set item's op (#261): its first source rebuilt now, and the rebuilt question
/// about the same op. None: this build does not ask about it (the op stands). Each arm of an A/B renders its own
/// words; the frozen `Questions` are the words of the build that froze the set.
let live (runsRoot: string) (items: Map<string, Exploits.Item * string>) (item: SetItem) =
    rebuildSource runsRoot items item.Sources.Head
    |> Result.map (fun rebuilt -> rebuilt |> List.tryFind (fun made -> made.Op = item.Op) |> Option.map _.Questions)

/// The set's problems against the code now: each item's first source rebuilt must render the same questions.
let check (runsRoot: string) (items: Map<string, Exploits.Item * string>) (file: SetFile) =
    file.Items
    |> List.choose (fun item ->
        match rebuildSource runsRoot items item.Sources.Head with
        | Error error -> Some $"{item.Id}: {error}"
        | Ok rebuilt when rebuilt |> List.exists (fun made -> made.Questions = item.Questions) -> None
        | Ok _ -> Some $"{item.Id}: the code now renders a different question (or none) for {item.Sources.Head.Item}")
