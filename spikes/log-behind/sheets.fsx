// docs/design/log-behind-2.md: whole saved stories since 28 December for blind readers, and beside them where the log has the party. No model.
//   dotnet build src/RPGGen.Eval, then dotnet fsi spikes/log-behind/sheets.fsx <out folder in .run>
// story-<n>.md never says where the log has them; log.tsv does. Both hold story text or names: keep them in .run.
#load "drawn.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open Drawn

let out = Directory.CreateDirectory(fsi.CommandLineArgs |> Array.last).FullName

let one (text: string) = text.ReplaceLineEndings " "

let rows =
    [ for index, (name, pages) in List.indexed whole do
          let story = $"S{index + 1:D2}"
          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
          let heroes = World.heroes (List.last worlds) |> List.map _.Name

          let sheet =
              [ $"# {story}. Heroes: {String.concat "; " heroes}"
                for page, (before, after: World) in List.zip pages (List.pairwise (Evolve.empty :: worlds)) do
                    $"\n## {story} page {page.Number}"

                    let fresh = after.Locations.Values |> Seq.filter (fun place -> not (before.Locations.ContainsKey place.Id)) |> Seq.toList

                    if not fresh.IsEmpty then
                        "New on the list of places: " + (fresh |> List.map (fun place -> $"{place.Name} ({one place.Description})") |> String.concat "; ")

                    if page.Number > 0 then
                        $"PLAYER: {page.Input}"

                    page.Narration ]

          File.WriteAllLines(Path.Combine(out, $"story-{story}.md"), sheet)
          printfn "%s %s: %d pages" story name pages.Length

          for page, world in List.zip pages worlds do
              let place id = world.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue ""
              let moved = page.Events |> List.exists _.IsPartyMoved
              let fight = page.Round.IsSome
              let isJourney = page.Actions.IsEmpty
              $"{story}\t{page.Number}\t{place world.PartyLocation}\t{moved}\t{fight}\t{isJourney}\t{one page.Input}" ]

File.WriteAllLines(Path.Combine(out, "log.tsv"), rows)
