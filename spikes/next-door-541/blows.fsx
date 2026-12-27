// #541: every refused act (a blow, a contest) that a hero aimed at a living foe one open way off, on an ordinary page: how the foe came
// to be there by the log, and the two pages before for the readers. No model.
//   dotnet fsi spikes/next-door-541/blows.fsx <out.json> [<first run stamp>]
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let out = fsi.CommandLineArgs[1]
let from = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261201"

type Blow =
    { N: int; Run: string; Story: string; Page: int; Foe: string; Attack: bool; Alone: bool; Hidden: bool; How: string; Since: int; ActedSince: bool
      At: string; Party: string; Earlier: string; Before: string; Input: string; Beat: string; Told: string }

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.map (fun story -> Saved.turns story |> List.ofSeq)
    |> List.ofSeq

let blowsOf (turns: Saved.Turn list) =
    turns
    |> List.collect (fun turn ->
        let world = turn.Before
        let refused = turn.Page.Rolls |> List.choose (function Refused(who, reason) when reason.EndsWith "not here" -> Some who | _ -> None)
        let exits = world.Locations[world.PartyLocation].Exits |> List.map _.To

        if turn.Page.Round.IsSome then [] else
        turn.Page.Actions
        |> List.filter (fun action -> List.contains action.Actor refused)
        |> List.choose (fun action ->
            match action.Kind with
            | Attack(target, _) -> Some(target, true)
            | Contest(_, target, _) -> Some(target, false)
            | _ -> None)
        |> List.distinctBy fst
        |> List.choose (fun (target, attack) -> world.Characters.TryFind target |> Option.map (fun foe -> foe, attack))
        |> List.filter (fun (foe, _) -> foe.Attitude = Hostile && foe.Life = Alive && List.contains foe.Location exits)
        |> List.map (fun (foe, attack) ->
            let past = turns |> List.filter (fun one -> one.Page.Number < turn.Page.Number)
            let made (one: Saved.Turn) = one.Page.Events |> List.exists (function CharacterCreated person -> person.Id = foe.Id | _ -> false)
            let foeMoved (one: Saved.Turn) = one.Page.Events |> List.exists (function CharacterMoved(who, _) -> who = foe.Id | _ -> false)
            let partyMoved (one: Saved.Turn) = one.Before.PartyLocation <> one.After.PartyLocation
            // The last page that changed how the two stand.
            let last = past |> List.tryFindBack (fun one -> made one || foeMoved one || partyMoved one)

            let how =
                match last with
                | None -> "the setup"
                | Some one when made one && partyMoved one -> "made as the party moved"
                | Some one when made one -> "made next door"
                | Some one when foeMoved one && partyMoved one -> "both moved"
                | Some one when foeMoved one -> "the foe was moved away"
                | Some _ -> "the party moved away"

            let since = last |> Option.map _.Page.Number |> Option.defaultValue 0
            let acted = past |> List.exists (fun one -> one.Page.Number > since && one.Page.Actions |> List.exists (fun action -> action.Actor = foe.Id))

            { N = 0; Run = turn.Run; Story = turn.Story; Page = turn.Page.Number; Foe = foe.Name; Attack = attack; Hidden = foe.Tags.Contains "hidden"
              Alone = world.Characters.Values |> Seq.exists (fun one -> one.Attitude = Hostile && one.Life = Alive && one.Location = world.PartyLocation) |> not
              How = how; Since = since; ActedSince = acted
              At = world.Locations[foe.Location].Name; Party = world.Locations[world.PartyLocation].Name
              Earlier = past |> List.tryItem (past.Length - 2) |> Option.map _.Page.Narration |> Option.defaultValue ""
              Before = past |> List.tryLast |> Option.map _.Page.Narration |> Option.defaultValue ""
              Input = turn.Page.Input; Beat = turn.Page.Beat; Told = turn.Page.Narration }))

let blows =
    stories |> List.collect blowsOf |> List.distinctBy (fun one -> one.Foe, one.Input, one.Before, one.Told) |> List.mapi (fun index one -> { one with N = index + 1 })

let count (kept: Blow list) = $"{kept.Length} acts in {kept |> List.distinctBy (fun one -> one.Run, one.Story) |> List.length} stories"
printfn $"all: {count blows}; no foe with the party: {count (blows |> List.filter _.Alone)}; since 24 December: {count (blows |> List.filter (fun one -> one.Run >= string 20261224))}"
for how, group in blows |> List.groupBy _.How do printfn $"  {how}: {count group}, blows {group |> List.filter _.Attack |> List.length}, the foe acted since {group |> List.filter _.ActedSince |> List.length}, hidden {group |> List.filter _.Hidden |> List.length}"
File.WriteAllText(out, Json.serialize blows)
