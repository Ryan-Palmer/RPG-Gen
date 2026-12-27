// Lines that begin with a walk to a named place the party knows and is not at, outside a fight: did the log move them? By day. No model.
//   dotnet fsi spikes/hunt-1227b/walks.fsx [from] [list from this run on]
#load "../story-bugs/saved.fsx"
open RPGGen.Engine
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
let argument index otherwise = fsi.CommandLineArgs |> Array.tryItem index |> Option.defaultValue otherwise
let from, listed = argument 1 "20261220", argument 2 "20261227-15"
let walk = @"\b(go|goes|walk|walks|head|heads|return|returns|climb|climbs|run|runs|follow|hurry|set out|make our way|leave|sail|ride|descend)\b"
let named (world: World) (line: string) =
    let bare (name: string) = Regex.Replace(name, @"^(the|a)\s+", "", RegexOptions.IgnoreCase)
    world.Locations.Values
    |> Seq.filter (fun place -> Regex.IsMatch(line, $@"{walk}[^.!?""]{{0,40}}\b(to|into|down|up|for|onto|in|toward|towards)\s+(the\s+|our\s+)?{Regex.Escape(bare place.Name)}\b", RegexOptions.IgnoreCase))
    |> List.ofSeq
let bare (name: string) = Regex.Escape(Regex.Replace(name, @"^(the|a)\s+", "", RegexOptions.IgnoreCase))
/// People named as the end of the walk who stand at another known place.
let people (world: World) (line: string) =
    world.Characters.Values
    |> Seq.filter (fun person -> not (List.contains person.Id world.Party) && person.Life.IsAlive)
    |> Seq.filter (fun person -> Regex.IsMatch(line, $@"{walk}[^.!?""]{{0,30}}\b(to|up to|over to|down to)\s+(the\s+)?{bare person.Name}\b", RegexOptions.IgnoreCase))
    |> Seq.choose (fun person -> world.Locations.TryFind person.Location)
    |> List.ofSeq
let found =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> Seq.choose (fun turn ->
        let here = (World.heroes turn.Before |> List.head).Location
        let asked = named turn.Before turn.Page.Input @ people turn.Before turn.Page.Input |> List.distinctBy _.Id |> List.filter (fun place -> place.Id <> here)
        let shut = turn.Page.Round.IsSome || turn.Before.Combat.IsSome || (World.heroes turn.Before |> List.exists (fun hero -> not hero.Life.IsAlive))
        if asked.IsEmpty || shut || (named turn.Before turn.Page.Input |> List.exists (fun place -> place.Id = here)) then None else Some(turn, asked))
    |> List.ofSeq
let moved (turn: Saved.Turn) = turn.Page.Events |> List.exists _.IsPartyMoved
let reason (turn: Saved.Turn) =
    if moved turn then "moved"
    elif turn.Page.Rolls |> List.exists _.IsRefused then "stays, a refusal on the page"
    elif turn.Page.Rolls |> List.exists (fun roll -> not roll.IsUnrolled) then (if turn.Page.Rolls |> List.exists (fun roll -> (match roll with Checked(success = won) | Contested(actorWins = won) | Helped(success = won) -> won | _ -> false)) then "STAYS, a roll won" else "stays, all rolls lost")
    elif turn.After.Combat.IsSome then "stays, a fight began"
    else "STAYS, nothing stopped them"
for turn, asked in found |> List.filter (fst >> moved >> not) do
    let here = turn.Before.Locations[(World.heroes turn.Before |> List.head).Location]
    printfn "=== %s %s p%d [%s]\n HERE %s | TO %s | WAYS %s" turn.Run turn.Story turn.Page.Number (reason turn) here.Name (asked |> List.map _.Name |> String.concat ", ") (here.Exits |> Seq.map (fun way -> turn.Before.Locations.TryFind way.To |> Option.map _.Name |> Option.defaultValue "?") |> String.concat ", ")
    printfn " LINE %s" turn.Page.Input
    for action in turn.Page.Actions do printfn " ACT %s: %s %s" (Id.character action.Actor) action.Intent ((sprintf "%A" action.Kind).Replace("\n", " "))
    printfn " EVENTS %s" (turn.Page.Events |> List.map (fun event -> (sprintf "%A" event).Replace("\n", " ") |> fun text -> text[..min 110 (text.Length - 1)]) |> String.concat " ;; ")
    printfn " MARKS %s" (turn.Page.Timings |> Seq.filter (fun pair -> (pair.Key.StartsWith "move" || pair.Key.Contains "shape" || pair.Key.Contains "leave" || pair.Key.Contains "drop") && pair.Value > 0.0) |> Seq.map (fun pair -> $"{pair.Key} {pair.Value:F2}") |> String.concat ", ")
    printfn " BEAT %s\n PAGE %s" (turn.Page.Beat.Replace("\n", " ")) (turn.Page.Narration.Replace("\n", " "))
printfn "##### RAW"
for turn, _ in found |> List.filter (fst >> moved >> not) do
    let short (op: obj) = (sprintf "%A" op).Replace("\n", " ") |> fun text -> System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ") |> fun text -> text[..min 170 (text.Length - 1)]
    printfn "--- %s %s p%d requested %d first %s" turn.Run turn.Story turn.Page.Number turn.Page.Requested.Length (turn.Page.FirstOps |> Option.map (List.length >> string) |> Option.defaultValue "-")
    for op in turn.Page.Requested do printfn "  R %s" (short op)
    for drop in turn.Page.Rejected do printfn "  X %s | %A" (short drop.Op) drop.Errors
    for op in Option.defaultValue [] turn.Page.FirstOps do printfn "  F %s" (short op)
    for drop in Option.defaultValue [] turn.Page.FirstRejected do printfn "  FX %s | %A" (short drop.Op) drop.Errors
