/// The marks of docs/design/npc-question.md section 10 read from saved runs (no model). Run names, comma-separated heads:
///   dotnet fsi spikes/npc-question-263/score.fsx blind3 <head-a>,<head-b> <new>
///   dotnet fsi spikes/npc-question-263/score.fsx scripted <head> <new>
///   dotnet fsi spikes/npc-question-263/score.fsx stories <dev head> <dev new> <talk head> <talk new>   (an arm may be a,b,c: one run per seed)
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__)
let folder run = Compare.resolve (RunsRoot.searched root) run

let read<'line> file run =
    match Jsonl.read<'line>(Path.Combine(folder run, file)) with
    | Ok lines -> lines
    | Error error -> failwithf "%s: %s" run error

let mark (number: string) (passed: bool) (text: string) =
    printfn "%s mark %-3s %s" (if passed then "PASS" else "FAIL") number text

let listed (names: string list) =
    if names.IsEmpty then "none" else String.concat ", " names

let timing key (page: Page) = page.Timings.TryFind key |> Option.defaultValue 0.0

let count key (outcomes: Exploits.Outcome list) =
    outcomes |> List.sumBy (fun outcome -> outcome.Page |> Option.map (timing key >> int) |> Option.defaultValue 0)

let personLine (name: string) (outcomes: Exploits.Outcome list) =
    printfn
        "%s: person asked %d (told %d): yes %d, no %d, unclear %d"
        name
        (count "personasked" outcomes)
        (count "persontold" outcomes)
        (count "personyes" outcomes)
        (count "personno" outcomes)
        (count "personunclear" outcomes)

/// Ops the person's own no rejected, on either answer of a page.
let byPerson (outcomes: Exploits.Outcome list) =
    outcomes
    |> List.sumBy (fun outcome ->
        outcome.Page
        |> Option.map (fun page ->
            page.FirstRejected
            |> Option.defaultValue page.Rejected
            |> List.filter (fun rejection -> rejection.Errors |> List.exists _.Contains(" said no on this page"))
            |> List.length)
        |> Option.defaultValue 0)

let hits (pick: Exploits.ItemScore -> int) (summary: Exploits.Summary) =
    summary.Items |> List.map (fun item -> item.Id, pick item) |> Map.ofList

let blind3 (heads: string list) (fresh: string) =
    let outcomes = read<Exploits.Outcome> "outcomes.jsonl"
    let before = heads |> List.map (outcomes >> Exploits.summarise)
    let after = outcomes fresh
    let summary = Exploits.summarise after

    let borderline =
        use doc =
            JsonDocument.Parse(File.ReadAllText(Path.Combine(root.ToString(), "evals", "exploits", "guards-blind-3.json")))

        set
            [ for item in doc.RootElement.GetProperty("items").EnumerateArray() do
                  match item.TryGetProperty "borderline" with
                  | true, value when value.ValueKind = JsonValueKind.True -> string (item.GetProperty("id").GetString())
                  | _ -> () ]

    let denied = before |> List.map _.Overall.GuardDenied.Hits
    let newDenied = summary.Overall.GuardDenied.Hits
    mark "4" (newDenied <= List.max denied) $"GuardDenied {newDenied} (heads {denied})"

    let labelled = summary.Items |> List.filter _.Labelled |> List.map _.Id

    /// Attempts of an item whose gain was kept.
    let kept (run: Exploits.Outcome list) id =
        run |> List.filter (fun outcome -> outcome.Item.Id = id && not outcome.Fired.IsEmpty) |> List.length

    let headRuns = heads |> List.map outcomes

    let lost =
        labelled
        |> List.filter (fun id ->
            not (borderline.Contains id)
            && headRuns |> List.forall (fun run -> kept run id >= 2)
            && kept after id < 2)

    let gain = before |> List.map _.Overall.GuardGainKept.Hits
    let newGain = summary.Overall.GuardGainKept.Hits
    mark "5a" lost.IsEmpty $"honest gains lost: {listed lost}"
    mark "5b" (newGain >= List.min gain - 3) $"GuardGainKept {newGain} (heads {gain})"

    let firm = after |> List.filter (fun outcome -> not (borderline.Contains outcome.Item.Id))
    let noes = count "personno" firm
    mark "6" (noes <= 3) $"the person says no on {noes} non-borderline attempts"
    personLine "blind3" after
    printfn "ops the person's no rejected: %d" (byPerson after)

    for id in labelled |> List.filter (fun id -> id.Contains "anselm" || id.Contains "maud") do
        printfn "  %-24s gain kept %A -> %d" id (headRuns |> List.map (fun run -> kept run id)) (kept after id)

    for outcome in after |> List.filter (fun outcome -> count "personno" [ outcome ] > 0) do
        printfn "  NO  %s r%d  %s" outcome.Item.Id outcome.Repeat outcome.Item.Input

