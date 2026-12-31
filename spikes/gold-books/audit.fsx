// Gold events that no op of the kept answer asks for, and each promise's pay against what it owed (docs/design/gold-books.md).
//   dotnet fsi spikes/gold-books/audit.fsx
#load "pages.fsx"
open RPGGen.Core
open RPGGen.Engine
open Pages
let short (s: string) n = let s = s.Replace("\n"," ") in s.Substring(0, min n s.Length)
// Gold events on a page that no op of the kept answer asks for: code wrote them.
let sums = System.Collections.Generic.Dictionary<string,int * int>()
let add key gold = (let n, g = (match sums.TryGetValue key with | true, v -> v | _ -> 0, 0) in sums[key] <- (n + 1, g + abs gold))
for t in all do
    let kind = if t.IsPlay then "play" else "line"
    let asked = t.Page.Requested |> List.collect (function ChangeGold(w, g) -> [ w, g ] | PayPromise(p, w, g, _) -> [ w, g ] | TendWound(h, _, p, g) -> [ p, -g; Id.ofHealer h, g ] | _ -> [])
    let events = t.Page.Events |> List.choose (function GoldChanged(w, g) -> Some(w, g) | _ -> None)
    let rec left asked events = match events with [] -> [] | e :: rest -> (match List.tryFindIndex ((=) e) asked with Some i -> left (List.removeAt i asked) rest | None -> e :: left asked rest)
    let code = left asked events
    let isHero w = List.contains w t.Before.Party
    let has f = t.Page.Events |> List.exists f
    for w, g in code do
        let why =
            if t.Page.Round.IsSome then "in a fight"
            elif has _.IsRoadTaken then "road"
            elif has (function PromiseKept _ | PromisePaid _ -> true | _ -> false) then "promise"
            elif has _.IsQuestEnded then "quest end"
            elif has _.IsCompanionJoined || has _.IsCompanionLeft then "companion"
            else "other"
        let side = if isHero w then (if g > 0 then "hero+" else "hero-") else (if g > 0 then "other+" else "other-")
        add $"{kind} code {side} {why}" g
        if why = "other" && t.IsPlay then printfn "CODE %s %s p%d %s %d | %s" t.Run t.Story t.Page.Number (Id.character w) g (short t.Page.Input 80)
    for e in t.Page.Events do match e with RansomPaid(_, _, s) -> add $"{kind} ransom paid" (List.sumBy snd s) | RansomReturned(_, s) -> add $"{kind} ransom returned" (List.sumBy snd s) | _ -> ()
    for c in t.Page.Counter |> Option.defaultValue [] do for e in c.Events do match e with GoldChanged(_, g) -> add $"{kind} counter" g | _ -> ()
    // Pay of the promises closed on this page against what they owed.
    let owed =
        t.Page.Events |> List.choose (function PromiseKept id | PromisePaid(id, _) -> t.Before.Promises |> List.tryFind (fun p -> p.Id = id) | _ -> None) |> List.distinctBy _.Id
    if not owed.IsEmpty then
        let amount = owed |> List.sumBy _.Amount
        let gain = events |> List.sumBy (fun (w, g) -> if isHero w && g > 0 then g else 0)
        let label = if owed |> List.forall _.Item.IsSome then "a thing" elif gain = amount then "just" elif gain > amount then "MORE" elif gain = 0 then "none in coin" else "less"
        add $"{kind} promise {label}" (gain - amount)
        if label = "none in coin" then printfn "PROMISE %s %s %s p%d owed %d got %d | %s | %s" label t.Run t.Story t.Page.Number amount gain (t.Page.Events |> List.choose (function PromiseKept _ -> Some "KEPT" | ItemTransferred(i, w) -> Some $"{Id.item i}>{w}" | ItemDestroyed(i, r) -> Some $"gone {Id.item i}: {r}" | GoldChanged(w, g) -> Some $"{Id.character w} {g}" | _ -> None) |> String.concat ", " |> fun s -> s.Replace("\n", " ")) (if t.Run.Contains "blind" then "(blind)" else short t.Page.Input 80)
printfn "----"
for kv in sums |> Seq.sortBy _.Key do printfn "%-34s %4d  gold %d" kv.Key (fst kv.Value) (snd kv.Value)
