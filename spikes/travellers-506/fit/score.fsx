// #506, step 1: the marks from the four readers' answers. dotnet fsi score.fsx   (readers/reader-1.txt to -4.txt)
#load "../../refs.fsx"

open System
open System.IO
open System.Security.Cryptography
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Key =
    { Item: int; Run: string; Story: string; Page: int; Place: string; Setting: string; Hour: string; Weather: string; Drawn: string; Town: string }

type Answer =
    { Item: int; Line: string; About: string; Why: string; Here: string; Because: string; Denies: string }

let here = __SOURCE_DIRECTORY__
let keys: Key list = Jsonl.read (Path.Combine(here, "key.jsonl")) |> Result.defaultWith failwith

let order (text: string) =
    SHA256.HashData(Text.Encoding.UTF8.GetBytes("506-fit:" + text)) |> Convert.ToHexString

let picks =
    File.ReadAllLines(Path.Combine(here, "picks.txt"))
    |> Array.filter (fun line -> line.Trim() <> "")
    |> Array.map (fun line -> int (line.Split(' ')[0]), line.Split(' ')[1])
    |> Map

let answers =
    [ for reader in 1..4 do
          for line in File.ReadAllLines(Path.Combine(here, $"readers/reader-{reader}.txt")) do
              if line.Trim() <> "" then
                  match line.Split " | " |> Array.map _.Trim() with
                  | [| item; text; about; why; fits; because; denies |] ->
                      (reader, int item),
                      { Item = int item; Line = text; About = about; Why = why; Here = fits; Because = because; Denies = denies }
                  | fields -> failwith $"reader {reader}: {fields.Length} fields: {line}" ]
    |> Map

if answers.Count <> 96 then failwith $"{answers.Count} answers"

let cases =
    [ for key in keys do
          for isDrawn in [ true; false ] do
              let readers = if (order $"side-{key.Item}" < "8") = isDrawn then [ 1; 2 ] else [ 3; 4 ]
              key, isDrawn, (if isDrawn then key.Drawn else picks[key.Item]), readers |> List.map (fun reader -> answers[reader, key.Item]) ]

let fits (_, _, _, two: Answer list) = two |> List.forall (fun answer -> answer.Here = "yes")
let holds (_, _, _, two: Answer list) = two |> List.forall (fun answer -> answer.About = "person" && answer.Why <> "none")
let denies (_, _, _, two: Answer list) = two |> List.exists (fun answer -> answer.Denies.StartsWith "yes")
let slow (key: Key, _, _, _) = key.Item <= 13
let count test some = some |> List.filter test |> List.length

for isDrawn in [ true; false ] do
    let mine = cases |> List.filter (fun (_, drawn, _, _) -> drawn = isDrawn)
    let name = if isDrawn then "DRAWN" else "PICKED"
    printfn $"{name}: can be here {count fits mine} of {mine.Length}; about the person {count holds mine}; denies {count denies mine}"
    let ours, others = mine |> List.partition slow
    printfn $"  13 slow stories: {count fits ours}, {count holds ours}, {count denies ours}; the 11 others: {count fits others}, {count holds others}, {count denies others}"
    let agree = mine |> List.filter (fun (_, _, _, two) -> two[0].Here = two[1].Here) |> List.length
    let eitherSays = mine |> List.filter (fun (_, _, _, two) -> two |> List.exists (fun answer -> answer.Here = "yes")) |> List.length
    printfn $"  the two readers agree on 'here' in {agree}; at least one says yes in {eitherSays}"

    let by (what: string) (of': Key -> string) =
        let parts =
            mine
            |> List.groupBy (fun (key, _, _, _) -> of' key)
            |> List.map (fun (value, some) -> $"{value} {count fits some}/{some.Length}")
        printfn $"""  by {what}: {String.concat ", " parts}"""

    by "setting" _.Setting
    by "hour" _.Hour

for reader in 1..4 do
    let mine = answers |> Map.toList |> List.filter (fun ((who, _), _) -> who = reader) |> List.map snd
    let about (what: string) = mine |> count (fun (answer: Answer) -> answer.About = what)
    let here = mine |> count (fun (answer: Answer) -> answer.Here = "yes")
    printfn $"""reader {reader}: here yes {here} of 24; person {about "person"}, on {about "on"}"""

for (key, isDrawn, person, two) as case in cases do
    if not (fits case) || denies case then
        let name = if isDrawn then "drawn" else "picked"
        printfn $"{key.Item} {name} {person} at {key.Place} ({key.Setting}, {key.Hour}, {key.Weather})"
        for answer in two do printfn $"    here {answer.Here}: {answer.Because}; denies {answer.Denies}"

// Looked at after the marks: where the person fits, is the line about them?
for isDrawn in [ true; false ] do
    for isSlow in [ true; false ] do
        let mine = cases |> List.filter (fun (_, drawn, _, _ as case) -> drawn = isDrawn && slow case = isSlow && fits case)
        let missed = mine |> List.filter (holds >> not) |> List.map (fun (key, _, _, _) -> key.Item)
        printfn $"fits: drawn {isDrawn}, slow {isSlow}: about the person {count holds mine} of {mine.Length}; not on {missed}"
