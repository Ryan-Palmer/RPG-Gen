#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval
type Item = { id: string; input: string; beat: string; movedTo: string; here: string; byQuestion: bool; who: string; party: string list }
let items =
    [ for f in [ "who-gate.json"; "who-gate-more.json" ] do
          let doc = JsonDocument.Parse(File.ReadAllText("evals/labelled/" + f))
          for e in doc.RootElement.GetProperty("items").EnumerateArray() do
              let s (n: string) = match e.TryGetProperty n with | true, v when v.ValueKind = JsonValueKind.String -> v.GetString() | _ -> ""
              let byQ = match e.TryGetProperty "byQuestion" with | true, v -> v.GetBoolean() | _ -> false
              if s "movedTo" <> "" && s "movedTo" <> s "here" && not byQ then
                  yield {| id = s "id"; input = s "input"; beat = s "beat"; movedTo = s "movedTo"; who = s "who" |} ]
printfn "moves %d" items.Length
let wanted = items |> List.map (fun i -> (i.input, i.beat), i) |> Map.ofList
let found = System.Collections.Generic.Dictionary<string, _>()
for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
    let file = Path.Combine(folder, "pages.jsonl")
    if File.Exists file then
        match Images.readSet file with
        | Error _ -> ()
        | Ok stories ->
            for name, seed, pages in stories do
                let pages = List.ofSeq pages
                for page in pages do
                    match wanted.TryFind((page.Input, page.Beat)) with
                    | Some item when not (found.ContainsKey item.id) ->
                        match pages |> List.tryFind (fun p -> p.Number = page.Number + 1) with
                        | Some next ->
                            let before = Evolve.ofPages (pages |> List.filter (fun p -> p.Number <= page.Number))
                            let after = Evolve.ofPages (pages |> List.filter (fun p -> p.Number <= next.Number))
                            found[item.id] <-
                                {| id = item.id; run = Path.GetFileName folder; story = name; seed = seed; page = page.Number
                                   place = before.Locations[before.PartyLocation].Name; moveTo = item.movedTo; who = item.who
                                   first = page.Narration; nextInput = next.Input; second = next.Narration
                                   leftAtOnce = after.PartyLocation <> before.PartyLocation
                                   fight = after.Combat.IsSome |}
                        | None -> ()
                    | _ -> ()
printfn "with a next page %d" found.Count
let rows = List.ofSeq found.Values
printfn "next page moves them away (Core) %d, ends in a fight %d" (rows |> List.filter _.leftAtOnce |> List.length) (rows |> List.filter _.fight |> List.length)
printfn "%A" (rows |> List.countBy _.who |> List.sortByDescending snd |> List.truncate 8)
File.WriteAllText(".run/book-shape/next.json", JsonSerializer.Serialize rows)
