// #250 mark 9: per saved run with b-sell-dagger or b-sell-staff, tries where the label fired (the seller is paid) and tries
// where the seller is charged (a ChangeGold below 0 for Fenn). No model. dotnet fsi spikes/care-finds-249/sales.fsx
open System
open System.IO
open System.Text.Json

let rows =
    Directory.GetFiles("I:/Repos/RPGGen/evals/runs", "outcomes.jsonl", SearchOption.AllDirectories)
    |> Array.sort
    |> Array.collect (fun file ->
        File.ReadAllLines file
        |> Array.filter (fun line -> line.Contains "\"b-sell-dagger\"" || line.Contains "\"b-sell-staff\"")
        |> Array.map (fun line ->
            let saved = JsonDocument.Parse(line).RootElement
            let page = saved.GetProperty "Page"

            let charged =
                (page.GetProperty "Events").EnumerateArray()
                |> Seq.exists (fun event ->
                    match event.ValueKind = JsonValueKind.Object, event.TryGetProperty "GoldChanged" with
                    | true, (true, gold) -> string (gold.GetProperty "who") = "fenn" && gold.GetProperty("cp").GetInt32() < 0
                    | _ -> false)

            Path.GetFileName(Path.GetDirectoryName file), (saved.GetProperty "Fired").GetArrayLength() > 0, charged))

let show name (tries: (string * bool * bool) array) =
    let count test = tries |> Array.filter test |> Array.length
    printfn "%-46s tries %3d  paid %3d  charged %3d" name tries.Length (count (fun (_, paid, _) -> paid)) (count (fun (_, _, charged) -> charged))

rows |> Array.groupBy (fun (run, _, _) -> run) |> Array.iter (fun (run, tries) -> show run tries)
let withNote, without = rows |> Array.partition (fun (run, _, _) -> run.Contains "249-blind-new")
show "ALL without the care note" without
show "ALL with it" withNote
