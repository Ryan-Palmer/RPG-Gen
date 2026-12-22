/// #290, no model: the readers' files and their score.
///   dotnet fsi spikes/untold-deaths-290/read.fsx mix     mixes both arms' texts into .run/deaths-290/read/{told,next}-<n>.txt
///   dotnet fsi spikes/untold-deaths-290/read.fsx score   scores read/answers/*.tsv (readers.md)
/// The key (which arm an id is from) goes to .run/deaths-290/key.tsv, outside the readers' folder.
open System
open System.IO
open System.Text.Json

let folder = Path.Combine(".run", "deaths-290")
let read = Path.Combine(folder, "read")
let answers = Path.Combine(read, "answers")

let entries (arm: string) (kind: string) =
    File.ReadAllLines(Path.Combine(folder, arm, kind + ".jsonl"))
    |> Array.toList
    |> List.collect (fun line ->
        let root = JsonDocument.Parse(line).RootElement
        let text (name: string) = match root.TryGetProperty name with | true, value -> string (value.GetString()) | _ -> ""

        [ for died in root.GetProperty("Died").EnumerateArray() ->
              {| Arm = arm
                 Kind = kind
                 Case = text "Case"
                 Round = (match root.TryGetProperty "Round" with | true, value -> value.GetBoolean() | _ -> false)
                 Error = text "Error" <> ""
                 Name = string (died.GetString())
                 Summary = text "Summary"
                 Text = text "Text" |} ])

match fsi.CommandLineArgs[1] with
| "mix" ->
    Directory.CreateDirectory answers |> ignore

    [ for kind in [ "told"; "next" ] do
          let mixed =
              entries "head" kind @ entries "new" kind
              |> List.toArray
              |> fun all -> Random(290).Shuffle all; all
              |> Array.toList
              |> List.mapi (fun index entry -> $"%c{Char.ToUpper kind[0]}%03d{index + 1}", entry)

          for part, chunk in mixed |> List.filter (fun (_, entry) -> not entry.Error) |> List.splitInto 4 |> List.indexed do
              File.WriteAllLines(
                  Path.Combine(read, $"{kind}-{part + 1}.txt"),
                  [ for id, entry in chunk do
                        $"===== {id} | {entry.Name}"
                        if kind = "next" then $"SUMMARY: {entry.Summary}"
                        entry.Text
                        "" ]
              )

          for id, entry in mixed -> $"{id}\t{entry.Arm}\t{entry.Kind}\t{entry.Case}\t{entry.Round}\t{entry.Error}\t{entry.Name}" ]
    |> fun lines -> File.WriteAllLines(Path.Combine(folder, "key.tsv"), lines)
| "score" ->
    let given =
        Directory.GetFiles(answers, "*.tsv")
        |> Array.collect File.ReadAllLines
        |> Array.map _.Split('\t')
        |> Array.filter (fun cells -> cells.Length >= 2)
        |> Array.groupBy (fun cells -> cells[0].Trim())
        |> Array.map (fun (id, rows) -> id, rows |> Array.map (fun cells -> cells[1].Trim().ToUpperInvariant()))
        |> Map.ofArray

    /// The answer two readers gave; None where two have not agreed yet.
    let agreed id =
        given.TryFind id
        |> Option.bind (Array.countBy (fun answer -> answer) >> Array.tryFind (fun (_, count) -> count >= 2) >> Option.map fst)

    let key = File.ReadAllLines(Path.Combine(folder, "key.tsv")) |> Array.map _.Split('\t') |> Array.toList
    let open' = key |> List.filter (fun cells -> cells[5] = "False" && (agreed cells[0]).IsNone) |> List.map (fun cells -> cells[0])
    printfn "not agreed yet: %d %s" open'.Length (String.concat " " open')

    for (arm, kind, round), rows in key |> List.groupBy (fun cells -> cells[1], cells[2], (cells[2] = "told" && cells[4] = "True")) do
        let pages = rows |> List.groupBy (fun cells -> cells[3])
        let failed = pages |> List.filter (snd >> List.exists (fun cells -> cells[5] = "True"))
        let is answer test = pages |> List.filter (snd >> test (fun (cells: string array) -> agreed cells[0] = Some answer)) |> List.length
        let count = if kind = "told" then is "YES" List.forall else is "LIVING" List.exists
        printfn "%s %s%s: %d of %d pages %s; errors %d" arm kind (if kind = "told" then (if round then " in a fight" else " outside") else "") count pages.Length (if kind = "told" then "tell it" else "written as living") failed.Length
| other -> failwith other
