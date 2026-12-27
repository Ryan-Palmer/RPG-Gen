// #541, the second rule's three marks: on every saved page, the fight's start with and without `Combat.drawnIn`, against the blows that
// `blows.fsx` listed before the rule was written. No model.
//   dotnet fsi spikes/next-door-541/drawn.fsx <blows.json> [<first run stamp>]
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core

let from = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261201"

type Listed = { N: int; Run: string; Story: string; Page: int; Foe: string; Since: int; How: string }

let blows =
    use doc = JsonDocument.Parse(File.ReadAllText fsi.CommandLineArgs[1])
    [ for one in doc.RootElement.EnumerateArray() do
          let text (name: string) = one.GetProperty(name).GetString() |> string
          let number (name: string) = one.GetProperty(name).GetInt32()
          if one.GetProperty("Attack").GetBoolean() then
              { N = number "N"; Run = text "Run"; Story = text "Story"; Page = number "Page"; Foe = text "Foe"; Since = number "Since"; How = text "How" } ]

let made, other = blows |> List.partition _.How.StartsWith("made")
let first = made |> List.groupBy (fun one -> one.Run, one.Story, one.Foe, one.Since) |> List.map (snd >> List.minBy _.Page)
let later = made |> List.except first

type Drawn = { At: string * string * int; Foe: string; Began: bool; Rolled: bool; Told: string }

/// The page's fight start, and with the rule its foes brought in and the round played.
let play (turn: Saved.Turn) =
    let before, actions, number = turn.Before, turn.Page.Actions, turn.Page.Number
    let start world = if world.Combat.IsSome then [] else Combat.partyAttacks 1UL number world actions |> Combat.startingFoes world
    let drawn = Combat.drawnIn 1UL number turn.Earlier before actions
    let world = Evolve.fold before drawn
    let was, now = start before, start world

    let found =
        drawn
        |> List.choose (function
            | CharacterMoved(foe, _) ->
                let round = Combat.playRoundWith None 1UL number world now [] actions
                let has test = round |> Option.exists test
                Some
                    { At = (turn.Run, turn.Story, number)
                      Foe = before.Characters[foe].Name
                      Began = has (fun round -> round.Outcome.Events |> List.exists _.IsFightBegan)
                      Rolled = has (fun round -> round.Outcome.Rolls |> List.exists (function Attacked(who, target, _, _, _, _, _, _) -> List.contains who world.Party && target = foe | _ -> false))
                      Told = turn.Page.Input + turn.Page.Narration }
            | _ -> None)

    (was <> now || not drawn.IsEmpty), found

let played =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.map (fun turn ->
        match play turn with
        | true, found -> Some((turn.Run, turn.Story, turn.Page.Number), turn.Page.Input + turn.Page.Narration, found)
        | false, _ -> None)
    |> List.ofSeq

let results = played |> List.choose id

let found = results |> List.collect (fun (_, _, found) -> found)
let hit (one: Listed) = found |> List.tryFind (fun drawn -> drawn.At = (one.Run, one.Story, one.Page) && drawn.Foe = one.Foe)
let good = first |> List.filter (fun one -> hit one |> Option.exists (fun drawn -> drawn.Began && drawn.Rolled))
printfn $"{played.Length} pages"
printfn $"mark 1: {good.Length} of {first.Length} first blows come in, begin the fight and are rolled; missed {first |> List.except good |> List.map _.N}"
printfn $"mark 2: {other |> List.filter (hit >> Option.isSome) |> List.map _.N} of the {other.Length} other blows moved somebody"
printfn $"later blows at the same foes: {later |> List.filter (hit >> Option.isSome) |> List.length} of {later.Length} fire"
// A page saved in more than one run (a story played on) counts once, as in blows.fsx.
let known = made |> List.map (fun one -> one.Run, one.Story, one.Page) |> set
let texts = results |> List.filter (fun (at, _, _) -> known.Contains at) |> List.map (fun (_, told, _) -> told) |> set
let strange = results |> List.filter (fun (at, told, _) -> not (known.Contains at || texts.Contains told))
printfn $"mark 3: {results.Length} pages differ, {strange.Length} of them not listed"
for at, _, found in strange do printfn $"  %A{at} {found |> List.map _.Foe}"
