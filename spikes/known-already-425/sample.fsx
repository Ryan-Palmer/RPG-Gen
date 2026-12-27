// #493: pages on which somebody who stood with the party when the last page ended, and whom that page told of, is told of again.
// A sample drawn by a hash, for blind readers: the page before and the page. Only runs whose build has #393's last page. No model.
//   dotnet fsi spikes/known-already-425/sample.fsx <out.json> <commit of #393> [unnamed]
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let commit393 = fsi.CommandLineArgs[2]
/// With a third word: the pages that do NOT name them ("a silhouette stepped into view").
let unnamed = fsi.CommandLineArgs.Length > 3

type Row = { N: int; Run: string; Story: string; Page: int; Kind: string; Who: string list; Before: string; Input: string; Told: string; Beat: string }

let git (arguments: string) =
    let start = System.Diagnostics.ProcessStartInfo("git", arguments, RedirectStandardOutput = true, RedirectStandardError = true)
    use running = System.Diagnostics.Process.Start start
    running.StandardOutput.ReadToEnd() |> ignore
    running.WaitForExit()
    running.ExitCode = 0

let hasLastPage (folder: string) =
    let card = Path.Combine(folder, "scorecard.json")

    File.Exists card
    && (let found = Regex.Match(File.ReadAllText card, "\"GitCommit\": *\"([0-9a-f]+)")
        found.Success && git $"merge-base --is-ancestor {commit393} {found.Groups[1].Value}")

let folders =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> string (Path.GetFileName folder) >= "20261224" && File.Exists(Path.Combine(folder, "pages.jsonl")) && hasLastPage folder)

let older =
    Directory.GetDirectories runs
    |> Array.except folders
    |> Array.collect (fun folder -> Directory.GetFiles(folder, "pages.jsonl"))
    |> Array.Parallel.collect (fun file ->
        [| for line in File.ReadLines file do
               for told in Regex.Matches(line, "\"Narration\":\"((?:[^\"\\\\]|\\\\.)*)\"") do
                   try yield System.Text.Json.JsonSerializer.Deserialize<string>("\"" + told.Groups[1].Value + "\"") with _ -> () |])
    |> Set.ofArray

let rowsOf (run: string) (story: string) (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for index, page in List.indexed pages do
          if page.Number > 0 && index > 0 && not (older.Contains page.Narration) then
              let last, before = pages[index - 1], worlds[index]

              let standing =
                  World.present before
                  |> List.filter (fun one ->
                      one.Kind = NonPlayer
                      && one.Life = Alive
                      && not (one.Tags.Contains "hidden")
                      && PlayersView.named one.Name last.Narration
                      && PlayersView.named one.Name page.Narration <> unnamed)
                  |> List.map _.Name

              if not standing.IsEmpty then
                  let kind =
                      match page.Round, last.Round with
                      | Some _, None -> "first round"
                      | Some _, Some _ -> "later round"
                      | None, _ -> "turn"

                  { N = 0; Run = run; Story = story; Page = page.Number; Kind = kind; Who = standing; Before = last.Narration; Input = page.Input; Told = page.Narration; Beat = page.Beat } ]

let all =
    folders
    |> Array.Parallel.collect (fun folder ->
        try
            match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
            | Ok stories -> [| for scenario, seed, pages in stories do yield! rowsOf (Path.GetFileName folder) $"{scenario} s{seed}" pages |]
            | Error _ -> [||]
        with _ -> [||])
    |> Array.toList
    |> List.distinctBy _.Told

for kind, some in all |> List.groupBy _.Kind do printfn $"{kind}: {some.Length} pages in {some |> List.distinctBy (fun row -> row.Run, row.Story) |> List.length} stories"

let mix (text: string) = System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes text))

let sample =
    (if unnamed then [ "turn", 45; "first round", 15 ] else [ "turn", 90; "first round", 30; "later round", 30 ])
    |> List.collect (fun (kind, most) ->
        all
        |> List.filter (fun row -> row.Kind = kind)
        |> List.groupBy (fun row -> row.Run, row.Story)
        // At most two from one story.
        |> List.collect (snd >> List.sortBy (fun row -> mix row.Told) >> List.truncate 2)
        |> List.sortBy (fun row -> mix ("493" + row.Told))
        |> List.truncate most)
    |> List.sortBy (fun row -> mix ("order" + row.Told))
    |> List.mapi (fun index row -> { row with N = index + 1 })

File.WriteAllText(fsi.CommandLineArgs[1], Json.serialize sample)
printfn $"runs {folders.Length}; sample {sample |> List.countBy _.Kind}"
