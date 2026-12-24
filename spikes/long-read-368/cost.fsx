/// #368: what the storyteller is shown, and what it would cost to show more. No model; tokens are characters / 4.
///   dotnet fsi spikes/long-read-368/cost.fsx
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = @"I:\Repos\RPGGen\evals\runs"
let tokens (text: string) = float text.Length / 4.0

let story (run: string) (scenario: string) (seed: int) =
    let pages =
        File.ReadAllLines(Path.Combine(runs, run, "pages.jsonl"))
        |> Array.toList
        |> List.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> List.filter (fun line -> line.Scenario = scenario && line.Seed = seed)
        |> List.map _.Page

    match Metrics.endOf pages with
    | Some ending -> pages |> List.filter (fun page -> page.Number <= ending.Page)
    | None -> pages

let lines (texts: string seq) = texts |> Seq.map (fun text -> "- " + text + "\n") |> String.concat ""

let measures (earlier: Page list) (page: Page) =
    let after = Evolve.ofPages (earlier @ [ page ])
    let writing = String.concat "\n" [ page.Beat; page.Summary ]
    let seen = PlayersView.seenOn earlier page.Events writing after
    let world = seen.World
    let npcs = world.Characters.Values |> Seq.filter (fun person -> person.Kind = NonPlayer && PlayersView.showsCharacter seen person.Id) |> Seq.toList
    let here, away = npcs |> List.partition (fun person -> person.Location = world.PartyLocation)
    let last = List.last earlier

    let paragraph =
        last.Narration.Split([| "\n\n" |], StringSplitOptions.RemoveEmptyEntries) |> Array.tryLast |> Option.defaultValue ""

    let looseAway =
        world.Items.Values
        |> Seq.choose (fun item ->
            match item.Holder with
            | InLocation place when place <> world.PartyLocation && not (item.Tags.Contains "destroyed") && PlayersView.showsItem seen item.Id -> Some $"{item.Name} ({Id.location place})"
            | _ -> None)

    let repeated (texts: string list) = tokens (lines texts) - tokens (lines (List.distinct texts))

    [ "request (slice)", tokens (Slice.narratorsState seen earlier)
      "story so far", tokens (String.concat "\n" (Slice.storySoFar earlier))
      "facts and lore", tokens (lines world.Lore) + tokens (lines [ for KeyValue(key, value) in world.Facts -> $"{key} = {value}" ])
      "lore said twice", repeated world.Lore
      "+ last page's words", tokens last.Narration
      "+ last page's last paragraph", tokens paragraph
      "+ looks of people here", tokens (lines (here |> List.map _.Visual))
      "+ one line on people elsewhere", tokens (lines (away |> List.map (fun person -> $"{person.Attitude}, {person.Life}. {person.Description}")))
      "+ things left elsewhere", tokens (lines looseAway) ]

let all =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "stories.txt"))
    |> Array.toList
    |> List.filter (fun line -> line.Trim() <> "")
    |> List.collect (fun line ->
        let parts = line.Split ' '
        let pages = story parts[0] parts[1] (int parts[2])

        [ for page in pages do
              if page.Number > 0 then
                  let earlier = pages |> List.filter (fun other -> other.Number < page.Number)
                  (page.Number - 1) / 20, measures earlier page ])

let bands = [ 0; 1; 2 ]
printfn "%-34s %8s %8s %8s  (mean tokens per page)" "" "1-20" "21-40" "41-60"

for name in all.Head |> snd |> List.map fst do
    let mean band = all |> List.filter (fun (other, _) -> other = band) |> List.averageBy (fun (_, row) -> row |> List.find (fst >> (=) name) |> snd)
    printfn "%-34s %8.0f %8.0f %8.0f" name (mean bands[0]) (mean bands[1]) (mean bands[2])
