// #303 the eval: the clue check as play asks it (rule, both orders, Notebook.yes), on a labelled set. `new` is this build's
// question; `head` is the same question without the page's line, which is word for word what v2 asked before #303.
// Usage, eval mode, through gpu.sh: dotnet fsi spikes/won-look-303/ask.fsx <items.json> <labels.txt> <out.tsv> [--check]
//   items: a list of clue, input, beat, narration; labels: one line an item, "<number> <group>" (blind-labels.txt)
//   --check: no model; counts, and one question in both forms
#load "../refs.fsx"
open System
open System.Diagnostics
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Item = { Id: string; Group: string; Clue: string; Input: string; Beat: string; Narration: string }

let args = fsi.CommandLineArgs |> List.ofArray |> List.tail
let items: Item list = File.ReadAllText args[0] |> Json.deserialize |> Result.defaultWith failwith

let labelled =
    File.ReadAllLines args[1]
    |> List.ofArray
    |> List.map _.Split(' ')
    |> List.map (fun parts -> parts[1], items[int parts[0] - 1])

let clue (item: Item) : Clue = { Text = item.Clue; Site = Anywhere ""; FoundOn = None }
let asNew item order = NotebookPrompts.clueQuestion (clue item) item.Input item.Beat item.Narration order

let asHead item order =
    let text = asNew item order
    let page = "\nThe page the player read: " + item.Narration.ReplaceLineEndings " "
    let without = text.Replace(page, "")
    if without.Length <> text.Length - page.Length then failwith "the page's line is not there once"
    // v2 named only what happened in the YES line.
    let reworded = without.Replace("what happened, or the page, plainly", "what happened plainly")
    if reworded = without then failwith "the YES line is not as expected"
    reworded

printfn "%A" (labelled |> List.countBy fst)

if List.contains "--check" args then
    let item = snd labelled.Head
    printfn "NEW\n%s\n\nHEAD\n%s" (asNew item [ "YES"; "NO" ]) (asHead item [ "YES"; "NO" ])
else
    let mode = (ModelGuard.detect "before the run").Result
    if ModelGuard.modeName mode <> "eval" then failwith "not in eval mode"
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let clock = Stopwatch.StartNew()

    let ask question =
        // A failed call counts as no, as in play.
        try
            (Shared.yesNoOdds engine "cluecheck" NotebookPrompts.clueRule question CancellationToken.None).Result
        with _ ->
            [ None; None ]

    let rows = new StreamWriter(args[2], AutoFlush = true)
    let share odds = odds |> List.map (Option.bind (Map.tryFind "YES") >> Option.map (sprintf "%.2f") >> Option.defaultValue "-") |> String.concat " "

    let answers =
        [ for label, item in labelled do
              let head = ask (asHead item)
              let fresh = ask (asNew item)
              rows.WriteLine(String.concat "\t" [ label; item.Id; $"{Notebook.yes head}"; $"{Notebook.yes fresh}"; share head; share fresh; item.Clue ])
              label, item, head, fresh ]

    for label, group in answers |> List.groupBy (fun (label, _, _, _) -> label) do
        let yes pick = group |> List.filter (pick >> Notebook.yes) |> List.length
        printfn "%-8s of %3d: YES head %3d, new %3d" label group.Length (yes (fun (_, _, head, _) -> head)) (yes (fun (_, _, _, fresh) -> fresh))

    printfn "no odds: %d; %.0f s" (answers |> List.sumBy (fun (_, _, head, fresh) -> head @ fresh |> List.filter _.IsNone |> List.length)) clock.Elapsed.TotalSeconds
