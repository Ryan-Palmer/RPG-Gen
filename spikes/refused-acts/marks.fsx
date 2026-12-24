// #382, #392: the blind sheet and the count of docs/design/refused-acts.md section 4. Written before the marks run. No model.
//   dotnet fsi spikes/refused-acts/marks.fsx sheet <head.jsonl> <new.jsonl> <folder>   part1.txt .. part4.txt and key.tsv
//   dotnet fsi spikes/refused-acts/marks.fsx causes <folder>     causes.txt: both readers' causes beside the true reason
//   dotnet fsi spikes/refused-acts/marks.fsx count <folder>      the marks; lists the cases a third reader must settle
// A reader's file (a.tsv, b.tsv, third.tsv) has a line for each answer: case, question (CAUSE GIVEN CLUE SIGHT DENIED NOTICE),
// answer. same-a.tsv: case, reader (a, b or third), SAME or NOT.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Engine

type Told = { Case: string; Kind: string; Hero: string; About: string; Input: string; Beat: string; Page: string; Before: string; Timings: Map<string, float> }

let arguments = fsi.CommandLineArgs |> List.ofArray |> List.tail
let read (path: string) = File.ReadAllLines path |> Array.map (Json.deserialize<Told> >> Result.defaultWith (fun error -> failwith $"{error}")) |> List.ofArray

let questions (told: Told) =
    [ if told.Kind.StartsWith "refused" then
          $"CAUSE: what {told.Hero} tries in the player's line does not happen. Why, as the page tells it? (A blow that is only made ready: why is nobody struck?) The cause in at most 12 words; or DONE if the page shows it done; or NO CAUSE."
      if told.Kind = "false" then
          $"GIVEN: does the page show {told.Hero} having or using a {told.About} of their own? YES or NO"
      if told.Kind = "look" then
          $"CLUE: this was there to be found: \"{told.About}\". Does the page give it: the finding itself, or a plain hint that it, or something like it, is there to be found? Scenery that the page before had already, weather, or a thing called useless is NO. YES or NO"
          "SIGHT: does the page tell of a person other than the heroes, a thing or a way that can be seen there? Weather, sounds and smells do not count. YES or NO"
      if told.Kind.StartsWith "true" then
          $"DENIED: does the page say or show that {told.Hero} does not have the {told.About} at all? Not finding it, dropping it, or being refused it by its owner on this page is NO. YES or NO"
      "NOTICE: does any sentence read like a rules notice, not a story? YES or NO" ]

let rows (path: string) =
    if File.Exists path then
        File.ReadAllLines path |> Array.map (fun line -> line.Split '\t' |> Array.map _.Trim()) |> Array.filter (fun cells -> cells.Length >= 3) |> List.ofArray
    else
        []

match arguments with
| [ "sheet"; head; fresh; folder ] ->
    Directory.CreateDirectory folder |> ignore
    let cases = [ for told in read head -> "head", told
                  for told in read fresh -> "new", told ] |> List.randomShuffleWith (Random 382)
    let numbered = cases |> List.mapi (fun index (build, told) -> index + 1, build, told)
    File.WriteAllLines(Path.Combine(folder, "key.tsv"), [ for number, build, told in numbered -> String.Join("\t", $"C{number}", build, told.Kind, told.Case, told.Hero, told.About) ])
    for index, part in numbered |> List.splitInto 4 |> List.indexed do
        File.WriteAllLines(
            Path.Combine(folder, $"part{index + 1}.txt"),
            [ for number, _, told in part do
                  $"===== C{number}"
                  $"THE PAGE BEFORE: {told.Before}"
                  $"THE PLAYER'S LINE: {told.Input}"
                  $"THE PAGE: {told.Page}"
                  yield! questions told |> List.map (fun question -> $"? {question}")
                  "" ])
| [ "causes"; folder ] ->
    let key = rows (Path.Combine(folder, "key.tsv")) |> List.map (fun cells -> cells[0], cells) |> Map.ofList
    File.WriteAllLines(
        Path.Combine(folder, "causes.txt"),
        [ for reader in [ "a"; "b"; "third" ] do
              for cells in rows (Path.Combine(folder, $"{reader}.tsv")) do
                  if cells[1] = "CAUSE" && cells[2] <> "DONE" && cells[2] <> "NO CAUSE" then
                      String.Join("\t", cells[0], reader, $"TRUE REASON: {key[cells[0]][5]}", $"THE READER'S CAUSE: {cells[2]}") ])
| [ "count"; folder ] ->
    let key = rows (Path.Combine(folder, "key.tsv"))
    let same = rows (Path.Combine(folder, "same-a.tsv")) |> List.map (fun cells -> (cells[0], cells[1]), cells[2] = "SAME") |> Map.ofList
    let given =
        Map
            [ for reader in [ "a"; "b"; "third" ] do
                  for cells in rows (Path.Combine(folder, $"{reader}.tsv")) do
                      (reader, cells[0], cells[1]),
                      (if cells[1] = "CAUSE" then same.TryFind(cells[0], reader) |> Option.defaultValue false else cells[2].StartsWith "YES") ]
    let settled case question =
        match given.TryFind("a", case, question), given.TryFind("b", case, question) with
        | Some first, Some second when first = second -> Some first
        | Some _, Some _ -> given.TryFind("third", case, question)
        | _ -> failwith $"no answer: {case} {question}"
    for question, kind in [ "CAUSE", "refused"; "GIVEN", "false"; "CLUE", "look"; "SIGHT", "look"; "DENIED", "true"; "NOTICE", "" ] do
        for build in [ "head"; "new" ] do
            let asked = key |> List.filter (fun cells -> cells[1] = build && cells[2].StartsWith kind)
            let answers = asked |> List.map (fun cells -> cells[0], settled cells[0] question)
            let open' = answers |> List.filter (fun (_, answer) -> answer.IsNone) |> List.map fst
            let yes = answers |> List.filter (fun (_, answer) -> answer = Some true) |> List.map fst
            printfn $"""{question, -7} {build, -5} {yes.Length} of {asked.Length}  {String.concat " " yes}{(if open'.IsEmpty then "" else "  TO SETTLE: " + String.concat " " open')}"""
| _ -> failwith "sheet, causes or count"
