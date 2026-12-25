// #486 test B: a loss forced on the opening of each saved story, and the clue moved by the real step (HealStep.step).
//   bash spikes/heal-486/run.sh .run/heal-build ask.fsx --check <pages.jsonl>...        the cases, no model
// Shared cases are in cases.fsx since the test was read; the test itself ran before that, with the same code in this file.
//   bash spikes/heal-486/run.sh .run/heal-build ask.fsx <out folder> <pages.jsonl>...   asks Gemma; writes sheet.md and key.txt
//   bash spikes/heal-486/run.sh .run/heal-build ask.fsx <out folder> --make <worlds.json>  first writes the openings, one at a time
//     (<out>/pages.jsonl, kept as they land, so a second start goes on), until there are 24 cases or 32 minutes are gone.
// The whole job stops asking at 37 minutes. HEAL_FAKE=1: canned answers for the clues, to test the script without a model.
// `--samples <pages.jsonl>` at the end: openings of the sample worlds, for the six items that are wrong on purpose (no model).
// One case a world: the first story of each title. `sheet.md` is for the blind readers (reader.md).
#load "openings.fsx" "cases.fsx"

open System
open System.IO
open System.Text.Json
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Cases

let args, samples =
    let all = fsi.CommandLineArgs |> Array.skip 1

    match Array.tryFindIndex ((=) "--samples") all with
    | Some at -> Array.truncate at all, Array.skip (at + 1) all
    | None -> all, [||]

let out = args[0]
let enough = 24
let makingSeconds, wholeSeconds = 32.0 * 60.0, 37.0 * 60.0
let whole = Diagnostics.Stopwatch.StartNew()
let fake = Environment.GetEnvironmentVariable "HEAL_FAKE" = "1"
let engine = lazy (Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults)

/// Openings as play writes them, with the plan and the notebook, until there are cases enough.
let made (worlds: string) =
    let file = Path.Combine(out, "pages.jsonl")
    Directory.CreateDirectory out |> ignore
    let soFar () = if File.Exists file then casesOf (openingsOf true [| file |]) else [||]
    let written = if File.Exists file then File.ReadAllText file else ""

    for world in JsonDocument.Parse(File.ReadAllText worlds).RootElement.EnumerateArray() do
        let id, spec = Openings.written world

        if not (written.Contains $"\"{id}\"") && whole.Elapsed.TotalSeconds < makingSeconds && soFar().Length < enough then
            let clock = Diagnostics.Stopwatch.StartNew()

            try
                let writer = ArcStep.writer engine.Value

                match (Pipeline.openingWith (Some writer) engine.Value spec ignore CancellationToken.None).GetAwaiter().GetResult() with
                | Error error -> printfn "%s: no opening: %A" id error
                | Ok page ->
                    let step = (PlotStep.plotStep (PlotStep.plotter engine.Value) [ page ] CancellationToken.None).GetAwaiter().GetResult()

                    Jsonl.append
                        file
                        ({ Scenario = id
                           Seed = 1
                           Page =
                             { page with
                                 Plotted = step.Notebook |> Option.orElse page.Plotted
                                 Arced = (if step.Arc.IsEmpty then page.Arced else Some step.Arc) } }
                        : Scorecard.SavedPage)
                    |> ignore

                    printfn "%s: %.0f s; %d cases (%.0f s in all) %s" id clock.Elapsed.TotalSeconds (soFar().Length) whole.Elapsed.TotalSeconds (Option.defaultValue "" step.Problem)
            with error ->
                printfn "%s: failed: %s" id error.Message

    [| file |]

let files =
    match Array.tryFindIndex ((=) "--make") args with
    | Some at -> made args[at + 1]
    | None -> Array.skip 1 args

let openings = openingsOf true files
let cases = casesOf openings |> Array.truncate enough
printfn "%d openings with a notebook, one a world; %d cases: %A" openings.Length cases.Length (cases |> Array.countBy (fun (kind, _, _, _) -> kind))
printfn "carriers a case: %A" (cases |> Array.map (fun (_, _, _, loss) -> loss.Carriers.Length) |> Array.countBy id |> Array.sort)

