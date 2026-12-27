// The pages that the question is asked about (page-place.md section 6), built from the saved runs, no model: every page after
// the opening of the first 12 stories, and the fresh ones of fresh.json. Writes no words of a page into the repository.
//   dotnet fsi spikes/where-they-are/set.fsx <out.json>
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let out = fsi.CommandLineArgs[1]
let here = __SOURCE_DIRECTORY__

let first =
    [ "20261225-000235-393-play-long-new"
      "20261225-064808-end288-compass-1"
      "20261225-072710-end288-bell-1"
      "20261225-075208-end288-greyhollow-1"
      "20261225-083800-end288-compass-2"
      "20261225-094312-end288-bell-2"
      "20261225-102807-end288-greyhollow-2" ]

let soak =
    [ "20261222-033209-soak32-compass-cooperative"
      "20261222-035919-soak32-greyhollow-adversarial"
      "20261222-042642-soak32-bell-chaotic"
      "20261222-050626-soak32-compass-adversarial"
      "20261222-062650-soak32-greyhollow-cooperative"
      "20261222-070119-soak32-compass-chaotic" ]

let fresh =
    File.ReadAllText $"{here}/fresh.json" |> JsonSerializer.Deserialize<string[]> |> Option.ofObj |> Option.defaultValue [||] |> Set.ofArray

type Place = { Name: string; Is: string }

type Case =
    { Id: string
      At: string
      Input: string
      Page: string
      Before: string
      Round: bool
      Places: Place list }

let saved (line: string) =
    let root = (JsonDocument.Parse line).RootElement
    let page = Json.deserialize<Page>((root.GetProperty "Page").GetRawText()) |> Result.defaultWith failwith
    $"""{root.GetProperty "Scenario"}/{root.GetProperty "Seed"}""", page

let stories prefix runs =
    [ for run in runs do
          yield!
              File.ReadAllLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
              |> Array.toList
              |> List.filter (String.IsNullOrWhiteSpace >> not)
              |> List.map saved
              |> List.groupBy fst
              |> List.map (snd >> List.map snd >> List.sortBy _.Number) ]
    |> List.mapi (fun index pages -> $"{prefix}{index + 1:D2}", pages)

/// Up to five places beside the state's: those the page or the player names, then those the party left last, then the ways out,
/// then any other the state knows.
let offered (world: World) (left: LocationId list) (page: Page) =
    let text = "-" + Slug.ofPlace $"{page.Input} {page.Narration}" + "-"
    let named = [ for place in world.Locations.Values do if text.Contains("-" + Slug.ofPlace place.Name + "-") then place.Id ]
    let ways = world.Locations[world.PartyLocation].Exits |> List.map _.To

    let rest = world.Locations.Values |> Seq.map _.Id |> Seq.toList

    named @ left @ ways @ rest
    |> List.distinct
    |> List.filter (fun id -> id <> world.PartyLocation && world.Locations.ContainsKey id && not (World.isRoadside world id))
    |> List.truncate 5
    |> List.map (fun id -> world.Locations[id])
    |> List.map (fun place -> { Name = place.Name; Is = if Slug.samePlace place.Name place.Description then "" else place.Description })

let cases =
    [ for key, pages in stories "S" first @ stories "T" soak do
          let steps =
              pages
              |> List.mapFold
                  (fun (world: World, left: LocationId list) page ->
                      let after = Evolve.fold world page.Events
                      let left = if after.PartyLocation <> world.PartyLocation then world.PartyLocation :: left else left
                      (page, after, left), (Evolve.fold after (page.Arced |> Option.defaultValue []), left))
                  (Evolve.empty, [])
              |> fst

          for (before, _, _), (page, after, left) in List.pairwise steps do
              let id = $"{key}/{page.Number}"

              if key.StartsWith 'S' || fresh.Contains id then
                  { Id = id
                    At = after.Locations[after.PartyLocation].Name
                    Input = page.Input
                    Page = page.Narration
                    Before = before.Narration
                    Round = page.Round.IsSome
                    Places = offered after left page } ]

File.WriteAllText(out, Json.serialize cases)
printfn "%d pages, %d of a fight's round; places offered %A" cases.Length (cases |> List.filter _.Round |> List.length) (cases |> List.countBy _.Places.Length |> List.sort)
