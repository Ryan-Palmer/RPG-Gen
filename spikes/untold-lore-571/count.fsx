// #571: a truth of the DM notes that a page wrote into the lore or a fact though no page has its words. No model.
// dotnet fsi spikes/untold-lore-571/count.fsx <the run stamp from which #507 is live: 20261225-134204>
#load "../story-bugs/saved.fsx"
open System.Collections.Generic
open RPGGen.Core
let seen = HashSet<string>()
let rows = ResizeArray()
let pagesBy = Dictionary<bool,int>()
let landedAt = fsi.CommandLineArgs[1]
for run, story in Saved.stories "I:/Repos/RPGGen/evals/runs" do
    let turns = Saved.turns (run, story)
    for t in turns do
        if seen.Add(string t.Page.Number + t.Page.Narration) then
            let isNew = run >= landedAt
            pagesBy[isNew] <- (match pagesBy.TryGetValue isNew with | true, n -> n + 1 | _ -> 1)
            let texts = t.Page.Events |> List.choose (function LoreAdded x -> Some("lore", x) | FactSet(k, v) -> Some("fact", v + " / " + k.Replace('-', ' ')) | _ -> None)
            if not texts.IsEmpty then
                for s in t.Before.Notebook.Secrets do
                    let gives = Copies.givesAway t.Before s.Truth
                    for kind, x in texts do
                        if gives x then
                            let told = (t.Earlier @ [ t.Page ]) |> List.exists (fun p -> gives p.Narration)
                            let state = if s.ToldOn.IsSome then "told" elif s.EarnedOn.IsSome then "earned" else "unearned"
                            let waiting = Notebook.waiting t.Before |> List.contains s.Truth
                            rows.Add(isNew, kind, state, told, waiting, run, t.Story, t.Page.Number, s.Truth, x)
for KeyValue(k, n) in pagesBy do printfn "since #507=%b different turn pages %d" k n
for key, g in rows |> Seq.groupBy (fun (n, k, s, told, w, _, _, _, _, _) -> n, k, s, told, w) |> Seq.sortBy fst do
    let n, k, s, told, w = key
    printfn "since507=%b %s truth=%s  a page has its words=%b  code sees it as waiting=%b : %d" n k s told w (Seq.length g)
printfn "---- since #507, no page has the words"
for n, k, s, told, w, run, st, num, truth, x in rows do if n && not told then printfn "%s %s p%d %s %s waiting=%b\n   T %s\n   L %s" run st num k s w truth x
