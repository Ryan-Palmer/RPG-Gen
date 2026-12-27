// #435: one hero goes and the whole party is moved. Every page of every saved story run, read as raw JSON (a branch's own
// cases stop the typed reader). No model.
//   dotnet fsi spikes/one-goes-435/draw.fsx <folder>   lines.txt for two blind labellers (leave-brief.md), key.jsonl
#load "../refs.fsx"

open System
open System.Diagnostics
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line =
    { Id: string
      Run: string
      Commit: string
      Truths: bool // #507's notes in the build
      Button: bool // the button's note and #523
      Story: string
      Page: int
      Moved: bool
      Sent: bool // the dropped question of #435 sent them
      BySide: bool // the older move question (#182) moved them
      Repaired: bool
      Drawn: bool // moved: every page; stayed: drawn by chance
      Input: string }

let root = "I:/Repos/RPGGen/evals/runs"
let folder = Directory.CreateDirectory(fsi.CommandLineArgs[1]).FullName

let commitOf run =
    let file = $"{root}/{run}/scorecard.json"
    if File.Exists file then Regex.Match(File.ReadAllText file, "\"GitCommit\": *\"([^\"-]*)").Groups[1].Value else ""

let holds =
    let known = Collections.Concurrent.ConcurrentDictionary<string * string, bool>()

    fun (change: string) (commit: string) ->
        commit <> ""
        && known.GetOrAdd(
            (change, commit),
            fun _ ->
                use git = Process.Start("git", $"merge-base --is-ancestor {change} {commit}")
                git.WaitForExit()
                git.ExitCode = 0
        )

let tryGet (name: string) (element: JsonElement) =
    match element.ValueKind with
    | JsonValueKind.Object ->
        match element.TryGetProperty name with
        | true, value when value.ValueKind <> JsonValueKind.Null -> Some value
        | _ -> None
    | _ -> None

/// The scenarios played by exactly two heroes, from the runs that the typed reader can read.
let pairs =
    Directory.GetDirectories root
    |> Array.toList
    |> List.filter (fun dir -> Path.GetFileName(dir).CompareTo "20261221" > 0 && Directory.Exists $"{dir}/stories")
    |> List.collect (fun dir -> StoryJudge.readStories dir |> Result.defaultValue [])
    |> List.choose (fun story ->
        story.Pages
        |> List.tryHead
        |> Option.map (fun opening -> story.Scenario, (Evolve.fold Evolve.empty (Evolve.pageEvents opening)).Party.Length))
    |> List.groupBy fst
    |> List.filter (snd >> List.forall (fun (_, count) -> count = 2))
    |> List.map fst
    |> Set.ofList

let all =
    [ for dir in Directory.GetDirectories root |> Array.sort do
          let run = Path.GetFileName dir

          if Directory.Exists $"{dir}/stories" && File.Exists $"{dir}/pages.jsonl" then
              let commit = commitOf run

              for text in File.ReadLines $"{dir}/pages.jsonl" do
                  use json = JsonDocument.Parse text
                  let saved = json.RootElement
                  let page = saved.GetProperty "Page"
                  let input = page.GetProperty("Input").GetString()
                  let scenario = saved.GetProperty("Scenario").GetString()
                  let timing (name: string) = page |> tryGet "Timings" |> Option.bind (tryGet name) |> Option.exists (fun count -> count.GetDouble() > 0.)

                  if pairs.Contains scenario && page.GetProperty("Number").GetInt32() > 0 && input <> "" && not (input.StartsWith "/") && (tryGet "Round" page).IsNone then
                      { Id = page.GetProperty("Narration").GetString()
                        Run = run
                        Commit = commit
                        Truths = holds "82465a765" commit
                        Button = holds "50ae6c805" commit
                        Story = $"""{scenario}/{saved.GetProperty("Seed").GetRawText()}"""
                        Page = page.GetProperty("Number").GetInt32()
                        Moved = page.GetProperty("Events").EnumerateArray() |> Seq.exists (fun event -> (tryGet "PartyMoved" event).IsSome)
                        Sent = timing "leavesent"
                        BySide = timing "movemade"
                        Repaired = page.GetProperty("Repaired").GetBoolean()
                        Drawn = false
                        Input = input } ]
    |> List.distinctBy (fun line -> line.Input, line.Id)

let moved, stayed = all |> List.partition _.Moved
let stayedNew, stayedOld = stayed |> List.partition _.Button
let random = Random 4354
let few count lines = lines |> List.randomShuffleWith random |> List.truncate count

let lines =
    moved @ few 500 stayedNew @ few 500 stayedOld
    |> List.randomShuffleWith random
    |> List.mapi (fun index line -> { line with Id = $"G{index + 1:D4}" })

File.WriteAllLines($"{folder}/key.jsonl", lines |> List.map Json.serialize)
File.WriteAllLines($"{folder}/lines.txt", lines |> List.map (fun line -> line.Id + "\t" + line.Input.ReplaceLineEndings " "))

for name, ofGroup in all |> List.groupBy (fun line -> if line.Button then "button" elif line.Truths then "truths" else "before") do
    printfn "%s: %d pages, %d moved, %d runs" name ofGroup.Length (ofGroup |> List.filter _.Moved |> List.length) (ofGroup |> List.distinctBy _.Run |> List.length)

printfn "%d lines drawn" lines.Length

/// Second draw, like with like: the stories that a player-bot wrote over 20 pages and more (`-long`, `-curious` and the like), whose lines give each
/// hero something to do. Every line of the new builds and 700 by chance of the old, those labelled already left out.
let written (line: Line) = [ "-long/"; "-curious/" ] |> List.exists line.Story.Contains

for name, ofGroup in all |> List.filter written |> List.groupBy (fun line -> if line.Button then "button" elif line.Truths then "truths" else "before") do
    printfn "written, %s: %d pages, %d moved, %d stories" name ofGroup.Length (ofGroup |> List.filter _.Moved |> List.length) (ofGroup |> List.distinctBy (fun line -> line.Run, line.Story) |> List.length)
    for family, lines in ofGroup |> List.groupBy (fun line -> line.Story.Split('/')[0]) do
        printfn "    %s: %d pages, %d moved" family lines.Length (lines |> List.filter _.Moved |> List.length)
let done' = lines |> List.map _.Input |> Set.ofList
let more = all |> List.filter (fun line -> written line && not line.Moved && not (done'.Contains line.Input))
let moreNew, moreOld = more |> List.partition (fun line -> line.Button || line.Truths)
printfn "still to label: new %d, old %d" moreNew.Length moreOld.Length

// The new builds' lines all have two labels from #435's story tests, so only the old need more.
File.WriteAllLines(
    $"{folder}/more.txt",
    moreOld |> List.distinctBy _.Input |> few 480 |> List.mapi (fun index line -> $"H{index + 1:D3}\t" + line.Input.ReplaceLineEndings " ")
)

File.WriteAllLines($"{folder}/written.jsonl", all |> List.filter written |> List.map Json.serialize)
