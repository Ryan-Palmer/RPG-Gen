// #529, the rule's marks 1 and 3: on every saved page, the party's blows with and without `Combat.atCalmed`. No model.
//   dotnet fsi spikes/striker-529/struck.fsx <out.json> [<first run stamp>]
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let from = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261211"

let pages =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.map (fun turn ->
        let actions = turn.Page.Actions
        let calmed = Encounter.calmed turn.Earlier
        let now = Combat.atCalmed 1UL turn.Page.Number turn.Earlier turn.Before actions
        let refusals = turn.Page.Rolls |> List.choose (function Refused(who, reason) when reason.Contains "is not hostile" -> Some(who, reason) | _ -> None)

        // What the rule is for, found without the rule: refused as "not hostile", at one that the budget made Indifferent.
        let due =
            actions
            |> List.filter (fun action ->
                match action.Kind with
                | Attack(target, _) ->
                    calmed.Contains target && List.contains action.Actor turn.Before.Party
                    && refusals |> List.exists (fun (who, reason) -> who = action.Actor && reason.Contains turn.Before.Characters[target].Name)
                | _ -> false)

        let changed = List.zip actions now |> List.filter (fun (was, is) -> was <> is)

        let rolled =
            if changed.IsEmpty then
                []
            else
                let foes = Combat.partyAttacks 1UL turn.Page.Number turn.Before now |> Combat.startingFoes turn.Before
                match Combat.playRoundWith None 1UL turn.Page.Number turn.Before foes [] (now |> List.filter (fun one -> List.contains one.Actor turn.Before.Party)) with
                | Some round -> round.Outcome.Rolls |> List.choose (function Attacked(who, target, _, _, _, _, _, _) -> Some(who, target) | _ -> None)
                | None -> []

        turn, due, changed, rolled)
    |> Seq.filter (fun (_, due, changed, _) -> not due.IsEmpty || not changed.IsEmpty)
    |> List.ofSeq

let blows =
    [ for turn, due, changed, rolled in pages do
          for was, is in changed do
              match was.Kind with
              | Attack(target, _) ->
                  {| Run = turn.Run; Story = turn.Story; Page = turn.Page.Number; Hero = turn.Before.Characters[was.Actor].Name
                     Foe = turn.Before.Characters[target].Name; Look = turn.Before.Characters[target].Description
                     Due = List.contains was due; Rolled = List.contains (was.Actor, target) rolled
                     Intent = was.Intent; Input = turn.Page.Input; Before = (List.last turn.Earlier).Narration
                     Here = World.present turn.Before |> List.filter (fun one -> one.Kind = NonPlayer) |> List.map _.Name |}
              | _ -> () ]

let missed = pages |> List.sumBy (fun (_, due, changed, _) -> due |> List.filter (fun one -> changed |> List.exists (fst >> (=) one) |> not) |> List.length)
let due = blows |> List.filter _.Due
printfn $"{pages.Length} pages with a blow due or changed"
printfn $"mark 1: {due.Length + missed} blows due, {missed} not changed, {due |> List.filter _.Rolled |> List.length} rolled"
printfn $"mark 3: {blows.Length} blows changed, {blows.Length - due.Length} of them not due"
for one in blows do printfn $"  {one.Run} {one.Story} p{one.Page} {one.Hero} at {one.Foe}; due {one.Due}, rolled {one.Rolled}"
File.WriteAllText(fsi.CommandLineArgs[1], Json.serialize blows)
