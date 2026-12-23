// #315: the saved pages of the clock sets, picked by rule, committed before any draft. No model.
// From the stories where the plotter wrote a clock of its own after a turn page (census.fsx), the first such page of each
// story. tune: runs up to 22 Dec, 40 spread evenly by run and story. blind: runs of 23 Dec, 16 spread evenly.
// Ryan's own stories are not in evals/runs. Usage: dotnet fsi spikes/clock-foes-315/pick.fsx <census.tsv>
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json

let rows =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> Array.map _.Split('\t')
    |> Array.filter (fun row -> int row[1] > 0)
    |> Array.map (fun row ->
        let cut = row[0].LastIndexOf '/'
        let story = row[0].Substring(cut + 1)
        let seed = story.LastIndexOf "-s"
        {| Run = row[0].Substring(0, cut); Scenario = story.Substring(0, seed); Seed = int (story.Substring(seed + 2)); Page = int row[1] |})
    |> Array.sortBy (fun row -> row.Run, row.Scenario, row.Seed, row.Page)
    |> Array.distinctBy (fun row -> row.Run, row.Scenario, row.Seed)

let spread count (all: 'a array) = [| for k in 0 .. count - 1 -> all[k * all.Length / count] |]
let isNew (run: string) = String.CompareOrdinal(run, "20261223") >= 0
let write (name: string) rows =
    let text = JsonSerializer.Serialize(rows, JsonSerializerOptions(WriteIndented = true))
    File.WriteAllText(Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "evals", "clocks", name), text.Replace("\r\n", "\n") + "\n")

let old, fresh = rows |> Array.partition (fun row -> not (isNew row.Run))
printfn "%d stories before 23 Dec, %d of 23 Dec" old.Length fresh.Length
write "tune-saved.json" (spread 40 old)
write "blind-saved.json" (spread 16 fresh)
