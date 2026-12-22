// Run once: build src/RPGGen.Eval, then `dotnet fsi spikes/options-298/freeze.fsx`. No model.
// Freezes the blind sample (evals/options/<story>, evals/labelled/options-blind.json): pages of eval runs of 22 Dec picked
// by a rule, never read. The tuning sample is the frozen stories of evals/ask made for #121, each at its last page.
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let repo = Path.GetFullPath(__SOURCE_DIRECTORY__ + "/../..")
let stories = Store.StoriesRoot(Path.Combine(repo, "evals", "options"))
let dev = "20261222-101011-249-m-dev-new"

let soak =
    [ "20261222-033209-soak32-compass-cooperative"
      "20261222-035919-soak32-greyhollow-adversarial"
      "20261222-042642-soak32-bell-chaotic"
      "20261222-050626-soak32-compass-adversarial"
      "20261222-062650-soak32-greyhollow-cooperative"
      "20261222-070119-soak32-compass-chaotic" ]

let runStories run =
    File.ReadAllLines(Path.Combine(RunsRoot.folder repo, run, "pages.jsonl"))
    |> Array.toList
    |> List.choose (Json.deserialize<Harvest.RunLine> >> Result.toOption)
    |> List.groupBy (fun line -> line.Scenario, line.Seed)
    |> List.map (fun (key, lines) -> key, lines |> List.map _.Page |> List.sortBy _.Number)

/// A panel could show after this page (no fight, a hero who can act, the story open), and the DM hides something there.
let eligible (pages: Page list) =
    let world = Evolve.ofPages pages

    world.Combat.IsNone
    && (Commands.defaultActor world).IsSome
    && not (StoryArc.closed world)
    && (world.Notebook.Secrets |> List.exists _.EarnedOn.IsNone
        || not (PlayersView.unrevealed pages "" world).IsEmpty)

/// One eligible page from `first` to `last`, by the hash of the story's name.
let pick (story: string) (first: int) (last: int) (pages: Page list) =
    [ for number in first .. min last (pages.Length - 1) do
          if eligible (List.truncate (number + 1) pages) then
              number ]
    |> function
        | [] -> None
        | numbers -> Some numbers[int (Rng.hashText $"298-{story}-{first}" % uint64 numbers.Length)]

let devStories = runStories dev

let wanted =
    [ for (scenario, seed), pages in devStories do
          if seed = 2 then
              $"{scenario}-s{seed}", seed, pages, [ (1, 12) ]
          elif seed = 3 && List.contains scenario [ "bell-canals"; "compass-shore"; "compass-trouble"; "greyhollow-descent" ] then
              $"{scenario}-s{seed}", seed, pages, [ (0, 0) ]
      for run in soak do
          for (scenario, seed), pages in runStories run do
              $"{scenario}-s{seed}", seed, pages, [ 5, 20; 21, 40 ] ]

let items =
    [ for story, seed, pages, spans in wanted do
          let numbers = spans |> List.choose (fun (first, last) -> pick story first last pages)

          if numbers.Length < spans.Length then
              printfn "%s: %d of %d pages" story numbers.Length spans.Length

          if not numbers.IsEmpty then
              match Images.export stories story seed None None (List.truncate (List.max numbers + 1) pages) with
              | Ok _ -> ()
              | Error error -> failwithf "%s: %s" story error

              for number in numbers -> {| story = story; page = number |} ]

File.WriteAllText(
    Path.Combine(repo, "evals", "labelled", "options-blind.json"),
    JsonSerializer.Serialize({| items = items |}, JsonSerializerOptions(WriteIndented = true)) + "\n"
)

let tuning =
    Directory.GetDirectories(Path.Combine(repo, "evals", "ask"))
    |> Array.toList
    |> List.filter (fun folder -> Text.RegularExpressions.Regex.IsMatch(folder, @"-s\d$"))
    |> List.map (fun folder ->
        {| story = string (Path.GetFileName folder)
           page = File.ReadAllLines(Path.Combine(folder, "pages.jsonl")).Length - 1 |})

File.WriteAllText(
    Path.Combine(repo, "evals", "labelled", "options.json"),
    JsonSerializer.Serialize({| items = tuning |}, JsonSerializerOptions(WriteIndented = true)) + "\n"
)

printfn "%d blind, %d tuning: %A" items.Length tuning.Length (items |> List.map (fun item -> item.story, item.page))
