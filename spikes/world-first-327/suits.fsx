// #327: do P's plans hang together and suit more often where their trouble suits the world (docs/design/world-first.md section 15)?
// No model. By the table's labels, or with `blind` by the blind reader's alone, whose row numbers are those of 24 December.
// Usage: dotnet fsi spikes/world-first-327/suits.fsx <run folder> [blind]
#load "../refs.fsx"
#load "settings.fsx"
open System
open System.IO
open System.Text.Json.Nodes
open RPGGen.Core.Tables
open RPGGen.Core.Tables.Rows
let run = fsi.CommandLineArgs[1] + "/"
let json (path: string) = nonNull (JsonNode.Parse(File.ReadAllText path))
let blind = fsi.CommandLineArgs |> Array.contains "blind"
let answers = if blind then Some(json (run + "trouble-labels-blind.json")) else None
let at (key: string) (node: JsonNode) : JsonNode = nonNull node[key]
let seedOf (id: string) = id |> Seq.fold (fun total letter -> (total * 31 + int letter) % 1_000_003) 3270
let world w = Settings.worlds |> List.find (fun (x, _, _) -> x = w)
/// The run dealt from the first 73 rows, before they had settings or `Harsh`.
let dealt w repeat =
    let _, _, needs = world w
    let order = Threats.threats |> List.indexed |> List.truncate 73 |> List.filter (fun (_, r) -> allowed r.Needs (Set.ofList (Need.Harsh :: needs))) |> List.toArray
    Random(seedOf w).Shuffle order
    order |> Array.skip ((repeat - 1) * 3) |> Array.truncate 3
let fits w (index: int, row: Threat) =
    let _, s, n = world w
    match answers with
    | None -> suits row.Settings (Set.ofList s) && allowed row.Needs (Set.ofList n)
    | Some a ->
        let one = at (string (index + 1)) a
        let names = (at "settings" one).AsArray() |> Seq.map (fun x -> (nonNull x).ToString()) |> Set.ofSeq
        s |> List.exists (fun x -> names.Contains(string x)) && not ((at "harsh" one).GetValue<bool>())
let a1, a2 = json (run + "A1.json"), json (run + "A2.json")
let yes q n = [ a1; a2 ] |> List.forall (fun a -> (a |> at q |> at n).GetValue<bool>())
let picked = File.ReadAllLines(run + "drafts.jsonl") |> Array.map (fun l -> let j = nonNull (JsonNode.Parse l) in ((at "World" j).ToString(), (at "Arm" j).ToString(), int ((at "Repeat" j).ToString())), (match j["Trouble"] with null -> "" | t -> t.ToString())) |> Map.ofArray
let rows =
    [ for l in File.ReadAllLines(run + "key.txt") do
        let p = l.Split ' '
        if p.Length = 4 && p[0] = "A" && p[2] = "P" && not (p[1].StartsWith "t-") then
            let w, n = p[1].Substring(0, p[1].LastIndexOf '-'), int p[3]
            let three = dealt w n
            fits w three[match picked[w, "P", n] with "First" -> 0 | "Second" -> 1 | _ -> 2], (three |> Array.exists (fits w)), yes "hangs" p[1], yes "suits" p[1] ]
for good in [ true; false ] do
    let r = rows |> List.filter (fun (f, _, _, _) -> f = good)
    printfn "trouble suits %b: %d plans, hangs %d, suits %d, both %d" good r.Length (r |> List.filter (fun (_, _, h, _) -> h) |> List.length) (r |> List.filter (fun (_, _, _, s) -> s) |> List.length) (r |> List.filter (fun (_, _, h, s) -> h && s) |> List.length)
printfn "none of the three suited: %d" (rows |> List.filter (fun (_, any, _, _) -> not any) |> List.length)
