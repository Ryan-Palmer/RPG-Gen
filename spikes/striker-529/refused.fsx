// #529: every blow by a hero that was refused on an ordinary page: why, whom it was aimed at, and what that one is in the log. No model.
// `Drawn` needs a build of claude/next-door-541 (`Combat.drawnIn`, #541).
//   dotnet fsi spikes/striker-529/refused.fsx <out.json> [<first run stamp>]
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let from = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261224"

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.filter _.Page.Round.IsNone
    |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)

let blows (turn: Saved.Turn) =
    let world = turn.Before
    let raw = turn.Page.Interpreted |> Option.map _.Answer |> Option.defaultValue []
    let refusals = turn.Page.Rolls |> List.choose (function Refused(who, reason) -> Some(who, reason) | _ -> None)
    turn.Page.Actions
    |> List.filter (fun action -> List.contains action.Actor world.Party)
    |> List.choose (fun action ->
        let asked = raw |> List.tryPick (fun one -> match one.Kind with Attack(target, _) when one.Actor = action.Actor && (one.Intent = action.Intent || one.Kind = action.Kind) -> Some target | _ -> None)
        let last = match action.Kind with Attack(target, _) -> Some target | _ -> None
        let why = match action.Kind with Impossible reason -> Some reason | _ -> refusals |> List.tryPick (fun (who, reason) -> if who = action.Actor then Some reason else None)
        match last, asked, why with
        | None, None, _ | _, _, None -> None
        | _, _, Some reason when last.IsNone && not action.Kind.IsImpossible -> None
        | _, _, Some reason ->
            let target = last |> Option.orElse asked |> Option.bind world.Characters.TryFind
            let exits = world.Locations[world.PartyLocation].Exits |> List.map _.To
            let others = world.Characters.Values |> Seq.filter (fun one -> not (List.contains one.Id world.Party) && one.Life <> Dead) |> Seq.toList
            let block = target |> Option.bind _.StatBlock |> Option.defaultValue "none"
            let show (one: Character) =
                let place = if one.Location = world.PartyLocation then "here" elif List.contains one.Location exits then "next door" else "far"
                $"{one.Name} ({one.Attitude}, {place})"
            Some {| Run = turn.Run; Story = turn.Story; Page = turn.Page.Number; Actor = world.Characters[action.Actor].Name; Intent = action.Intent; Why = reason
                    Target = target |> Option.map show |> Option.defaultValue "-"; Party = target |> Option.exists (fun one -> List.contains one.Id world.Party)
                    Near = others |> List.filter (fun one -> one.Location = world.PartyLocation || List.contains one.Location exits) |> List.map show
                    Block = block; Asked = asked |> Option.bind world.Characters.TryFind |> Option.map _.Name |> Option.defaultValue "-"; Drawn = not (Combat.drawnIn 1UL turn.Page.Number turn.Earlier world (raw @ turn.Page.Actions)).IsEmpty
                    Heroes = world.Party |> List.map (fun id -> world.Characters[id].Name)
                    Earlier = turn.Earlier |> List.tryItem (turn.Earlier.Length - 2) |> Option.map _.Narration |> Option.defaultValue ""
                    Before = (List.last turn.Earlier).Narration; Input = turn.Page.Input; Told = turn.Page.Narration |})

let all = turns |> List.ofSeq
let found = all |> List.collect blows |> List.mapi (fun index one -> {| one with N = index + 1 |})
let made = all |> List.collect (fun turn -> turn.Page.Rolls |> List.filter (function Attacked _ -> true | _ -> false))
let kind (why: string) =
    if why.Contains "is not hostile" then "not hostile" elif why.Contains "here to attack" then "no X here to attack" elif why.EndsWith "is not here" then "not here"
    elif why.Contains "nobody here is its target" then "nobody is its target" elif why.Contains "companion" then "companion" else why
printfn $"{all.Length} pages, {found.Length} refused blows on {found |> List.distinctBy (fun one -> one.Run, one.Story, one.Page) |> List.length} pages"
for why, group in found |> List.groupBy (fun one -> kind one.Why) |> List.sortByDescending (snd >> List.length) do
    printfn $"  {group.Length}  {why}; #541's rule would act on {group |> List.filter _.Drawn |> List.length}"
File.WriteAllText(fsi.CommandLineArgs[1], Json.serialize found)
