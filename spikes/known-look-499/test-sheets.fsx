// #499's test: the pages of both arms in one shuffled sheet, for two blind readers. No model.
//   dotnet fsi test-sheets.fsx <head.jsonl> <new.jsonl> <folder>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
type Told = { Case: string; Kind: string; Note: string; Rolls: string; Page: string }
let folder = fsi.CommandLineArgs[3]
let told arm (file: string) = Jsonl.read<Told> file |> Result.defaultWith failwith |> List.map (fun row -> arm, row)
let rows = told "head" fsi.CommandLineArgs[1] @ told "new" fsi.CommandLineArgs[2]
let cases = rows |> List.map (fun (_, row) -> row.Case) |> Set.ofList
let runs = cases |> Set.map (fun case -> (case.Split '|')[0])
let turns =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> runs.Contains run)
    |> Seq.collect Saved.turns
    |> Seq.map (fun turn -> $"{turn.Run}|{turn.Story}|{turn.Page.Number}", turn)
    |> Seq.filter (fun (key, _) -> cases.Contains key)
    |> Map.ofSeq
/// What the state holds that can be looked at where they are, as in the count's sheets (named.fsx).
let known (world: World) =
    [ for item in world.Items.Values do
        match item.Holder with
        | InLocation place when place = world.PartyLocation -> $"{item.Name}: {item.Description}"
        | HeldBy id when List.contains id world.Party && item.Description <> "" -> $"{item.Name} (carried): {item.Description}"
        | _ -> ()
      yield! world.Facts.Values
      yield! world.Lore ] |> List.distinct
let random = Random 499
let block key (row: Told) =
    let turn = turns[row.Case]
    let lines = known turn.Before |> List.mapi (fun index line -> $"{index + 1}. {line}") |> String.concat "\n"
    let looks = Regex.Matches(row.Note, @"FOUND NOTHING: ([^\\]*)") |> Seq.map (fun found -> $"- {Regex.Unescape found.Groups[1].Value}") |> String.concat "\n"
    $"## {key}\nTHE PAGE BEFORE: {(List.last turn.Earlier).Narration}\n\nKNOWN:\n{lines}\n\nPLAYER: {turn.Page.Input}\nTHE LOOKS THAT FAILED:\n{looks}\nALL ROLLS:\n{row.Rolls}\n\nTHE PAGE THAT ANSWERED: {row.Page}\n"
let drawn = rows |> List.sortBy (fun _ -> random.Next()) |> List.mapi (fun index (arm, row) -> $"N{index + 1:D3}", arm, row)
Directory.CreateDirectory folder |> ignore
File.WriteAllText(Path.Combine(folder, "cases.md"), drawn |> List.map (fun (key, _, row) -> block key row) |> String.concat "\n")
File.WriteAllLines(Path.Combine(__SOURCE_DIRECTORY__, "test-key.tsv"), drawn |> List.map (fun (key, arm, row) -> $"{key}\t{arm}\t{row.Kind}\t{row.Case}"))
printfn $"{drawn.Length} blocks"
