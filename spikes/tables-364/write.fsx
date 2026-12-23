// #364: writes the kept rows (`final-<table>.jsonl`, `final-names.jsonl`) as F# in src/RPGGen.Core/data/Tables. Run once;
// from then on the F# files are the tables and are edited by hand. Format with Fantomas afterwards.
// Usage: dotnet fsi spikes/tables-364/write.fsx
#load "shared.fsx"

open System.IO
open System.Text.Json.Nodes
open Shared

let quote (value: string) = "\"" + value.Trim().Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""
let words values = "[ " + String.concat "; " (List.map quote values) + " ]"
let cases (kind: string) values = "[ " + String.concat "; " (values |> List.map (fun value -> $"{kind}.{value}")) + " ]"
let needs row = $"""Needs = {cases "Need" (texts "needs" row)}"""
let settings row = $"""Settings = {cases "Setting" (texts "settings" row)}"""
let field label name row = $"{label} = {quote (text name row)}"
let case label kind name row = $"{label} = {kind}.{text name row}"
let flag label name row = $"{label} = {(text name row).ToLowerInvariant()}"

let placeKind (value: string) =
    match value with
    | "Settlement" -> "Town"
    | "Underground" -> "Under"
    | "OpenGround" -> "Open"
    | same -> same

let optional name row =
    match text name row with
    | "" -> "None"
    | value -> $"Some {quote value}"

let capital (value: string) = value[..0].ToUpperInvariant() + value[1..]

let people row =
    list "people" row
    |> List.map (fun person -> $"""{{ Look = {quote (text "look" person)}; Pronouns = Pronouns.{capital (text "pronouns" person)} }}""")
    |> String.concat "; "

let road row =
    let land = match text "land" row with "Either" -> "None" | land -> $"Some Terrain.{land}"
    [ field "Id" "id" row; case "Kind" "MetKind" "kind" row; $"Land = {land}"
      $"""Ends = {cases "PlaceKind" (texts "ends" row |> List.map placeKind)}"""
      field "Text" "text" row; field "Choice" "choice" row; $"People = [ {people row} ]"
      flag "Ride" "ride" row; flag "Risk" "risk" row; $"""Foe = {optional "foe" row}"""; needs row ]

let camp row =
    let kind = match text "kind" row with "Comes" -> text "who" row | kind -> kind
    [ $"Kind = CampKind.{kind}"; case "Moment" "CampMoment" "moment" row; case "Shelter" "Shelter" "shelter" row; settings row; field "Text" "text" row; needs row ]

let place row =
    [ field "Name" "name" row; $"""Map = PlaceKind.{placeKind (text "map" row)}"""; case "Land" "Terrain" "land" row
      flag "Safe" "safe" row; flag "Hub" "hub" row; settings row; $"""Trades = {words (texts "trades" row)}"""
      field "See" "see" row; field "Ask" "ask" row; needs row ]

let thing row =
    let kind = match text "kind" row with "Gear" -> $"""Gear {quote (text "key" row)}""" | kind -> kind
    [ $"Kind = ThingKind.{kind}"; field "Nature" "nature" row; field "Past" "past" row; settings row; needs row ]

let write file (summary: string) name kind (rows: string list) =
    let head = $"/// {summary}\nmodule RPGGen.Core.Tables.{file}\n\nopen RPGGen.Core\nopen RPGGen.Core.Tables.Rows\n\nlet {name}: {kind} list =\n    [ "
    File.WriteAllText($"src/RPGGen.Core/data/Tables/{file}.fs", head + String.concat "\n      " rows + " ]\n")
    printfn $"{file}: {rows.Length}"

let table file summary name kind key (toFields: JsonNode -> string list) =
    read $"{folder}/final-{key}.jsonl"
    |> List.map (fun row -> "{ " + String.concat "; " (toFields row) + " }")
    |> write file summary name kind

table "Threats" "The troubles that a story can turn on, and what drives whoever is behind them (#364)." "threats" "Threat" "threats" (fun row -> [ field "What" "what" row; field "Driver" "driver" row; needs row ])
table "Wants" "What people privately want (#364)." "wants" "Want" "wants" (fun row -> [ case "Kind" "WantKind" "kind" row; field "Text" "text" row; needs row ])
table "Secrets" "What people hide (#364)." "secrets" "Secret" "secrets" (fun row -> [ case "Kind" "SecretKind" "kind" row; field "Text" "text" row; needs row ])
read $"{folder}/final-manners.jsonl" |> List.map (text "text" >> quote) |> write "Manners" "Habits that can be seen or heard (#364)." "manners" "string"
table "Trades" "People's work (#364)." "trades" "Trade" "trades" (fun row -> [ field "Trade" "trade" row; settings row ])
table "Places" "Kinds of place, each with something to see and something to ask about (#364)." "places" "Place" "places" place
table "OnTheRoad" "What stops a journey (#364, for #348)." "met" "OnRoad" "road" road
table "Camp" "Seeds for the night and for waking (#364, for #338)." "seeds" "AtCamp" "camp" camp
table "Rumours" "What people say, and what is so (#364)." "rumours" "Rumour" "rumours" (fun row -> [ case "Truth" "Truth" "truth" row; field "Text" "text" row; field "Really" "really" row; settings row; needs row ])
table "Things" "Small things with a past (#364)." "things" "Thing" "things" thing

read $"{folder}/final-names.jsonl"
|> List.map (fun row ->
    "{ " + String.concat "; " [ field "Key" "key" row; field "Sound" "sound" row; $"""Starts = {words (texts "starts" row)}"""; $"""Ends = {words (texts "ends" row)}"""; $"""Struck = {words (texts "strike" row)}""" ] + " }")
|> write "PeopleNames" "First names in eight sounds, in two parts (#364). None is meant for one sex only." "families" "NameFamily"
