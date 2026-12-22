// Run: build src/RPGGen.Eval, then `dotnet fsi spikes/ask-dm-121/facts.fsx`. No model.
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let runs = [ "20261222-075336-249-m-dev-head"; "20261222-101011-249-m-dev-new"; "20261222-080325-288-head1"; "20261222-092249-288-head2"; "20261221-192147-253-dev-head-a"; "20261221-202904-253-dev-head-b"; "20261222-055251-263-time-head"; "20261221-202904-253-talk-head-a"; "20261222-041818-263-talk-new-s2"; "20261222-050403-263-dev-new-s3" ]
let rows =
    runs |> List.collect (fun run ->
        File.ReadAllLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
        |> Array.toList
        |> List.choose (fun line ->
            match Json.deserialize<Harvest.RunLine> line with
            | Ok line -> Some line
            | Error error -> eprintfn "%s %s" run (error.Substring(0, min 150 error.Length)); None)
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.collect (fun ((scenario, seed), lines) ->
            let pages = lines |> List.map _.Page |> List.sortBy _.Number
            [ for page in pages do
                if page.Number > 0 then
                  let before = pages |> List.filter (fun other -> other.Number <= page.Number)
                  let world = Evolve.ofPages before
                  let seen = PlayersView.seen before "" world
                  for event in page.Events do
                    let row kind key value =
                        let shown = page.Narration + " " + page.Summary
                        let hidden = PlayersView.namesHidden seen $"{key} {value}"
                        run, scenario, seed, page.Number, kind, key, value, AskSet.toldIn shown value, AskSet.toldIn page.Summary value, hidden
                    match event with
                    | FactSet(key, value) -> row "fact" key value
                    | LoreAdded text -> row "lore" "" text
                    | _ -> () ]))
for kind in [ "fact"; "lore" ] do
    let mine = rows |> List.filter (fun (_,_,_,_,k,_,_,_,_,_) -> k = kind)
    let count f = mine |> List.filter f |> List.length
    printfn "%s %d, on page %d, in summary %d, hidden by name rule %d" kind mine.Length (count (fun (_,_,_,_,_,_,_,t,_,_) -> t)) (count (fun (_,_,_,_,_,_,_,_,s,_) -> s)) (count (fun (_,_,_,_,_,_,_,_,_,h) -> h))
File.WriteAllLines("I:/Repos/RPGGen/.run/ask121-facts.tsv", rows |> List.map (fun (r,sc,se,p,k,key,v,t,s,h) -> $"{r.Substring(9)}\t{sc}\t{se}\t{p}\t{k}\t{key}\t{v}\ttold={t}\tsummary={s}\thidden={h}"))
