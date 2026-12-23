// A fresh blind set for the setting question (#374), from saved stories in no earlier set. No model.
// `dotnet fsi fresh.fsx <out.json> <pages.jsonl>...`: 115 shots whose words look covered, 105 that look open and up to 12
// of each hard kind, picked by words only to spread the set (readers give the labels); at most two of a story and two of a place name.
// (fresh.json was made before the last rule: five of a kind at one place name, and other shots of a used story allowed.)
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out, files =
    match fsi.CommandLineArgs |> List.ofArray with
    | _ :: out :: files -> out, files
    | _ -> failwith "fresh.fsx <out.json> <pages.jsonl>..."

let has (pattern: string) (words: string) = Regex.IsMatch(words, $@"\b({pattern})\b", RegexOptions.IgnoreCase)

let hard =
    [ "doorway", "doorway|threshold|archway"
      "courtyard", "courtyard|cloister|yard"
      "cave mouth", "cave mouth|mouth of the cave|alcove|overhang"
      "tent", "tent|awning|canopy|pavilion|tarp"
      "ruin", "ruins?|ruined|roofless|collapsed|half-fallen"
      "window", "window|sill|balcony"
      "deck", "deck|gondola|skiff|barge|boat|ferry" ]

let covered =
    "room|hall|cellar|tavern|inn|chapel|cave|cavern|tunnel|stairs?|staircase|chamber|interior|shop|cabin|shack|warehouse|vault|crypt|corridor|passage|house"

let seen =
    [ for name in [ "texts"; "more"; "fresh" ] do
          let path = Path.Combine(__SOURCE_DIRECTORY__, $"{name}.json")

          for shot in JsonDocument.Parse(File.ReadAllText path).RootElement.GetProperty("Shots").EnumerateArray() do
              shot.GetProperty("Shot").GetString() ]
    |> Set.ofList

type Shown =
    { Story: string
      Place: Location
      Shot: string
      Kind: string }

let all =
    [ for file in files do
          match Images.readSet file with
          | Error _ -> ()
          | Ok stories ->
              for scenario, seed, pages in stories do
                  let used =
                      pages |> List.exists (fun page -> page.Shot |> Option.exists (fun shot -> seen.Contains shot.Shot))

                  for page in pages do
                      match page.Shot with
                      | Some shot when not used ->
                          let world = Illustrate.worldAt pages page.Number

                          match World.tryLocation world.PartyLocation world with
                          | Some place ->
                              let words = $"{place.Name} {shot.Shot}"

                              { Story = $"{file}|{scenario}|{seed}"
                                Place = place
                                Shot = shot.Shot
                                Kind =
                                  match hard |> List.tryFind (fun (_, pattern) -> has pattern shot.Shot) with
                                  | Some(kind, _) -> kind
                                  | None when has covered words -> "covered"
                                  | None -> "open" }
                          | None -> ()
                      | _ -> () ]
    |> List.distinctBy _.Shot
    |> List.sortBy (fun shown -> Illustrate.seedOf [ "last"; shown.Shot ])

/// "The Broken Gate" and "Broken gate" are one place.
let plain (place: Location) = Regex.Replace(place.Name.ToLowerInvariant(), "^the ", "").Trim()

/// The rarest kinds choose first.
let kinds =
    [ "ruin", 12; "courtyard", 12; "tent", 12; "doorway", 12; "cave mouth", 12; "window", 12; "deck", 12; "covered", 115; "open", 105 ]

let chosen =
    [ for kind, wanted in kinds do
          for shown in all |> List.filter (fun shown -> shown.Kind = kind) do
              wanted, shown ]
    |> List.fold
        (fun taken (wanted, shown) ->
            let count test = taken |> List.filter test |> List.length

            if
                count (fun other -> other.Kind = shown.Kind) < wanted
                && count (fun other -> other.Story = shown.Story) < 2
                && count (fun other -> plain other.Place = plain shown.Place) < 2
            then
                shown :: taken
            else
                taken)
        []
    |> List.sortBy (fun shown -> Illustrate.seedOf [ "order"; shown.Shot ])

{| Shots =
    chosen
    |> List.mapi (fun index shown ->
        {| Id = index + 1
           Place = shown.Place.Name
           Description = shown.Place.Description
           Shot = shown.Shot |}) |}
|> fun set -> File.WriteAllText(out, JsonSerializer.Serialize(set, JsonSerializerOptions(Json.options, WriteIndented = true)))

File.WriteAllText(
    Path.ChangeExtension(out, ".kinds.json"),
    JsonSerializer.Serialize(chosen |> List.mapi (fun index shown -> string (index + 1), shown.Kind) |> Map.ofList)
)

printfn "%d shots; %A" all.Length (chosen |> List.countBy _.Kind)
