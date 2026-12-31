// The map button's pages whose answer had no move of its own (no model): what stood before the move that code put last.
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let found =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            File.ReadLines(Path.Combine(run, "pages.jsonl"))
            |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
            |> Seq.toList
            |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
            |> List.collect (fun ((scenario, _), saved) ->
                let pages = saved |> List.map _.Page |> List.sortBy _.Number

                if pages.Head.Number <> 0 || pages |> List.forall (fun page -> not (page.Timings.ContainsKey "pressmoved")) then
                    []
                else
                    List.zip pages (Evolve.empty :: Pacing.worldsOf pages |> List.truncate pages.Length)
                    |> List.filter (fun (page, _) -> page.Timings.ContainsKey "pressmoved")
                    |> List.map (fun (page, before) -> $"{Path.GetFileName run} {scenario} p{page.Number}", page, before))
            |> List.toArray
        with _ -> [||])
    |> Array.distinctBy (fun (_, page, _) -> page.Input, page.Narration)

let last = found |> Array.filter (fun (_, page, _) -> page.Requested.Length > 1 && (List.last page.Requested).IsMoveParty)
printfn "%d pages moved by the button's code, %d with other ops all before the move" found.Length last.Length

let kind (op: Op) = (sprintf "%A" op).Split([| ' '; '\n'; '{'; '(' |])[0]
last |> Array.collect (fun (_, page, _) -> page.Requested |> List.map kind |> List.toArray) |> Array.countBy id |> Array.sortByDescending snd |> printfn "%A"

for name, page, before in last do
    let ops = page.Requested |> List.map (fun op -> (sprintf "%A" op).Replace("\n", " ").Split(' ', System.StringSplitOptions.RemoveEmptyEntries) |> String.concat " ") |> List.map (fun text -> text.Substring(0, min 230 text.Length))
    let here = before.Characters.Values |> Seq.filter (fun who -> who.Location = before.PartyLocation && not (List.contains who.Id before.Party)) |> Seq.map (fun who -> Id.character who.Id) |> String.concat ","
    let ops = ops |> String.concat "\n   "
    printfn "## %s | from %s (with %s)\nIN %s\n   %s\nBEAT %s" name (Id.location before.PartyLocation) here page.Input ops (page.Beat.ReplaceLineEndings " ")

// Things that the answer made "here", and what the next five pages do with them.
printfn "\n==== THINGS MADE HERE"
let stories = System.Collections.Generic.Dictionary<string, Page list>()

for name, page, before in last do
    let made = page.Requested |> List.choose (function CreateItem { Name = thing; Destination = Destination "here" } -> Some thing | _ -> None)

    if not made.IsEmpty then
        let run = name.Split(' ')[0]
        let scenario = name.Split(' ')[1]
        let pages =
            File.ReadLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
            |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
            |> Seq.filter (fun saved -> saved.Scenario = scenario)
            |> Seq.toList
            |> List.groupBy _.Seed
            |> List.map (snd >> List.map _.Page >> List.sortBy _.Number)
            |> List.find (List.exists (fun other -> other.Input = page.Input && other.Narration = page.Narration))
        let toward = match List.last page.Requested with MoveParty place -> Id.location place | _ -> ""
        printfn "## %s %A left %s, came to %s" name made (Id.location before.PartyLocation) toward
        for next in pages |> List.filter (fun next -> next.Number > page.Number && next.Number <= page.Number + 5) do
            let words = made |> List.collect (fun thing -> thing.ToLower().Split(' ', '-') |> Array.toList) |> List.filter (fun word -> word.Length > 3)
            let hits (text: string) = words |> List.exists (fun word -> text.ToLower().Contains word)
            let ops = next.Requested |> List.map (fun op -> (sprintf "%A" op).Replace("\n", " ")) |> List.filter hits |> List.map (fun text -> text.Substring(0, min 150 text.Length))
            if hits next.Input || not ops.IsEmpty then printfn "  p%d IN %s\n     %A" next.Number (next.Input.Substring(0, min 200 next.Input.Length)) ops
