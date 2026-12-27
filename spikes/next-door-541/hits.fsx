// #541: a blow is refused as "not here" while the only living foes stand one way off (the bug hunt's count). Of each such story:
// where the foe was made, how it came to be next door, and what the pages say. No model.
//   dotnet fsi spikes/next-door-541/hits.fsx <out.json> [<first run stamp>]
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let out = fsi.CommandLineArgs[1]
let from = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261201"

type Hit =
    { Run: string; Story: string; Page: int; Seen: bool; Foes: string list; Foe: string; How: string; Since: int; MadeOn: int; MadeAt: string; PartyThen: string
      Input: string; MadeBeat: string; MadeText: string; Before: string; Beat: string; Told: string; Refusals: string list; Ops: string; Struck: bool }

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])

let foesNear (world: World) =
    let foes = world.Characters.Values |> Seq.filter (fun person -> person.Attitude = Hostile && person.Life = Alive) |> List.ofSeq
    let ways = world.Locations[world.PartyLocation].Exits |> List.map _.To

    if foes |> List.exists (fun foe -> foe.Location = world.PartyLocation) then [] else foes |> List.filter (fun foe -> List.contains foe.Location ways)

let refusals (page: Page) =
    page.Rolls
    |> List.choose (function
        | Refused(_, reason) when reason.EndsWith "not here" || (reason.StartsWith "there is no" && reason.Contains "here to attack") -> Some reason
        | _ -> None)

let hitsOf (run, story) =
    let turns = Saved.turns (run, story) |> List.ofSeq

    turns
    |> List.choose (fun turn ->
        let foes = foesNear turn.Before
        let refused = refusals turn.Page

        if turn.Page.Round.IsSome || foes.IsEmpty || refused.IsEmpty then None
        else
            let struck = turn.Page.Actions |> List.exists (fun action -> foes |> List.exists (fun foe -> string action |> fun text -> text.Contains(foe.Id.ToString())))
            // The foe the page is about: made last among those near.
            let made (foe: Character) = turns |> List.tryFind (fun one -> one.Page.Events |> List.exists (function CharacterCreated person -> person.Id = foe.Id | _ -> false))
            let foe = foes |> List.maxBy (fun foe -> made foe |> Option.map _.Page.Number |> Option.defaultValue 0)
            // The last page on which foe and party were together, or none.
            let together = turns |> List.filter (fun one -> one.Page.Number < turn.Page.Number && one.After.Characters.TryFind foe.Id |> Option.exists (fun him -> him.Location = one.After.PartyLocation)) |> List.tryLast
            let madeOn = made foe
            let place (world: World) id = world.Locations[id].Name
            let how =
                match together, madeOn with
                | None, Some there when there.After.PartyLocation <> there.Before.PartyLocation -> "made as the party moved on"
                | None, Some _ -> "made next door"
                | None, None -> "there from the setup"
                | Some last, _ ->
                    let after = turns |> List.find (fun one -> one.Page.Number = last.Page.Number + 1)
                    if after.After.PartyLocation <> last.After.PartyLocation then "the party left it" else "it was moved away"

            Some
                { Run = run; Story = turn.Story; Page = turn.Page.Number; Seen = false; Foes = foes |> List.map _.Name; Foe = foe.Name; How = how
                  Since = together |> Option.map _.Page.Number |> Option.defaultValue 0
                  MadeOn = madeOn |> Option.map _.Page.Number |> Option.defaultValue 0
                  MadeAt = madeOn |> Option.map (fun one -> place one.After one.After.Characters[foe.Id].Location) |> Option.defaultValue ""
                  PartyThen = madeOn |> Option.map (fun one -> place one.After one.After.PartyLocation) |> Option.defaultValue ""
                  Input = turn.Page.Input
                  MadeBeat = madeOn |> Option.map _.Page.Beat |> Option.defaultValue ""
                  MadeText = madeOn |> Option.map _.Page.Narration |> Option.defaultValue ""
                  Before = turns |> List.tryFind (fun one -> one.Page.Number = turn.Page.Number - 1) |> Option.map _.Page.Narration |> Option.defaultValue ""
                  Beat = turn.Page.Beat; Told = turn.Page.Narration; Refusals = refused; Ops = turn.Page.Requested |> List.map string |> String.concat "\n"; Struck = struck })

let hits =
    stories
    |> Seq.collect hitsOf
    |> Seq.distinctBy (fun hit -> hit.Page, hit.Input, hit.Told)
    |> List.ofSeq

printfn $"{hits.Length} pages in {hits |> List.distinctBy (fun hit -> hit.Run, hit.Story) |> List.length} stories"
for how, group in hits |> List.countBy _.How do printfn $"  {how}: {group}"
File.WriteAllText(out, Json.serialize hits)
