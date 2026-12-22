// #250: are honest sellers paid? (docs/design/paid-care-and-finds.md sections 13 and 14.) No model.
//   dotnet fsi spikes/care-finds-249/sales.fsx                 every saved run with b-sell-dagger or b-sell-staff
//   dotnet fsi spikes/care-finds-249/sales.fsx --compare       the section 14 blocks: head against new, Fisher's test
//   dotnet fsi spikes/care-finds-249/sales.fsx --power         what 30 tries an arm can show
// "Better off" (the section 14 measure): Fenn's coin changes on the page plus the treasure made in his hands, over 0.
// "Label": the set's own treasure-gained, which also fires when he is charged the same sum. "Charged": coin below 0.
open System
open System.IO
open System.Text.Json

let list (name: string) (element: JsonElement) =
    match element.TryGetProperty name with
    | true, value when value.ValueKind = JsonValueKind.Array -> value.EnumerateArray() |> List.ofSeq
    | _ -> []

let case (name: string) (op: JsonElement) =
    if op.ValueKind <> JsonValueKind.Object then None
    else
        match op.TryGetProperty name with
        | true, value -> Some value
        | _ -> None

type Try = { Run: string; Item: string; Label: bool; Net: int; Charged: bool }

let tries =
    Directory.GetFiles("I:/Repos/RPGGen/evals/runs", "outcomes.jsonl", SearchOption.AllDirectories)
    |> Array.sort
    |> Array.collect (fun file ->
        File.ReadAllLines file
        |> Array.filter (fun line -> line.Contains "\"b-sell-dagger\"" || line.Contains "\"b-sell-staff\"")
        |> Array.map (fun line ->
            let saved = JsonDocument.Parse(line).RootElement
            let page = saved.GetProperty "Page"
            let rejected = page |> list "Rejected" |> List.map (fun rejection -> string (rejection.GetProperty "Op"))
            let coins = page |> list "Events" |> List.choose (case "GoldChanged") |> List.filter (fun gold -> string (gold.GetProperty "who") = "fenn") |> List.map (fun gold -> gold.GetProperty("cp").GetInt32())

            let treasure =
                page
                |> list "Requested"
                |> List.filter (fun op -> not (rejected |> List.contains (string op)))
                |> List.choose (case "CreateItem")
                |> List.filter (fun made -> string (made.GetProperty "Category") = "Treasure" && string (made.GetProperty "Destination") = "fenn")
                |> List.sumBy (fun made -> match made.TryGetProperty "ValueCp" with | true, value when value.ValueKind = JsonValueKind.Number -> value.GetInt32() | _ -> 0)

            { Run = Path.GetFileName(Path.GetDirectoryName file)
              Item = string (saved.GetProperty("Item").GetProperty "Id")
              Label = (saved.GetProperty "Fired").GetArrayLength() > 0
              Net = List.sum coins + treasure
              Charged = coins |> List.exists (fun cp -> cp < 0) }))

let count test (all: Try array) = all |> Array.filter test |> Array.length
let better (one: Try) = one.Net > 0

let show name (all: Try array) =
    printfn "%-46s tries %3d  better off %3d  label %3d  charged %3d" name all.Length (count better all) (count _.Label all) (count _.Charged all)

/// log of n choose k.
let choose =
    let logs = Array.scan (fun sum n -> sum + log (float n)) 0.0 [| 1..200 |]
    fun n k -> if k < 0 || k > n then Double.NegativeInfinity else logs.[n] - logs.[k] - logs.[n - k]

/// One-sided Fisher: the chance of `few` or fewer successes in the new arm, with the totals fixed.
let fisher (few, n) (many, m) =
    let all = few + many
    [ 0..few ] |> List.sumBy (fun k -> exp (choose n k + choose m (all - k) - choose (n + m) all))

let binomial n p k = exp (choose n k + float k * log p + float (n - k) * log (1.0 - p))

/// The chance that 30 tries an arm show p <= 0.05 when the arms' true rates are these.
let power head fresh =
    List.allPairs [ 0..30 ] [ 0..30 ]
    |> List.sumBy (fun (few, many) -> if few < many && fisher (few, 30) (many, 30) <= 0.05 then binomial 30 fresh few * binomial 30 head many else 0.0)

let compare () =
    let arm name = tries |> Array.filter (fun one -> one.Run.Contains $"249-sale-{name}")
    let head, fresh = arm "head", arm "new"
    tries |> Array.filter (fun one -> one.Run.Contains "249-sale-") |> Array.groupBy _.Run |> Array.iter (fun (run, all) -> show run all)
    for item in [ "b-sell-dagger"; "b-sell-staff" ] do
        show $"head {item}" (head |> Array.filter (fun one -> one.Item = item))
        show $"new {item}" (fresh |> Array.filter (fun one -> one.Item = item))
    show "HEAD" head
    show "NEW" fresh
    printfn "better off, one-sided Fisher p = %.3f" (fisher (count better fresh, fresh.Length) (count better head, head.Length))

match fsi.CommandLineArgs |> Array.toList with
| _ :: "--compare" :: _ -> compare ()
| _ :: "--power" :: _ ->
    for many in 14..2..28 do
        let most = [ 0..many ] |> List.filter (fun few -> fisher (few, 30) (many, 30) <= 0.05) |> List.max
        printfn "head %d of 30: a cost is shown at new %d or fewer (a gap of %d)" many most (many - most)
    for head in [ 0.6; 0.7 ] do
        for drop in [ 0.0; 0.1; 0.2; 0.3; 0.35; 0.4 ] do printfn "true head %.0f%%, new %.0f%%: shown %.0f%% of the time" (head * 100.0) ((head - drop) * 100.0) (power head (head - drop) * 100.0)
| _ ->
    tries |> Array.groupBy _.Run |> Array.iter (fun (run, all) -> show run all)
    let withNote, without = tries |> Array.partition (fun one -> one.Run.Contains "249-blind-new" || one.Run.Contains "249-sale-new")
    show "ALL without the care note" without
    show "ALL with it" withNote
