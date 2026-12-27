// #529: creatures that the storyteller made Hostile and that became Indifferent on the same page because the encounter budget (#134) refused
// them, and every act of a hero aimed at one while it stood so with the party, outside a fight. No model.
//   dotnet fsi spikes/striker-529/calmed.fsx <out.json> [<first run stamp>]
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let from = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261224"

/// Those the page calmed: refused as Hostile by the budget, then made Indifferent under the same name.
let calmedOn (page: Page) =
    let refused =
        page.FirstRejected
        |> Option.defaultValue []
        |> List.choose (fun no ->
            match no.Op with
            | CreateCharacter draft when draft.Attitude = Hostile && no.Errors |> List.exists _.Contains("encounter budget") -> Some draft.Name
            | _ -> None)
    page.Events |> List.choose (function CharacterCreated made when made.Attitude = Indifferent && List.contains made.Name refused -> Some made | _ -> None)

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

let made = turns |> List.collect (fun turn -> calmedOn turn.Page |> List.map (fun who -> turn, who))
let refusedAsked = turns |> List.sumBy (fun turn -> turn.Page.FirstRejected |> Option.defaultValue [] |> List.filter (fun no -> no.Op.IsCreateCharacter && no.Errors |> List.exists _.Contains("encounter budget")) |> List.length)

let acts =
    turns
    |> List.collect (fun turn ->
        let world = turn.Before
        // Nobody has changed its attitude since: it is still what the budget made it.
        let changed id = turn.Earlier |> List.exists (fun page -> Evolve.pageEvents page |> List.exists (function AttitudeChanged(who, _) -> who = id | _ -> false))
        let still = turn.Earlier |> List.collect calmedOn |> List.choose (fun made -> world.Characters.TryFind made.Id) |> List.filter (fun who -> who.Attitude = Indifferent && who.Life = Alive && who.Location = world.PartyLocation && not (changed who.Id))
        if world.Combat.IsSome || still.IsEmpty then [] else
        let raw = turn.Page.Interpreted |> Option.map _.Answer |> Option.defaultValue []
        turn.Page.Actions
        |> List.filter (fun action -> List.contains action.Actor world.Party)
        |> List.choose (fun action ->
            let aimed kind = match kind with Attack(target, _) -> Some("blow", target) | Contest(_, target, _) -> Some("contest", target) | Cast(_, targets) when not targets.IsEmpty && (harmfulCast kind).IsSome -> Some("spell", targets.Head) | _ -> None
            let first = raw |> List.tryPick (fun one -> if one.Actor = action.Actor && one.Intent = action.Intent then aimed one.Kind else None)
            let hits = turn.Page.Rolls |> List.tryPick (function Refused(who, reason) when who = action.Actor -> Some reason | Attacked(who, _, _, _, _, _, _, _) when who = action.Actor -> Some "ROLLED" | _ -> None) |> Option.defaultValue "-"
            match aimed action.Kind |> Option.orElse first with
            | Some(kind, target) when still |> List.exists (fun who -> who.Id = target) || action.Kind.IsImpossible ->
                Some {| Run = turn.Run; Story = turn.Story; Page = turn.Page.Number; Round = turn.Page.Round; Kind = kind; At = world.Characters.TryFind target |> Option.map _.Name; Calmed = still |> List.map _.Name; Came = hits; Input = turn.Page.Input; Before = (List.last turn.Earlier).Narration; Told = turn.Page.Narration |}
            | _ -> None))

let present = turns |> List.filter (fun turn -> turn.Before.Combat.IsNone && turn.Earlier |> List.collect calmedOn |> List.exists (fun made -> turn.Before.Characters.TryFind made.Id |> Option.exists (fun who -> who.Attitude = Indifferent && who.Life = Alive && who.Location = turn.Before.PartyLocation)))
printfn $"{turns.Length} pages; {refusedAsked} foes refused by the budget; {made.Length} made Indifferent instead, in {made |> List.distinctBy (fun (turn, _) -> turn.Run, turn.Story) |> List.length} stories; pages with one there outside a fight {present.Length}"
for block, group in made |> List.countBy (fun (_, who) -> who.StatBlock) do printfn $"  {block}: {group}"
printfn $"{acts.Length} acts"
for (kind, came), group in acts |> List.groupBy (fun one -> one.Kind, (if one.Came.Contains "not hostile" then "not hostile" elif one.Came.Contains "nobody here" then "nobody" else one.Came)) do printfn $"  {kind} / {came}: {group.Length}"
File.WriteAllText(fsi.CommandLineArgs[1], Json.serialize acts)
