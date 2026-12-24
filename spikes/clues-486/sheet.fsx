// #486 offline (no model): the opening and the first five turn pages of 30 saved stories, for readers who know nothing
// of the arc, and the key code scores them by. Ordinary openings, runs since 22 December, one story for each opening
// text, picked by a hash of it.
// The sheet and the key hold pages, so they go to .run/ and are not committed.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/clues-486/sheet.fsx <out folder>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]
let isTurn (page: Page) = page.Number > 0 && page.Round.IsNone

let ordinary =
    set
        [ "compass-shore"; "compass-trouble"; "compass-woods"; "compass-long"
          "bell-trouble"; "bell-night"; "bell-canals"; "bell-long"
          "greyhollow-descent"; "greyhollow-trouble"; "greyhollow-long" ]

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= "20261222" && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        let read =
            try
                Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.mapError string
            with error ->
                Error error.Message

        match read with
        | Error _ -> [||]
        | Ok stories ->
            [| for scenario, _, story in stories do
                   let story = List.ofSeq story

                   let first =
                       story |> List.tryFindIndex (fun page -> page.Number = 5) |> Option.map (fun index -> List.truncate (index + 1) story)

                   match first with
                   | Some pages when ordinary.Contains(string scenario) && pages |> List.forall _.Round.IsNone && (Evolve.ofPages pages).Arc.IsSome ->
                       string scenario, pages
                   | _ -> () |])
    |> Array.distinctBy (fun (_, pages) -> pages.Head.Narration)
    |> Array.sortBy (fun (_, pages) -> Rng.hashText pages.Head.Narration)

let picked = stories |> Array.truncate 30
Directory.CreateDirectory out |> ignore

let entryText (world: World) (arc: Arc) =
    let turn = StoryArc.turnOf 1 arc

    let place =
        turn
        |> Option.bind (fun turn ->
            turn.Needs @ (turn.Routes |> List.choose _.Via)
            |> List.tryPick (fun key -> StoryArc.tryCast key arc |> Option.filter _.Kind.IsCastPlace))

    match place with
    | None -> "NONE", "none"
    | Some place ->
        place.Name,
        (if place.Key = arc.Opening.Place then "start"
         elif StoryArc.entityOf place |> Option.exists ((=) (Location world.PartyLocation)) then "party there"
         elif (StoryArc.entityOf place).IsNone then "never made"
         else "elsewhere")

let sheet =
    [ for index, (_, pages) in Array.indexed picked do
          $"# STORY {index + 1}"

          for page in pages do
              $"\n## Page {page.Number}\n\n{page.Narration}"

          "" ]

File.WriteAllLines(Path.Combine(out, "sheet.md"), sheet)

File.WriteAllLines(
    Path.Combine(out, "key.tsv"),
    [ for index, (scenario, pages) in Array.indexed picked do
          let world = Evolve.ofPages pages
          let name, where = entryText world world.Arc.Value
          $"{index + 1}\t{scenario}\t{name}\t{where}" ]
)

printfn "%d stories to pick from, %d picked, %d words" stories.Length picked.Length (sheet |> List.sumBy (fun line -> line.Split(' ').Length))
