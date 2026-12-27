// #435: player's lines drawn from saved long stories, for blind readers and for the question. No model.
//   dotnet build src/RPGGen.Eval; dotnet fsi spikes/line-goes-435/draw.fsx <out folder>
// Writes packet-<tune|gate>-<n>.md (for readers: never what the log did), set.json (all that the question may see) and
// did.json (what the log did, for the count alone). Page text goes to the out folder only, never into the repository.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let out = Directory.CreateDirectory(fsi.CommandLineArgs[1]).FullName

/// Runs whose first wrong pages were read for #435 already: tuning. None of the others was.
let tuneRuns =
    [ "20261225-000235-393-play-long-new"
      "20261225-064808-end288-compass-1"
      "20261225-072710-end288-bell-1"
      "20261225-075208-end288-greyhollow-1"
      "20261225-083800-end288-compass-2"
      "20261225-094312-end288-bell-2"
      "20261225-102807-end288-greyhollow-2"
      "20261222-033209-soak32-compass-cooperative"
      "20261222-062650-soak32-greyhollow-cooperative"
      "20261225-144023-rehearsal-bell" ]

let gateRuns =
    [ "20261222-080325-288-head1"
      "20261222-092249-288-head2"
      "20261222-095902-288-place"
      "20261225-000030-339-head-a"
      "20261225-003928-339-both"
      "20261225-010643-339-clocks"
      "20261225-010943-339-head-b"
      "20261225-034614-339b-head-s2"
      "20261225-034812-339b-clocks-s2"
      "20261225-035703-339b-clocks-s3"
      "20261225-035938-339b-head-s3"
      "20261225-040813-339b-head-s4"
      "20261225-041147-339b-clocks-s4"
      "20261225-152554-rehearsal-greyhollow" ]

type Place = { Name: string; Is: string; IsWay: bool }

type Case =
    { Id: string
      Half: string
      Drawn: string // fair: by chance; words: by chance among the lines with a word of going
      Story: string
      Here: string
      HereIs: string
      Heroes: string list
      Before: string
      Input: string
      Places: Place list }

type Did =
    { Id: string
      Moved: string option // the place, on this page
      MovedNext: string option // on the page after
      Asked: bool // today's move question was asked
      MadePlace: bool
      Failed: bool } // a hero's roll failed

let saved (line: string) =
    let root = (JsonDocument.Parse line).RootElement
    let page = Json.deserialize<Page>((root.GetProperty "Page").GetRawText()) |> Result.defaultWith failwith
    $"""{root.GetProperty "Scenario"}/{root.GetProperty "Seed"}""", page

let stories runs =
    [ for run in runs do
          yield!
              File.ReadAllLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
              |> Array.toList
              |> List.filter (String.IsNullOrWhiteSpace >> not)
              |> List.map saved
              |> List.groupBy fst
              |> List.map (fun (story, pages) -> $"{run}:{story}", pages |> List.map snd |> List.sortBy _.Number) ]

let movedTo (page: Page) =
    page.Events
    |> List.tryPick (function
        | PartyMoved(toward, _) -> Some(Id.location toward)
        | _ -> None)

let goingWords =
    Regex(
        @"\b(go|goes|head|heads|walk|walks|move|moves|follow|follows|enter|enters|descend|descends|climb|climbs|leave|leaves|hurry|slip|slips|step|steps|run|runs|rush|toward|towards|into|through|down|up|return|returns|retreat|continue|make their way)\b",
        RegexOptions.IgnoreCase
    )

let casesOf half runs =
    [ for story, pages in stories runs do
          let numbered = List.indexed pages

          for index, page in numbered do
              if index > 0 && page.Round.IsNone && page.Input.Trim() <> "" then
                  let told = List.truncate index pages
                  let world = Evolve.ofPages told

                  if world.Combat.IsNone && not (World.partyDead world) then
                      let seen = PlayersView.seen told "" world
                      let visited = told |> Seq.collect _.Events |> Evolve.visited
                      let here = seen.World.Locations[world.PartyLocation]
                      let last = (List.last told).Narration.Trim()

                      let places =
                          [ for place in seen.World.Locations.Values do
                                if place.Id <> here.Id && not (World.isRoadside world place.Id) then
                                    { Name = place.Name
                                      Is = if Slug.samePlace place.Name place.Description then "" else place.Description
                                      IsWay = Travel.maySetOut seen visited place.Id = Ok() } ]

                      let case =
                          { Id = ""
                            Half = half
                            Drawn = ""
                            Story = $"{story}/{page.Number}"
                            Here = here.Name
                            HereIs = here.Description
                            Heroes = world.Party |> List.map (fun who -> world.Characters[who].Name)
                            Before = last.Substring(max 0 (last.Length - 500))
                            Input = page.Input
                            Places = places }

                      let failed =
                          page.Rolls
                          |> List.exists (function
                              | Checked(actor, _, _, _, success) -> not success && List.contains actor world.Party
                              | _ -> false)

                      let did =
                          { Id = ""
                            Moved = movedTo page
                            MovedNext = pages |> List.tryItem (index + 1) |> Option.bind movedTo
                            Asked = page.Timings |> Map.tryFind "movecheck" |> Option.exists (fun seconds -> seconds > 0.)
                            MadePlace = page.Events |> List.exists _.IsLocationCreated
                            Failed = failed }

                      yield case, did ]
    |> List.distinctBy (fun (case, _) -> case.Input)

let draw (random: Random) half letter runs fair words =
    let all = casesOf half runs |> List.sortBy (fun (case, _) -> case.Story) |> List.toArray
    random.Shuffle all
    let chosen, rest = all |> Array.toList |> List.splitAt fair
    let extra = rest |> List.filter (fun (case, _) -> goingWords.IsMatch case.Input) |> List.truncate words
    printfn "%s: %d lines in %d runs; drawn %d fair and %d by words" half all.Length (List.length runs) chosen.Length extra.Length

    let mixed =
        (chosen |> List.map (fun pair -> "fair", pair)) @ (extra |> List.map (fun pair -> "words", pair)) |> List.toArray

    random.Shuffle mixed

    mixed
    |> Array.toList
    |> List.mapi (fun index (drawn, (case, did)) ->
        let id = $"{letter}{index + 1:D3}"
        { case with Id = id; Drawn = drawn }, { did with Id = id })

let random = Random 435
let tune = draw random "tune" "L" tuneRuns 160 80
let gate = draw random "gate" "M" gateRuns 260 120

let packet (case: Case) =
    let places =
        case.Places |> List.map (fun place -> if place.Is = "" then place.Name else $"{place.Name} ({place.Is})") |> String.concat "; "

    let heroes = String.concat ", " case.Heroes

    $"\n## {case.Id}\nHeroes: {heroes}\nThey are at: {case.Here} ({case.HereIs})\nOther known places: {places}\nThe page before ends: …{case.Before}\nTHE PLAYER WRITES: {case.Input}\n"

for half, cases in [ "tune", tune; "gate", gate ] do
    for index, part in cases |> List.map fst |> List.splitInto 2 |> List.indexed do
        File.WriteAllText($"{out}/packet-{half}-{index + 1}.md", part |> List.map packet |> String.concat "")

File.WriteAllText($"{out}/set.json", tune @ gate |> List.map fst |> Json.serialize)
File.WriteAllText($"{out}/did.json", tune @ gate |> List.map snd |> Json.serialize)
