open System.IO
open System.Text.Json
// The readers' answers are beside this script; `next.json` is what next.fsx writes. From the repo root:
// next.fsx, then this.
let read (f: string) =
    [ for line in File.ReadLines(Path.Combine(__SOURCE_DIRECTORY__, f)) do
          let c = line.Split '\t'
          if c.Length >= 3 then int (c[0].Trim()), (c[1].Trim(), c[2].Trim()) ] |> Map.ofList
let one = Map.fold (fun m k v -> Map.add k v m) (read "next-a1.tsv") (read "next-b1.tsv")
let two = Map.fold (fun m k v -> Map.add k v m) (read "next-a2.tsv") (read "next-b2.tsv")
let rows =
    JsonDocument.Parse(File.ReadAllText ".run/next.json").RootElement.EnumerateArray()
    |> Seq.sortBy (fun r -> r.GetProperty("id").GetString()) |> List.ofSeq
printfn "readers %d %d rows %d" one.Count two.Count rows.Length
let all = [ for i, r in List.indexed rows -> i, r.GetProperty("who").GetString(), r.GetProperty("leftAtOnce").GetBoolean(), fst one[i], fst two[i], snd one[i], snd two[i] ]
// verdicts where the two readers agree on at / not at
let at x y = if x = "AT" && y = "AT" then Some true elif x <> "AT" && y <> "AT" then Some false else None
let tally (name: string) (cases: (int * bool option) list) =
    let t = cases |> List.filter (fun c -> snd c = Some true) |> List.length
    let f = cases |> List.filter (fun c -> snd c = Some false) |> List.length
    printfn "%s: %d cases, there %d, not there %d, readers differ %d, truly there %.0f%%" name cases.Length t f (cases.Length - t - f) (100.0 * float t / float (max 1 (t + f)))
let today = [ for i, _, _, a, b, _, _ in all -> i, at a b ]
let next = [ for i, _, left, _, _, c, d in all do if not left then yield i, at c d ]
tally "today (the move page)" today
tally "next-page rule" next
tally "move page, same moves as next-page rule" [ for i, _, left, a, b, _, _ in all do if not left then yield i, at a b ]
let lost = all |> List.filter (fun (_, _, left, _, _, _, _) -> left)
printfn "moved on at once: %d of %d; of those both had them there on the move page: %d" lost.Length all.Length (lost |> List.filter (fun (_, _, _, a, b, _, _) -> at a b = Some true) |> List.length)
let pairs = [ for i, _, left, a, b, c, d in all do if not left then yield at a b, at c d ]
for x in [ Some true; Some false ] do
    for y in [ Some true; Some false ] do
        printfn "move page %A -> next page %A: %d" x y (pairs |> List.filter ((=) (x, y)) |> List.length)
for label, pick in [ "label ALL went", (fun w -> w = "ALL"); "label NOBODY", (fun w -> w = "NOBODY"); "label one went", (fun w -> w <> "ALL" && w <> "NOBODY") ] do
    tally (label + ", today") [ for i, w, _, a, b, _, _ in all do if pick w then yield i, at a b ]
    tally (label + ", next page") [ for i, w, left, _, _, c, d in all do if pick w && not left then yield i, at c d ]
