// The plotter's half of docs/design/plan-steps.md (#561), offline: the plotter's requests of every saved story, on two
// builds. The words that #561 takes out or changes are put in their new form first, so the same story gives the same line
// on both builds if nothing else differs. Run it in a checkout of each build and compare the two outputs.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/plan-steps/requests.fsx > <file>
#load "../refs.fsx"

open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private hash (text: string) =
    (SHA256.HashData(Encoding.UTF8.GetBytes(text.ReplaceLineEndings "\n")) |> System.Convert.ToHexString).Substring(0, 16)

/// Each thing that #561 changes in a request, and nothing else.
let private changes =
    [ @"(?m)^(- .*) \(\d+ of \d+ steps done\)$", "$1"
      @"(?m)^  \d+\. .* \((to come|done)\)\n", ""
      @"(?m)^CLOCKS:$", "AIMS AND DANGERS:"
      @", the front (far from its end|rising|close to its end)\.", "."
      @"(?m)^- Clocks: one new clock\.$", "- Aims: one new aim."
      @"(?m)^- Clocks: none now", "- Aims: none now" ]

let private asNew (text: string) =
    changes
    |> List.fold (fun (text: string) (pattern, by) -> Regex.Replace(text, pattern, by)) (text.ReplaceLineEndings "\n")

let private wants: Notebook.Needs list =
    [ { Scene = true; Secret = true; Clock = true }
      { Scene = true; Secret = true; Clock = false }
      { Scene = true; Secret = false; Clock = false } ]

/// The requests after the story's middle page and its last: their hash in the new form, and their length as they are.
let private line (name: string) (pages: Page list) =
    let after (count: int) =
        let pages = pages |> List.truncate count
        let world = Evolve.ofPages pages
        let asked = wants |> List.map (fun wanted -> NotebookPrompts.plotUser world pages wanted None)
        let resolver = NotebookPrompts.notebookNote world pages false false false
        hash (asked |> List.map asNew |> String.concat "\n"), hash resolver, asked.Head.Length

    let middle, middleNote, _ = after (max 1 (pages.Length / 2))
    let last, lastNote, length = after pages.Length
    $"{name}\t{middle} {last}\t{middleNote} {lastNote}\t{length}"

let private fixedTexts =
    let system =
        NotebookPrompts.plotter.Split '\n'
        |> Array.filter (fun line -> not (line.StartsWith "- A clock is" || line.StartsWith "- An aim is"))
        |> String.concat "\n"

    [ $"plotter's rules but the one line\t{hash system}\t\t{NotebookPrompts.plotter.Length}"
      $"the story plan's schema\t{hash (Schema.arcSpine.ToString())}\t\t0" ]

let private stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.sort
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        let name = Path.GetFileName run

        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok stories ->
                [| for scenario, seed, pages in stories do
                       if not pages.IsEmpty then
                           line $"{name} {scenario}/{seed}" pages |]
            | Error _ -> [| $"UNREADABLE {name}\t\t\t0" |]
        with _ ->
            [| $"UNREADABLE {name}\t\t\t0" |])

fixedTexts |> List.iter (printfn "%s")
stories |> Array.iter (printfn "%s")
