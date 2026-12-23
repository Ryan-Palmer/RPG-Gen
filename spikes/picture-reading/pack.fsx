// The packs two readers open (#369): `dotnet fsi spikes/picture-reading/pack.fsx <out folder>`. Reads saved runs only.
// A pack is one story's drawing: pictures, each page's words with what the world knew, and apart from them the shots.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let out, extra =
    match fsi.CommandLineArgs |> List.ofArray with
    | [ _; out ] -> out, ""
    | [ _; out; extra ] -> out, extra
    | _ -> failwith "pack.fsx <out folder> [<story folder>]"

let runs = @"I:\Repos\RPGGen\evals\runs"

let inRun (run: string) (story: string) = Path.Combine(runs, run, "stories"), story

/// Pack name, stories root, story folder.
let packs =
    [ "a", inRun "20261223-200006-34-new" "bell-canals"
      "b", inRun "20261223-200006-34-new" "bell-night"
      "c", inRun "20261223-200006-34-new" "compass-trouble"
      "d", inRun "20261223-200006-34-new" "compass-woods"
      "e", inRun "20261222-013241-hilde-d2" "greyhollow-descent"
      "f", inRun "20261222-013241-hilde-d2" "greyhollow-trouble"
      "g", inRun "20261209-161932-img-base-a" "bell-trouble"
      "h", inRun "20261209-161932-img-base-a" "compass-shore"
      "i", inRun "20261209-173908-img-base-b" "bell-trouble-b"
      "j", inRun "20261209-173908-img-base-b" "compass-shore-b"
      "l", inRun "20261210-112938-style-watercolour" "bell-night"
      "m", inRun "20261210-113348-style-gouache" "compass-shore"
      "n", inRun "20261210-113806-style-ink-and-wash" "greyhollow-descent"
      "o", inRun "20261210-114228-style-illuminated" "bell-night"
      // A story made for a live check, outside the repo: its folder is given as the second argument.
      if extra <> "" then
          "k", (Path.GetDirectoryName extra, Path.GetFileName extra) ]

let clock (GameTime minutes) =
    let ofDay = minutes % 1440
    $"day {minutes / 1440 + 1}, {ofDay / 60:D2}:{ofDay % 60:D2}"

let write (path: string) (lines: string list) = File.WriteAllLines(path, lines)

for name, (root, folder) in packs do
    let source = Path.Combine(root, folder)
    let target = Path.Combine(out, name)
    Directory.CreateDirectory target |> ignore

    let pages =
        File.ReadAllLines(Path.Combine(source, "pages.jsonl"))
        |> Array.filter (String.IsNullOrWhiteSpace >> not)
        |> Array.map (fun line -> JsonSerializer.Deserialize<Page>(line, Json.options))
        |> List.ofArray
        |> List.filter (fun page -> File.Exists(Path.Combine(source, "pages", $"{page.Number}.png")))

    let shots =
        pages
        |> List.map (fun page ->
            let world =
                PlayersView.world
                    (pages |> List.filter (fun other -> other.Number <= page.Number))
                    (Illustrate.worldAt pages page.Number)

            let shot = Illustrate.shotOf page world
            let cast = Illustrate.cast world shot.Shot page.Cast
            let place = World.tryLocation world.PartyLocation world
            let looks = Portraits.at pages page.Number

            let person (character: Character) =
                let look =
                    looks
                    |> Map.tryFind character.Id
                    |> Option.map (fun (_, look) -> look.Text)
                    |> Option.defaultValue (Illustrate.looks character)

                let party = if List.contains character.Id world.Party then "party" else "with them"
                $"- {character.Name} ({party}; {character.Life}): {look}"

            File.Copy(
                Path.Combine(source, "pages", $"{page.Number}.png"),
                Path.Combine(target, $"{page.Number}.png"),
                true
            )

            write
                (Path.Combine(target, $"{page.Number}.txt"))
                [ $"PAGE {page.Number}"
                  $"TIME: {clock world.Clock}. WEATHER: {world.Weather}."
                  (place
                   |> Option.map (fun place -> $"PLACE: {place.Name}. {place.Description}")
                   |> Option.defaultValue "PLACE: ?")
                  "PEOPLE HERE:"
                  yield! PlayersView.present world |> List.map person
                  $"THE PLAYER WROTE: {page.Input}"
                  "THE PAGE SAYS:"
                  page.Narration ]

            let drawn = cast |> List.map _.Name |> String.concat ", "
            $"{page.Number}: {shot.Shot} | Mood: {shot.Mood} | People given to the drawing: {drawn}")

    write (Path.Combine(target, "shots.txt")) shots

    // The first look's portrait of everyone who has one.
    let world = Illustrate.worldAt pages (List.last pages).Number

    let portraits =
        world.Characters.Values
        |> Seq.choose (fun character ->
            let file = Path.Combine(source, Illustrate.portraitPath character.Id)

            if File.Exists file then
                let (CharacterId id) = character.Id
                File.Copy(file, Path.Combine(target, $"portrait-{id}.png"), true)
                Some $"portrait-{id}: {character.Name}. {Portraits.frozen character}"
            else
                None)
        |> List.ofSeq

    write (Path.Combine(target, "portraits.txt")) portraits
    printfn "%s: %s, %d pages, %d portraits" name folder pages.Length portraits.Length

    if File.Exists(Path.Combine(source, "cover.png")) then
        File.Copy(Path.Combine(source, "cover.png"), Path.Combine(target, "cover.png"), true)
