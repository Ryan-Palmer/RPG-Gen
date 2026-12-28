#load "../../spikes/story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
let runs = fsi.CommandLineArgs[1]
let like (x: string) (y: string) = let x, y = x.ToLowerInvariant(), y.ToLowerInvariant() in x.Contains y || y.Contains x
for line in File.ReadAllLines ".run/signs/named.tsv" do
    let row = line.Split '\t'
    let story = RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, row[1])) |> Result.defaultWith failwith |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = row[2])
    let turns = Saved.turns (row[1], story)
    let at = turns |> List.find (fun turn -> turn.Page.Number = int row[3])
    let world = at.Before
    let here = world.PartyLocation
    let person = world.Characters.Values |> Seq.tryFind (fun one -> like one.Name row[4] && not (List.contains one.Id world.Party))
    let near place = world.Locations[here].Exits |> List.exists (fun exit -> exit.To = place)
    let entry = world.Arc |> Option.bind (fun arc -> arc.Cast |> List.tryFind (fun one -> like one.Name row[4]))
    let beats = match world.Arc, entry with | Some arc, Some entry -> arc.Beats |> List.filter (fun beat -> beat.Reached.IsNone && beat.Lost.IsNone && List.contains entry.Key beat.Needs) | _ -> []
    let beatHere = match world.Arc with | Some arc -> beats |> List.exists (fun beat -> beat.Needs |> List.exists (fun key -> arc.Cast |> List.exists (fun one -> one.Key = key && match one.Bound with Some(Location place, _) -> place = here | _ -> false))) | None -> false
    let where = match person with | None -> "not in log" | Some one when one.Life = Dead -> "dead" | Some one when one.Location = here -> "here" | Some one when near one.Location -> "next door" | Some _ -> "farther"
    let later = turns |> List.filter (fun turn -> turn.Page.Number > at.Page.Number && turn.Page.Number <= at.Page.Number + 4)
    let met = later |> List.exists (fun turn -> turn.After.Characters.Values |> Seq.exists (fun one -> like one.Name row[4] && one.Location = turn.After.PartyLocation && not (List.contains one.Id turn.After.Party)))
    let kind = entry |> Option.map (fun one -> string one.Kind) |> Option.defaultValue "not of the plan"
    let said = match beats with [] -> "no event waits" | _ when beatHere -> "event waits HERE" | _ -> "event waits elsewhere"
    let shown = if later.IsEmpty then "last page" elif met then "met in 4" else "not met in 4"
    printfn $"""{row[0]}	{where}	{kind}	{said}	{shown}	{row[5]}/{row[6]}	{row[7]}	{row[9]}"""
