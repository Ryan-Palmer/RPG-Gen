// Three counts over saved pages. No model.   dotnet fsi spikes/hunt-1227b/joins2.fsx [from]
//  JOB: a job told while the party already knows of another and has not finished it.  PURSE: gold that a page gives to somebody outside the party, with no line that charges a hero (older logs hold copper, which reads as 0).
//  BEAT: a planned event reached on a page, whose person (named in its words) stands at another place than the party.
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261224"
let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq
let tell (name: string) (turn: Saved.Turn) (more: string) = printfn "%s %s %s p%d | %s | %s" name turn.Run turn.Story turn.Page.Number (turn.Page.Input[..min 140 (turn.Page.Input.Length-1)]) more
printfn "%d turn pages" turns.Length
for turn in turns do
    let party = World.heroes turn.Before |> List.map _.Id
    let events = Evolve.pageEvents turn.Page
    for event in events do
        match event with
        | JobTold key when turn.Before.Hooks |> Seq.exists (fun hook -> hook.Key <> key && hook.Place |> Option.exists _.Told) -> tell "JOB" turn (string key)
        | JobTold _ -> tell "job1" turn ""
        | GoldChanged(who, gold) when gold > 0 && not (List.contains who party) && not (events |> List.exists (function GoldChanged(hero, sum) -> sum <= 0 && List.contains hero party | _ -> false)) -> tell "PURSE" turn $"{Id.character who} {gold}"
        | BeatReached(key, _) ->
            let here = turn.After.PartyLocation
            for arc in turn.After.Arc |> Option.toList do
                for beat in arc.Beats |> List.filter (fun beat -> beat.Key = key) do
                    for person in turn.After.Characters.Values do
                        if person.Kind = NonPlayer && beat.What.Contains person.Name then
                            tell (if person.Location = here then "beat-here" else "BEAT") turn $"{person.Name} at {Id.location person.Location}, party at {Id.location here}: {beat.What}"
        | _ -> ()