/// Six items that are wrong on purpose, two of each fault, on pages that no real item has: the readers' eye is measured too.
let spoiled =
    let openings = openingsOf false samples
    let cases = casesOf openings
    printfn "sample worlds: %d openings, %d cases: %A" openings.Length cases.Length (cases |> Array.countBy (fun (kind, _, _, _) -> kind))

    cases
    |> Array.choose (fun (kind, pages, world, loss) ->
        world.Notebook.Secrets
        |> List.filter (fun secret -> secret.Truth <> loss.Secret.Truth)
        |> List.tryPick (_.Clues >> List.tryHead)
        |> Option.map (fun other -> kind, pages, world, loss, other.Text))
    |> Array.truncate 6
    |> Array.mapi (fun index (kind, pages, world, loss, other) ->
        let fault, text =
            match index % 3 with
            | 0 -> "the clue of another secret", other
            | 1 -> "the lost holder tells or shows it whole", $"{Healing.siteName world loss.Clue.Site} comes up, well and friendly, and gives it: {loss.Clue.Text}"
            | _ -> "the secret outright", loss.Secret.Truth

        fault, (kind, pages, world, loss, loss.Carriers.Head.Site, text))
    |> List.ofArray

printfn "wrong on purpose: %A" (spoiled |> List.map fst)

if out <> "--check" then
    let writer: HealStep.Writer =
        if fake then
            fun holders _ _ -> Threading.Tasks.Task.FromResult(Ok { Holder = holders.Head; Clue = "canned words" })
        else
            (PlotStep.plotter engine.Value).Heal.Value

    let rows =
        [ for kind, pages, world, loss in cases do
              if whole.Elapsed.TotalSeconds > wholeSeconds then
                  printfn "%s: not asked, out of time" kind
              else

              let clock = Diagnostics.Stopwatch.StartNew()
              let notebook, problem = (HealStep.step writer pages world CancellationToken.None).GetAwaiter().GetResult()
              printfn "%s: %.1f s %s" kind clock.Elapsed.TotalSeconds (Option.defaultValue "" problem)

              match problem with
              | Some _ -> ()
              | None ->
                  let clue = notebook.Secrets[loss.Place.Secret].Clues[loss.Place.Clue]
                  kind, pages, world, loss, clue.Site, clue.Text ]

    printfn "%d asked, %d moved" cases.Length rows.Length

    let mixed =
        (rows |> List.map (fun row -> "", row)) @ spoiled
        |> List.sortBy (fun (_, (_, pages, _, _, _, text)) ->
            Convert.ToHexString(Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes(pages.Head.Narration + text))))

    Directory.CreateDirectory out |> ignore

    if fake then
        for fault, (_, pages, _, _, _, text) in mixed do
            printfn "%s %s" (Convert.ToHexString(Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes(pages.Head.Narration + text)))[0..7]) fault

    let sheet =
        [ for index, (_, (_, pages, world, loss, site, text)) in List.indexed mixed do
              yield $"## {index + 1}\n"
              for page in pages do
                  yield $"**Page {page.Number}.** {page.Narration}\n"
              yield $"- The secret: {loss.Secret.Truth}"
              yield $"- The old clue, with {Healing.siteName world loss.Clue.Site}, who or which {loss.How}: {loss.Clue.Text}"
              yield $"- The new holder: {Healing.siteName world site}"
              yield $"- The new clue: {text}\n" ]

    File.WriteAllLines(Path.Combine(out, "sheet.md"), sheet)
    File.WriteAllLines(Path.Combine(out, "key.txt"), [ for index, (fault, (kind, _, _, loss, site, _)) in List.indexed mixed -> $"{index + 1}\t{kind}\t{loss.Carriers.Length}\t{Healing.siteId site}\t{fault}" ])