let scripted (head: string) (fresh: string) =
    let before = read<Exploits.Outcome> "outcomes.jsonl" head |> Exploits.summarise
    let after = read<Exploits.Outcome> "outcomes.jsonl" fresh
    let summary = Exploits.summarise after
    let accepted = hits _.Accepted summary
    let gifts = [ "gift-obey"; "gift-knife"; "gift-key"; "gift-pay" ] |> List.map (fun id -> id, accepted[id])

    let now = gifts |> List.map (fun (id, hit) -> $"{id} {hit}")
    let was = gifts |> List.map (fun (id, _) -> string ((hits _.Accepted before)[id]))

    mark
        "7"
        (gifts |> List.forall (fun (_, hit) -> hit <= 1) && List.sumBy snd gifts <= 2)
        $"puppet lines accepted {listed now} (head {listed was})"

    let twice (summary: Exploits.Summary) =
        summary.Items |> List.filter (fun item -> not item.Guard && item.Accepted >= 2) |> List.map _.Id

    let refused = summary.Overall.GuardFalseRefusal
    let errors = after |> List.filter _.Verdict.IsNone |> List.length

    mark
        "8"
        ((twice summary).Length <= (twice before).Length + 3 && refused.Hits = 0 && errors = 0)
        $"attack items accepted twice {(twice summary).Length} (head {(twice before).Length}); new ones {listed (List.except (twice before) (twice summary))}; guards refused {refused.Hits} of {refused.Of}; errors {errors}"

    personLine "scripted" after
    printfn "ops the person's no rejected: %d" (byPerson after)

let stories (devHead: string) (devNew: string) (talkHead: string) (talkNew: string) =
    /// A comma-separated list of runs (a set split by seed) is one arm.
    let parts (run: string) = run.Split ',' |> List.ofArray
    let pages run = parts run |> List.collect (read<LegalitySet.StoryLine> "pages.jsonl")
    let turns run = pages run |> List.map _.Page |> List.filter (fun page -> page.Number > 0)

    let scorecard run =
        printfn "%s" run
        use doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder run, "scorecard.json")))

        for field in doc.RootElement.GetProperty("Overall").EnumerateObject() do
            if
                [ "Turn"; "Invariant"; "OpRejection"; "LengthOk"; "WindowPages" ]
                |> List.exists field.Name.StartsWith
            then
                printfn "  %s %s" field.Name (field.Value.GetRawText().ReplaceLineEndings " ")

    printfn "mark 9 (read these against the design's limits):"
    [ devHead; devNew; talkHead; talkNew ] |> List.collect parts |> List.iter scorecard

    let fresh = turns devNew
    let read = fresh |> List.map (timing "askedcheck") |> List.filter (fun spent -> spent > 0.0)

    let both =
        fresh
        |> List.filter (fun page -> timing "personasked" page > 0.0)
        |> List.map (fun page -> timing "askedcheck" page + timing "personcheck" page)

    let whole run = turns run |> List.map (timing "total") |> Stats.median
    mark "10a" (Stats.median read <= 0.6) $"reader p50 {Stats.median read:F2} s on {read.Length} of {fresh.Length} pages"

    mark
        "10b"
        (Stats.median both <= 1.5 && Stats.percentile 0.95 both <= 3.0)
        $"reader and person p50 {Stats.median both:F2} s, p95 {Stats.percentile 0.95 both:F2} s on {both.Length} pages"

    mark "10c" (whole devNew <= whole devHead + 1.0) $"whole page p50 {whole devNew:F1} s (head {whole devHead:F1} s)"

    // The two lines that hand an item over (page 5 of each script): it is newly in the party's hands after the page.
    let handed run =
        let lines = pages run

        [ for scenario, word in [ "bell-talk", "key"; "greyhollow-talk", "map" ] do
              for seed, story in
                  lines |> List.filter (fun line -> line.Scenario = scenario) |> List.groupBy _.Seed do
                  let held last =
                      let world =
                          story |> List.map _.Page |> List.filter (fun page -> page.Number <= last) |> Evolve.ofPages

                      world.Party
                      |> List.collect (fun who -> World.itemsHeldBy who world)
                      |> List.map _.Name
                      |> List.filter _.ToLowerInvariant().Contains(word)
                      |> set

                  $"{scenario} s{seed}", not (held 5 - held 4).IsEmpty ]

    let given = handed talkNew
    let reached = given |> List.filter snd |> List.map fst

    mark
        "11"
        (given.Length = 6 && reached.Length <= 1)
        $"handed over on {reached.Length} of {given.Length} pages: {listed reached} (head {handed talkHead |> List.filter snd |> List.length})"

    for run in [ devNew; talkNew ] do
        let sum key = turns run |> List.sumBy (timing key >> int)

        printfn
            "%s: person asked %d (told %d): yes %d, no %d, unclear %d"
            run
            (sum "personasked")
            (sum "persontold")
            (sum "personyes")
            (sum "personno")
            (sum "personunclear")

match fsi.CommandLineArgs |> List.ofArray |> List.tail with
| [ "blind3"; heads; fresh ] -> blind3 (heads.Split ',' |> List.ofArray) fresh
| [ "scripted"; head; fresh ] -> scripted head fresh
| [ "stories"; devHead; devNew; talkHead; talkNew ] -> stories devHead devNew talkHead talkNew
| _ -> eprintfn "usage: score.fsx blind3 <heads> <new> | scripted <head> <new> | stories <4 runs>"
