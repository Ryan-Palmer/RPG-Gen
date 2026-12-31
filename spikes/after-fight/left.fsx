/// What the saved fights left behind, and what the party did about it (docs/design/after-fight-read.md). No model.
///   dotnet fsi spikes/after-fight/left.fsx <evals/runs> <report> [from]
#load "../story-bugs/saved.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Saved

let args = fsi.CommandLineArgs |> Array.tail
let from = args |> Array.tryItem 2 |> Option.defaultValue "20261224"

let within pattern (text: string) = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)

let kinds =
    [ "loot", @"\b(?:search|loot|rifle|frisk|strip|go through|pockets?|bod(?:y|ies)|corpses?|remains|the dead|belongings)"
      "arms", @"\b(?:take|takes|grab|pick|picks|collect|gather)\b.*\b(?:sword|scimitar|axe|bow|crossbow|dagger|shield|armou?r|spear|mace|weapons?)"
      "shots", @"\b(?:arrows?|bolts|javelins?|ammunition)\b"
      "captive", @"\b(?:tie|ties|bind|binds|rope|prisoners?|captives?|hand .* over to|the watch|untie|let .* go|free (?:him|her|them))\b" ]

let opName (op: Op) = Denials.opName op

let found =
    stories args[0]
    |> Seq.filter (fun (run, _) -> run >= from)
    |> Seq.collect (fun story ->
        let turns = try turns story with _ -> []
        turns
        |> List.filter (fun turn ->
            turn.Page.Round.IsNone
            && turn.Before.Combat.IsNone
            && turn.Before.Characters.Values
               |> Seq.exists (fun one ->
                   not (List.contains one.Id turn.Before.Party)
                   && one.Location = turn.Before.PartyLocation
                   && (one.Life <> Alive || turn.Before.PaidFoes.Contains one.Id))))
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

let report = new StreamWriter(args[1])
fprintfn report "%d pages with a beaten foe where the party is" found.Length

for name, pattern in kinds do
    let ones = found |> List.filter (fun turn -> within pattern turn.Page.Input)
    printfn "%s: %d pages" name ones.Length
    printfn "   with a refusal: %d" (ones |> List.filter (fun turn -> not turn.Page.Rejected.IsEmpty) |> List.length)
    let gained (turn: Turn) =
        let isOurs who = List.contains who turn.Before.Party
        Evolve.pageEvents turn.Page
        |> List.choose (fun event ->
            match event with
            | ItemTransferred(_, HeldBy who) when isOurs who -> Some "moved"
            | ItemCreated { Holder = HeldBy who } when isOurs who -> Some "made"
            | GoldChanged(who, gold) when gold > 0 && isOurs who -> Some "gold"
            | _ -> None)
        |> List.distinct
    let gains = ones |> List.map gained
    for one in [ "moved"; "made"; "gold" ] do printfn "   %s: %d" one (gains |> List.filter (List.contains one) |> List.length)
    printfn "   nothing: %d" (gains |> List.filter List.isEmpty |> List.length)
    for turn in ones do
        let page = turn.Page
        fprintfn report "\n[%s] %s %s p%d" name turn.Run turn.Story page.Number
        fprintfn report "INPUT %s" page.Input
        for one in World.present turn.Before do
            if not (List.contains one.Id turn.Before.Party) then
                let has = World.itemsHeldBy one.Id turn.Before |> List.map _.Name |> String.concat ", "
                fprintfn report "  HERE %s %A %A paid %b purse %d: %s; %s" one.Name one.Life one.Attitude (turn.Before.PaidFoes.Contains one.Id) one.Purse has (one.Conditions.Keys |> Seq.map string |> String.concat ",")
        fprintfn report "  BEAT %s" page.Beat
        for op in page.Requested do fprintfn report "  OP %s" (Regex.Replace(sprintf "%A" op, @"\s+", " "))
        for refusal in page.Rejected do fprintfn report "  REFUSED %s: %s" (opName refusal.Op) (String.concat "; " refusal.Errors)
report.Dispose()
