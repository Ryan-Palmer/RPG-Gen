// #327: does the last act's danger come from the acts before it? Counted on the saved plans of the roll with places. No model.
// Written before any count, but after its author had read the last acts of the 12 failed plans (docs/design/world-first.md section 15).
// Usage: dotnet fsi spikes/world-first-327/lastact.fsx <run folder>
//
// Who is the last danger: act 3's owner; with no owner, each person or creature of the cast named in act 3's danger (its name, wants
// or steps). It is known from act 1 if it is there in the opening, or act 1 has it as owner, among the needs of its turning point, or
// by name anywhere in its text; the same for act 2. The first of these that is true counts:
//   Act1 | Act2 | New (first met in act 3) | Nobody (no owner, and nobody named).
// A plan's class is found before its arm is looked up.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

type Draft = { World: string; Repeat: int; Arm: string; Arc: Arc option }

type Class =
    | Act1
    | Act2
    | New
    | Nobody

let run = fsi.CommandLineArgs[1]

let drafts =
    File.ReadAllLines(Path.Combine(run, "drafts.jsonl"))
    |> Array.toList
    |> List.map (Json.deserialize<Draft> >> Result.defaultWith failwith)
    |> List.filter (fun draft -> not (draft.World.StartsWith "t-"))

let named (name: string) (text: string) =
    let bare = if name.StartsWith "The " then name.Substring 4 else name
    Regex.IsMatch(text, $@"\b{Regex.Escape bare}\b", RegexOptions.IgnoreCase)

let classOf (arc: Arc) =
    let act number = arc.Acts |> List.find (fun act -> act.Number = number)
    let danger number = let front = (act number).Front in String.concat " " (front.Name :: front.Wants :: front.Steps)
    let turns number = arc.Beats |> List.filter (fun beat -> beat.Act = number && beat.Turn)

    let isIn number (entry: CastEntry) =
        let opening = if number = 1 then arc.Opening.Situation else ""
        let text = String.concat " " [ yield opening; yield (act number).Question; yield danger number; for beat in turns number do yield beat.What; yield beat.Lead ]
        (number = 1 && List.contains entry.Key arc.Opening.Present)
        || (act number).Front.Owner = Some entry.Key
        || turns number |> List.exists (fun beat -> List.contains entry.Key beat.Needs)
        || named entry.Name text

    let last =
        match (act 3).Front.Owner with
        | Some owner -> arc.Cast |> List.filter (fun entry -> entry.Key = owner)
        | None -> arc.Cast |> List.filter (fun entry -> (entry.Kind = CastPerson || entry.Kind = CastCreature) && named entry.Name (danger 3))

    if last.IsEmpty then Nobody
    elif List.exists (isIn 1) last then Act1
    elif List.exists (isIn 2) last then Act2
    else New

let classes = drafts |> List.choose (fun draft -> draft.Arc |> Option.map (fun arc -> (draft.World, draft.Arm, draft.Repeat), classOf arc)) |> Map.ofList

/// pack, number in the pack -> the plan.
let key =
    File.ReadAllLines(Path.Combine(run, "key.txt"))
    |> Array.toList
    |> List.map _.Split(' ')
    |> List.filter (fun parts -> parts.Length = 4 && not (parts[1].StartsWith "t-"))
    |> List.map (fun parts -> (parts[0], parts[1]), (parts[1].Substring(0, parts[1].LastIndexOf '-'), parts[2], int parts[3]))
    |> Map.ofList

let hangs (reader: string) =
    let root = nonNull (JsonNode.Parse(File.ReadAllText(Path.Combine(run, reader + ".json"))))
    (nonNull root["hangs"]).AsObject() |> Seq.map (fun pair -> pair.Key, (nonNull pair.Value).GetValue<bool>()) |> Map.ofSeq

for pack, arms in [ "A", [ "H"; "P" ]; "B", [ "H"; "N" ] ] do
    let first, second = hangs (pack + "1"), hangs (pack + "2")
    for arm in arms do
        let plans = key |> Map.toList |> List.filter (fun ((itsPack, _), (_, itsArm, _)) -> itsPack = pack && itsArm = arm)
        for verdict, wanted in [ "both readers: hangs together", true; "a reader: does not", false ] do
            let these = plans |> List.filter (fun ((_, number), _) -> (first[number] && second[number]) = wanted) |> List.map (fun (_, plan) -> classes[plan])
            let count one = these |> List.filter ((=) one) |> List.length
            printfn $"pack {pack} {arm} {verdict,-29} {these.Length,3} plans: Act1 {count Act1,2}  Act2 {count Act2,2}  New {count New,2}  Nobody {count Nobody,2}"
