// #309, offline: the replay's arms as readers' files with no labels, and the score of the answers (readers.md).
//   dotnet fsi spikes/refused-gains-309/readings.fsx <replay.jsonl> <folder> files    page-1.txt.. (each saved page once in each, a different
//                                                                             arm in each), summary.txt, changed.txt and key.tsv
//   dotnet fsi spikes/refused-gains-309/readings.fsx <replay.jsonl> <folder> score    reads <file>.A.tsv, .B.tsv and .C.tsv; writes <file>-3.txt
//                                                                             with the entries the first two differ on
open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.Json

let source, folder, part = fsi.CommandLineArgs[1], Directory.CreateDirectory(fsi.CommandLineArgs[2]).FullName, fsi.CommandLineArgs[3]
let hash (text: string) = (SHA256.HashData(Encoding.UTF8.GetBytes text) |> Convert.ToHexString)[..9]
let rows = File.ReadAllLines source |> Array.map (fun line -> (JsonDocument.Parse line).RootElement) |> Array.toList
let text (row: JsonElement) (name: string) = match row.TryGetProperty name with | true, found -> found.GetString() | _ -> ""

/// The arms this replay holds.
let arms = [ "Head"; "Code"; "New"; "Quiet"; "Asked" ] |> List.filter (fun arm -> text rows.Head (arm + "Page") <> "")
let caseOf row = $"""{text row "Run"} {text row "Key"}"""
let lost (row: JsonElement) = row.GetProperty("Lost").EnumerateArray() |> Seq.map _.GetString() |> Seq.toList

/// "Mira did not get 5 gp." as the thing asked about.
let things row =
    lost row
    |> List.map (fun line ->
        match line.Split " did not get " with
        | [| _; what |] ->
            let what = what.TrimEnd '.'
            (if Text.RegularExpressions.Regex.IsMatch(what, @"^\d+ [gsc]p$") then "coin: " else "item: ") + what
        | _ -> "a promise: " + line.Replace(" did not promise the party ", " will give the party ").TrimEnd '.')
    |> List.distinct
    |> String.concat "; "

let entry row arm (what: string) =
    let id = hash $"{caseOf row} {arm} {what}"
    id, caseOf row, arm, what, String.concat "\n" [ $"=== {id}"; "PARTY: " + text row "Party"; "THING: " + things row; "TEXT: " + text row (arm + what); "" ]

let files =
    [ for number in 0 .. arms.Length - 1 do
          $"page-{number + 1}", rows |> List.mapi (fun index row -> entry row arms[(index + number) % arms.Length] "Page")
      "summary", (List.allPairs rows (arms |> List.except [ "Quiet" ]) |> List.map (fun (row, arm) -> entry row arm "Summary"))
      if List.contains "New" arms && text rows.Head "NewBeat" <> "" then
          "changed",
          rows
          |> List.map (fun row ->
              let id = hash $"{caseOf row} changed"
              id, caseOf row, "New", "Changed", $"""=== {id}{'\n'}NOT GIVEN: {String.concat " " (lost row)}{'\n'}BEFORE: {text row "HeadBeat"}{'\n'}AFTER: {text row "NewBeat"}{'\n'}""") ]
    |> List.map (fun (name, entries) -> name, entries |> List.sortBy (fun (id, _, _, _, _) -> id))

match part with
| "files" ->
    for name, entries in files do
        File.WriteAllText(Path.Combine(folder, name + ".txt"), entries |> List.map (fun (_, _, _, _, words) -> words) |> String.concat "\n")
        printfn "%s: %d" name entries.Length
| "score" ->
    let answers (file: string) =
        let path = Path.Combine(folder, file)
        if File.Exists path then
            File.ReadAllLines path
            |> Array.map _.Split('\t')
            |> Array.filter (fun cells -> cells.Length > 1)
            |> Array.map (fun cells -> cells[0].Trim(), cells |> Array.skip 1 |> Array.map _.Trim().ToUpperInvariant())
            |> Map.ofArray
        else
            Map.empty

    let judged =
        [ for name, entries in files do
              let one, two, three = answers $"{name}.A.tsv", answers $"{name}.B.tsv", answers $"{name}.C.tsv"
              // Pages and summaries carry two answers (got, notice); a changed beat one.
              let questions = if name = "changed" then [ (0, "changed") ] else [ 0, "got"; 1, "notice" ]

              let settled =
                  [ for id, case, arm, what, words in entries do
                        for column, question in questions do
                            let at (found: Map<string, string array>) = found.TryFind id |> Option.map (fun cells -> cells[column])
                            let answer =
                                match at one, at two, at three with
                                | Some first, Some second, _ when first = second -> Some first
                                | Some _, Some _, third -> third
                                | _ -> failwith $"{name} {id}: not read twice"
                            id, words, case, arm, what, question, answer ]

              let split = settled |> List.filter (fun (_, _, _, _, _, _, answer) -> answer.IsNone)
              printfn "%s: %d answers, %d open" name settled.Length split.Length
              let again = split |> List.map (fun (_, words, _, _, _, _, _) -> words) |> List.distinct
              if not again.IsEmpty then File.WriteAllText(Path.Combine(folder, name + "-3.txt"), String.concat "\n" again)
              yield! settled ]

    printfn "\n%-9s %-8s %s" "text" "question" (arms |> List.map (fun arm -> $"{arm,6}") |> String.concat "")
    for (what, question), found in judged |> List.groupBy (fun (_, _, _, _, what, question, _) -> what, question) do
        let yes arm = found |> List.filter (fun (_, _, _, own, _, _, answer) -> own = arm && answer = Some "YES") |> List.length
        printfn "%-9s %-8s %s   of %d" what question (arms |> List.map (fun arm -> $"{yes arm,6}") |> String.concat "") rows.Length

    File.WriteAllLines(Path.Combine(folder, "judged.tsv"), judged |> List.map (fun (id, _, case, arm, what, question, answer) -> String.concat "\t" [ id; case; arm; what; question; Option.defaultValue "OPEN" answer ]))
    let seconds = rows |> List.choose (fun row -> match row.TryGetProperty "Seconds" with | true, found when found.GetDouble() > 0.0 -> Some(found.GetDouble()) | _ -> None) |> List.sort
    if not seconds.IsEmpty then printfn "rewrite: median %.1f s, longest %.1f s; failed %d" seconds[seconds.Length / 2] (List.last seconds) (rows |> List.filter (fun row -> row.GetProperty("Failed").GetBoolean()) |> List.length)
| other -> failwith $"unknown part '{other}'"
