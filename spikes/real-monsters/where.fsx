// Where the log has the creature of each refused blow: nowhere, elsewhere or dead; and what today's build does with it.
//   dotnet fsi spikes/real-monsters/where.fsx <runs folder> <out folder of count.fsx> <ids file: blow-3 and so on, one a line>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let ids = File.ReadAllLines fsi.CommandLineArgs[3] |> Set.ofArray

/// Each entry's run, story and page, from the sheets' heads.
let wanted =
    [ for file in [ "blow.txt"; "told.txt" ] do
          for line in File.ReadAllLines(Path.Combine(out, file)) do
              if line.StartsWith "=== " then
                  match line.Substring(4).Split " | " with
                  | [| id; run; story; page |] when ids.Contains id -> (run, story, int (page.Replace("page ", ""))), id
                  | _ -> () ]
    |> Map.ofList

let isWanted run story = wanted |> Map.exists (fun (r, s, _) _ -> r = run && s = story)

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, story) -> isWanted run $"{story.Scenario}/{story.Seed}")
    |> Seq.collect Saved.turns

for turn in turns do
    match wanted.TryFind(turn.Run, turn.Story, turn.Page.Number) with
    | None -> ()
    | Some id ->
        let drawn = Combat.drawnIn 1UL turn.Page.Number turn.Earlier turn.Before turn.Page.Actions
        let calmed = Combat.atCalmed 1UL turn.Page.Number turn.Earlier turn.Before turn.Page.Actions <> turn.Page.Actions

        let foes =
            turn.Before.Characters.Values
            |> Seq.filter (fun person ->
                person.Kind = NonPlayer
                && (person.Attitude = Hostile || turn.Page.Actions |> List.exists (fun act -> (sprintf "%A" act.Kind).Contains $"\"{Id.character person.Id}\"")))
            |> Seq.map (fun foe ->
                let near = turn.Before.Locations[turn.Before.PartyLocation].Exits |> List.exists (fun way -> way.To = foe.Location)
                let where = if foe.Location = turn.Before.PartyLocation then "here" elif near then "next door" else "far"
                // Which condition of `Combat.madeNextDoor` it fails, for one next door.
                let moves (page: Page) =
                    page.Events
                    |> List.choose (function
                        | CharacterMoved(who, _) when who = foe.Id -> Some "it moved"
                        | PartyMoved _ -> Some "the party moved"
                        | _ -> None)

                let since =
                    turn.Earlier
                    |> List.skipWhile (fun page ->
                        page.Events
                        |> List.exists (function
                            | CharacterCreated made -> made.Id = foe.Id
                            | _ -> false)
                        |> not)

                let why =
                    match since with
                    | _ when not near -> ""
                    | [] -> ", never made on a page"
                    | made :: later ->
                        let moved = later |> List.collect moves |> List.distinct |> String.concat " and "
                        $", made p{made.Number}, {moved}"

                $"{foe.Name}/{foe.Attitude}/{foe.Life}/{where}{why}")
            |> String.concat "; "

        let refused =
            turn.Earlier @ [ turn.Page ]
            |> List.collect (fun page ->
                (page.FirstRejected |> Option.defaultValue []) @ page.Rejected
                |> List.choose (fun rejection ->
                    match rejection.Op with
                    | CreateCharacter spec when rejection.Errors |> List.exists _.StartsWith("over the encounter budget") ->
                        Some $"{spec.Name}@{page.Number}"
                    | _ -> None))
            |> List.distinct
            |> String.concat ", "

        printfn "%s\tp%d\tdrawn %b\tcalmed %b\tfoes [%s]\tbudget [%s]" id turn.Page.Number (not drawn.IsEmpty) calmed foes refused
