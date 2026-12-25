// #426, the second run: both arms, blind (docs/design/local-names.md section 8). No model.
// dotnet fsi spikes/local-names-426/score-2.fsx <out> <new asks runs> <head asks runs> <new plain run> <head plain run>
// Runs of one arm are joined by commas. After the readers: the same with reader-1.tsv and reader-2.tsv in <out>.
#r "../../.run/eval-426b/RPGGen.Core.dll"
#r "../../.run/eval-426b/RPGGen.Engine.dll"
#r "../../.run/eval-426b/RPGGen.Eval.dll"

open System
open System.IO
open System.Text
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let argument = fsi.CommandLineArgs
let out = argument[1]
let hash (text: string) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes text))

let played (arm: string) (runs: string) =
    [ for index, run in runs.Split ',' |> Array.indexed do
          let stories =
              File.ReadLines(Path.Combine(run, "pages.jsonl"))
              |> Seq.map (fun line -> Json.deserialize<Scorecard.SavedPage> line |> Result.defaultWith failwith)
              |> Seq.toList
              |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)

          for (scenario, seed), saved in stories do
              let pages = saved |> List.map _.Page
              let last = List.last pages
              let world = Evolve.ofPages pages
              let made = last.Events |> List.choose (function LocationCreated place -> Some place.Id | _ -> None)

              {| Arm = arm
                 Key = $"{arm} {scenario} s{seed} {index}"
                 Before = (List.item (pages.Length - 2) pages).Narration
                 Input = last.Input
                 Page = last.Narration
                 Made = made |> List.map (fun id -> world.Locations[id].Name)
                 Moved = last.Events |> List.exists _.IsPartyMoved
                 // A place just made shows what its description holds (#498).
                 Places =
                  [ for place in world.Locations.Values do
                        let mark = if List.contains place.Id made then " (new)" else ""
                        let about = if place.Description = place.Name then "" else $": {place.Description}"
                        $"- {place.Name}{mark}{about}" ]
                 Secrets =
                  [ for secret in world.Notebook.Secrets do if not (Notebook.earned secret) then $"- {secret.Truth}"
                    for entry in world.Arc |> Option.map _.Cast |> Option.defaultValue [] do $"- {entry.Name}: {entry.Role}" ] |} ]

let asks = played "new" argument[2] @ played "head" argument[3]
let plain = played "new" argument[4] @ played "head" argument[5]
let shuffled = asks |> List.sortBy (fun row -> hash $"read 426b {row.Key}") |> List.mapi (fun index row -> $"P{index + 1:D2}", row)
Directory.CreateDirectory out |> ignore

for arm in [ "new"; "head" ] do
    let mine = asks |> List.filter (fun row -> row.Arm = arm)
    let ordinary = plain |> List.filter (fun row -> row.Arm = arm)
    printfn "%s: asks %d pages, new places %d on %d pages, party moved %d (N5) | ordinary %d pages, new places %d (N4)" arm mine.Length (mine |> List.sumBy _.Made.Length) (mine |> List.filter (fun row -> not row.Made.IsEmpty) |> List.length) (mine |> List.filter _.Moved |> List.length) ordinary.Length (ordinary |> List.sumBy _.Made.Length)

let sheets = [ "reader-1.tsv"; "reader-2.tsv" ] |> List.map (fun name -> Path.Combine(out, name)) |> List.filter File.Exists

if sheets.IsEmpty then
    let lines (list: string list) = String.Join("\n", list)

    File.WriteAllText(
        Path.Combine(out, "reader.md"),
        shuffled
        |> List.map (fun (key, row) -> $"## {key}\n\n**The page before:**\n\n{row.Before}\n\n**The player writes:** {row.Input}\n\n**The page to judge:**\n\n{row.Page}\n\n**The places the story has after this page:**\n{lines row.Places}\n\n**What the DM keeps to himself:**\n{lines row.Secrets}\n")
        |> String.concat "\n"
    )

    File.WriteAllText(Path.Combine(out, "key.json"), Json.serialize (shuffled |> List.map (fun (key, row) -> key, row.Key)))
else
    let arms = shuffled |> List.map (fun (key, row) -> key, row.Arm) |> Map.ofList

    for sheet in sheets do
        let rows = File.ReadAllLines sheet |> Array.filter (fun line -> line <> "") |> Array.map (fun line -> line.Split '\t') |> Array.toList
        if (rows |> List.map (fun row -> row[0]) |> Set.ofList) <> (arms.Keys |> Set.ofSeq) then failwith $"{sheet}: not every entry once"
        for arm in [ "new"; "head" ] do
            let mine = rows |> List.filter (fun row -> arms[row[0]] = arm)
            let count column value = mine |> List.filter (fun row -> row[column] = value) |> List.length
            printfn "%s %s: N1 nowhere %d of %d that point somewhere | N2 secrets %d | N3 doubles %d | N6 answers %d, nobody able %d | #498 told and held %d, told and lost %d" (Path.GetFileName sheet) arm (count 3 "NOWHERE") (count 3 "NOWHERE" + count 3 "THERE") (count 1 "YES") (count 4 "YES") (count 2 "WHERE" + count 2 "NONE") (count 2 "NOBODY") (count 5 "HELD") (count 5 "LOST")
