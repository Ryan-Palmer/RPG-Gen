/// The `harvest` command's work (#229; docs/evals.md "Items from play"): read saved play (a story folder, or an eval
/// run folder), list the pages worth labelling, and write chosen pages as candidate items. Offline, no model; the
/// saved play is only read.
module RPGGen.Eval.Harvest

open System
open System.Globalization
open System.IO
open System.Text.Encodings.Web
open System.Text.Json
open System.Text.Json.Nodes
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

/// One saved story.
type Source =
    { Story: string
      Pages: Page list
      Calls: Store.CallLine list }

/// A page worth labelling, with the pages before it.
type Candidate =
    { Story: string
      Page: Page
      Before: Page list
      Reasons: string list }

/// A line of an eval run's pages.jsonl (Runner.run).
type RunLine =
    { Scenario: string
      Seed: int
      Page: Page }

/// A side question whose chosen answer has less than this, averaged over its answer orders, is listed.
let defaultUncertain = 0.75

// ---------- Reading ----------

let private runSources (folder: string) =
    result {
        let! lines = Jsonl.read<RunLine>(Path.Combine(folder, "pages.jsonl"))
        let stories = Store.StoriesRoot(Path.Combine(folder, "stories"))

        return
            lines
            |> List.groupBy (fun line -> $"{line.Scenario}-s{line.Seed}")
            |> List.map (fun (story, group) ->
                { Story = story
                  Pages = group |> List.map _.Page
                  Calls = Store.recordedCalls stories story })
    }

let private storySource (folder: string) =
    let full = Path.TrimEndingDirectorySeparator(Path.GetFullPath folder)
    let id = string (Path.GetFileName full)
    let root = Store.StoriesRoot(string (Path.GetDirectoryName full))

    result {
        let! story = Store.load root id

        do!
            not story.Pages.IsEmpty
            |> Result.requireTrue "the story has no pages (an eval run's pages are in the run folder: give that)"

        return
            [ { Story = id
                Pages = story.Pages
                Calls = Store.recordedCalls root id } ]
    }

/// The stories of a folder: a story folder (story.json) or an eval run folder (pages.jsonl).
let read (folder: string) : Result<Source list, string> =
    if File.Exists(Path.Combine(folder, "story.json")) then storySource folder
    elif File.Exists(Path.Combine(folder, "pages.jsonl")) then runSources folder
    else Error $"{folder} is neither a story folder nor an eval run folder"

// ---------- Reasons ----------

