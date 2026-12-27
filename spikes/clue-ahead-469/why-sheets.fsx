// The files for the "why did they go on" readers (docs/design/way-to-event.md). No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/clue-ahead-469/why-sheets.fsx <out folder> <draw number> old=<run folder>,... new=<run folder>,...
// Writes <out>/stories/<code>.md, <out>/key.json and <out>/moves.tsv.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs
let out = args[1]
let draw = Random(int args[2])

let stories =
    [ for arm in args |> Array.skip 3 do
          let parts = arm.Split '='

          for run in parts[1].Split ',' do
              match Images.readSet (Path.Combine(run, "pages.jsonl")) with
              | Error error -> failwithf "%A" error
              | Ok found ->
                  for scenario, seed, pages in found do
                      yield parts[0], Path.GetFileName run, scenario, seed, List.ofSeq pages ]
    |> List.sortBy (fun _ -> draw.Next())

Directory.CreateDirectory(Path.Combine(out, "stories")) |> ignore

let key, moves =
    stories
    |> List.mapi (fun index (arm, run, scenario, seed, pages) ->
        let code = $"S%02d{index + 1}"

        let worlds =
            pages
            |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
            |> List.tail

        let name (world: World) = world.Locations[world.PartyLocation].Name

        let arrivals =
            List.zip pages worlds
            |> List.distinctBy (fun (_, world) -> world.PartyLocation)
            |> List.tail
            |> List.map (fun (page, world) -> page.Number, name world)

        let text =
            [ for page, world in List.zip pages worlds do
                  yield $"## Page {page.Number} (the party is at: {name world})"
                  if page.Input <> "" then yield $"THE PLAYERS WROTE: {page.Input}"
                  yield ""
                  yield page.Narration
                  yield ""
              yield "# Moves"
              for number, (page, place) in List.indexed arrivals do
                  yield $"{number + 1}. Page {page}: the party comes to {place}." ]

        File.WriteAllLines(Path.Combine(out, "stories", $"{code}.md"), text)

        $"\"{code}\": {{\"arm\": \"{arm}\", \"run\": \"{run}\", \"scenario\": \"{scenario}\", \"seed\": \"{seed}\"}}",
        arrivals |> List.mapi (fun number (page, place) -> $"{code}\t{arm}\t{number + 1}\t{page}\t{place}"))
    |> List.unzip

File.WriteAllText(Path.Combine(out, "key.json"), "{" + String.concat ",\n " key + "}")
File.WriteAllLines(Path.Combine(out, "moves.tsv"), "story\tarm\tmove\tpage\tplace" :: List.concat moves)
printfn $"{stories.Length} stories, {(List.concat moves).Length} moves in {out}"
