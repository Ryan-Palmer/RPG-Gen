// Saved orders under tonight's rules: throws (#540), refused second acts (#517), creatures the budget calmed (#529). No model.
#load "../story-bugs/saved.fsx"
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261217"
let turns =
    Saved.stories "I:/Repos/RPGGen/evals/runs" |> Seq.filter (fun (run, _) -> run >= from)
    |> Seq.collect (fun s -> try Saved.turns s with _ -> []) |> Seq.distinctBy (fun t -> t.Page.Input, t.Page.Narration) |> Array.ofSeq
printfn "%d pages" turns.Length
let verb = Regex(@"\b(throw|throws|threw|hurl|hurls|fling|flings|toss|tosses|lob|lobs|chuck|chucks)\b", RegexOptions.IgnoreCase)
printfn "== throws"
for t in turns do
    for a in t.Page.Actions do
        if List.contains a.Actor t.Before.Party && verb.IsMatch a.Intent then
            let w = match a.Kind with Attack(_, w) -> w | _ -> None
            let blow = Throws.blowOf t.Before a w
            if a.Kind.IsAttack || blow.IsThrown then
                printfn "%s %s p%d r%b %A thrown=%b [%s] | %s" t.Run t.Story t.Page.Number t.Page.Round.IsSome (w |> Option.map Id.item) blow.IsThrown (blow.Weapon |> Option.map (fun id -> (Throws.lineOf t.Before t.Before.Characters[a.Actor] blow).Name) |> Option.defaultValue "-") a.Intent
printfn "== calmed"
for t in turns do
    let calmed = Encounter.calmed t.Earlier
    if not calmed.IsEmpty then
        for a in t.Page.Actions do
            let at = match a.Kind with Attack(x, _) -> [ x ] | Cast(_, xs) -> xs | Contest(_, x, _) -> [ x ] | UseFeature(_, Some x) -> [ x ] | _ -> []
            if at |> List.exists calmed.Contains then
                printfn "%s %s p%d r%b %s | %s | %A" t.Run t.Story t.Page.Number t.Page.Round.IsSome (Regex.Replace(sprintf "%A" a.Kind, @"\s+", " ")) a.Intent (t.Page.Rolls |> List.choose (function Refused(w, y) when w = a.Actor -> Some y | _ -> None))