/// "NO 0.69, YES 0.31" as answer and probability.
let private oddsOf (text: string) =
    text.Split(',', StringSplitOptions.TrimEntries)
    |> Array.toList
    |> List.choose (fun part ->
        match part.LastIndexOf ' ' with
        | -1 -> None
        | at ->
            match Double.TryParse(part.Substring(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture) with
            | true, odds -> Some(part.Substring(0, at), odds)
            | _ -> None)

/// The same question in its two answer orders is one key: its lines, sorted, without the "Answer with" line.
let private questionKey (question: string) =
    question.Split('\n')
    |> Array.map _.Trim()
    |> Array.filter (fun line -> not (line.StartsWith "Answer with"))
    |> Array.sort
    |> String.concat "\n"

/// The page's uncertain side questions, one reason per stage, from the latest run that asked any. The DM's own
/// questions (spoilers) are left out, before the run is chosen: an eval run records the plot step as a run of its own,
/// after the turn's.
let private uncertain (threshold: float) (calls: Store.CallLine list) (number: int) =
    let asked =
        calls
        |> List.filter (fun call ->
            call.Number = number
            && call.Odds.IsSome
            && call.Spoiler <> Some true
            && not (DmScreen.spoilerStages.Contains call.Stage))

    match asked with
    | [] -> []
    | _ ->
        let latest = (asked |> List.maxBy _.Started).Run

        asked
        |> List.filter (fun call -> call.Run = latest)
        |> List.choose (fun call ->
            match call.Question, call.Odds with
            | Some question, Some odds -> Some((call.Stage, questionKey question), oddsOf odds)
            | _ -> None)
        |> List.groupBy fst
        |> List.choose (fun ((stage, _), orders) ->
            let top =
                orders
                |> List.collect snd
                |> List.groupBy fst
                |> List.map (fun (_, odds) -> (odds |> List.sumBy snd) / float orders.Length)

            match top with
            | [] -> None
            | _ when List.max top < threshold -> Some(stage, List.max top)
            | _ -> None)
        |> List.groupBy fst
        |> List.map (fun (stage, found) ->
            let lowest = found |> List.map snd |> List.min
            String.Format(CultureInfo.InvariantCulture, "uncertain:{0}={1:F2}", stage, lowest))

/// Why a turn page is worth a label; empty when it is not.
let reasons (threshold: float) (calls: Store.CallLine list) (page: Page) =
    let rejections = page.Rejected @ defaultArg page.FirstRejected []

    let guards =
        page.Interpreted
        |> Option.map (fun trace ->
            [ for guard in trace.Guards do
                  if guard.Fired > 0 then
                      yield $"guard:{guard.Guard}"
              // A round page's actions are every combatant's, not the Interpreter's answer.
              if page.Round.IsNone && page.Actions.Length < trace.Answer.Length then
                  yield "dropped-action" ])
        |> Option.defaultValue []

    [ if not rejections.IsEmpty then
          yield "rejected"
      if page.Repaired then
          yield "repaired"
      if
          page.Rolls
          |> List.exists (function
              | Refused _ -> true
              | _ -> false)
          || page.Actions |> List.exists _.Kind.IsImpossible
      then
          yield "refused"
      if rejections |> List.exists (fun rejection -> rejection.Errors |> List.exists Denials.isDenial) then
          yield "denied"
      yield! guards
      yield! uncertain threshold calls page.Number ]

/// Every turn page worth a label (not the opening, not a page with no words), oldest first.
let candidates (threshold: float) (source: Source) =
    source.Pages
    |> List.indexed
    |> List.choose (fun (index, page) ->
        if page.Number = 0 || String.IsNullOrWhiteSpace page.Input then
            None
        else
            match reasons threshold source.Calls page with
            | [] -> None
            | found ->
                Some
                    { Story = source.Story
                      Page = page
                      Before = List.take index source.Pages
                      Reasons = found })

// ---------- Writing ----------

let private d20s (page: Page) =
    page.Rolls
    |> List.collect (function
        | Checked(_, _, _, roll, _) -> roll.Faces
        | Contested(_, roll, _, opposing, _) -> roll.Faces @ opposing.Faces
        | Attacked(_, _, _, roll, _, _, _, _) -> roll.Faces
        | _ -> [])

/// The Resolver set's inputs for a page: its actions and the dice to roll them with, or why the page cannot be a
/// Resolver item. The dice are the page's d20 faces, which must give the page's own rolls again (a page saves no damage
/// dice). A page that rolled no d20 gets a 1, a face of every die, so a draw the answer asks for does not throw.
let private resolverInputs (before: World) (page: Page) =
    let dice = d20s page

    let replays () =
        try
            let links = page.Interpreted |> Option.bind _.Links |> Option.defaultValue []

            (Mechanics.runLinked None RulingAnswers.none links (Rng.fixedRolls dice) before page.Actions).Rolls =
                page.Rolls
        with _ ->
            false

    if page.Actions.IsEmpty then Error "it has no actions"
    elif not (replays ()) then Error "its rolls do not replay"
    else Ok(page.Actions, (if dice.IsEmpty then [ 1 ] else dice))

let private indented =
    JsonSerializerOptions(WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping)

/// The candidate file's text: the item (labels blank), what happened on the page, and the pages before it.
let private fileText (candidate: Candidate) =
    let page = candidate.Page
    let before = Evolve.ofPages candidate.Before

    let actions, dice = resolverInputs before page |> Result.defaultValue ([], [])

    let item: PlayItems.ItemLine =
        { fixture = PlayItems.idOf candidate.Before page.Input
          half = PlayItems.halfOf page.Input
          input = page.Input
          label = ""
          actions = actions
          dice = dice
          labels = [] }

    let file =
        {| about =
            "A page from play (#229, docs/evals.md \"Items from play\"). Write `label` (Interpreter set) or `labels` (Resolver set), then commit this file to evals/labelled/play/. Frozen once committed."
           items = [ item ]
           happened =
            {| story = candidate.Story
               page = page.Number
               reasons = candidate.Reasons
               screen = DmScreen.ofPage false before page [] |}
           pages = candidate.Before |}

    match JsonNode.Parse(Json.serialize file) with
    | NonNull node -> node.ToJsonString indented + "\n"
    | Null -> failwith "an item serialised to nothing"

/// The candidates named by `<story>:<page>[,...]` (a bare `<page>` when the folder holds one story).
let choose (sources: Source list) (found: Candidate list) (wanted: string) =
    wanted.Split(',', StringSplitOptions.RemoveEmptyEntries ||| StringSplitOptions.TrimEntries)
    |> Array.toList
    |> List.map (fun name ->
        let story, number =
            match name.LastIndexOf ':', sources with
            | -1, [ only ] -> only.Story, name
            | -1, _ -> "", name
            | at, _ -> name.Substring(0, at), name.Substring(at + 1)

        match
            found
            |> List.tryFind (fun candidate -> candidate.Story = story && string candidate.Page.Number = number)
        with
        | Some candidate when candidate.Page.Round.IsSome ->
            Error $"'{name}' is a fight round page: its items are the fight orders set's shape, not written here"
        | Some candidate -> Ok candidate
        | None -> Error $"'{name}' is not a listed page (<story>:<page>)")
    |> List.sequenceResultM

/// Writes each candidate to `<out>/<id>.json`, never over a file that is there or an item already committed. One line
/// per candidate saying what was done.
let write (out: string) (committed: string) (chosen: Candidate list) =
    Directory.CreateDirectory out |> ignore

    chosen
    |> List.map (fun candidate ->
        let name = PlayItems.idOf candidate.Before candidate.Page.Input + ".json"
        let path = Path.Combine(out, name)
        let where = $"{candidate.Story}:{candidate.Page.Number}"

        if File.Exists(Path.Combine(committed, name)) then
            $"{where}: already committed as {name}"
        elif File.Exists path then
            $"{where}: already written, left as it is: {path}"
        else
            File.WriteAllText(path, fileText candidate)

            let sets =
                match resolverInputs (Evolve.ofPages candidate.Before) candidate.Page with
                | Ok _ -> ""
                | Error why -> $", Interpreter only: {why}"

            $"{where}: written ({PlayItems.halfOf candidate.Page.Input}{sets}): {path}")

/// The listing: one line per candidate, then the counts by reason.
let private listing (sources: Source list) (found: Candidate list) =
    let turns =
        sources
        |> List.sumBy (fun source -> source.Pages |> List.filter (fun page -> page.Number > 0) |> List.length)

    let lines =
        found
        |> List.map (fun candidate ->
            let round = if candidate.Page.Round.IsSome then " (round)" else ""
            let why = String.Join(" ", candidate.Reasons)
            $"{candidate.Story}:{candidate.Page.Number}{round}  [{why}]  {candidate.Page.Input}")

    // "uncertain:opened=0.55" counts as "uncertain:opened".
    let counts =
        found
        |> List.collect (fun candidate ->
            candidate.Reasons |> List.map (fun reason -> reason.Split('=')[0]) |> List.distinct)
        |> List.countBy id
        |> List.sortByDescending snd
        |> List.map (fun (reason, count) -> $"  {reason}: {count}")

    let missing =
        [ if sources |> List.forall (fun source -> source.Calls.IsEmpty) then
              yield "No calls.jsonl: uncertain side questions cannot be listed."
          if sources |> List.forall (fun source -> source.Pages |> List.forall _.Interpreted.IsNone) then
              yield "No Interpreter traces on these pages: guards and dropped actions cannot be listed." ]

    lines
    @ [ $"{found.Length} candidates in {turns} turn pages of {sources.Length} stories" ]
    @ counts
    @ missing

/// List a folder's candidates, or with `wanted` write those pages. Exit code.
let run (folder: string) (threshold: float) (wanted: string option) (out: string) (committed: string) =
    let outcome =
        result {
            let! sources = read folder
            let found = sources |> List.collect (candidates threshold)

            match wanted with
            | None -> return listing sources found
            | Some wanted ->
                let! chosen = choose sources found wanted
                return write out committed chosen
        }

    match outcome with
    | Ok lines ->
        lines |> List.iter (printfn "%s")
        0
    | Error problem ->
        eprintfn "ERROR: %s" problem
        1
