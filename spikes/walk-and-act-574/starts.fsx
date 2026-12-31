/// #574: saved pages to play fresh lines from: a place with two or more known places near by, nothing against leaving, each from
/// another story. No model. Writes starts.tsv (id, run, story, page) and a packet for the author of the lines (keep it in .run).
///   dotnet fsi spikes/walk-and-act-574/starts.fsx <runs folder> <starts.tsv> <packet.md>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs, table, packet = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let sets = [ "bell"; "compass"; "greyhollow" ]

let near (turn: Saved.Turn) =
    let world = turn.Before
    let seen = PlayersView.seenOnMap turn.Earlier world
    world.Locations.Values
    |> Seq.filter (fun place ->
        place.Id <> world.PartyLocation && not (seen.Unknown.Contains place.Id) && Road.isNear turn.Earlier world place.Id
        && (Pipeline.journeyOf turn.Earlier { Input = ""; Answering = false; Invites = None; Toward = Some place.Id } |> Result.isOk))
    |> List.ofSeq

let isFree (turn: Saved.Turn) =
    let world = turn.Before
    world.Combat.IsNone && (Road.enemiesAt world world.PartyLocation).IsEmpty && not (Dangers.holds turn.Earlier world)
    && (Road.captors turn.Earlier).IsEmpty && world.Party |> List.forall (fun who -> Sheet.canAct world.Characters[who])

let random = Random 5740
let chosen =
    Directory.GetDirectories(runs, "20261229*") |> Seq.map Path.GetFileName |> Seq.sort
    |> Seq.collect (fun run -> RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, run)) |> Result.defaultValue [] |> List.map (fun story -> run, story))
    |> Seq.filter (fun (_, story) -> sets |> List.exists story.Scenario.StartsWith && story.Pages.Length >= 10)
    |> Seq.choose (fun found ->
        Saved.turns found
        |> List.filter (fun turn -> turn.Page.Number >= 4 && isFree turn && (near turn).Length >= 2)
        |> function [] -> None | turns -> Some turns[random.Next turns.Length])
    |> List.ofSeq
    |> List.distinctBy (fun turn -> (List.last turn.Earlier).Narration)
    |> List.groupBy (fun turn -> sets |> List.find turn.Story.StartsWith)
    |> List.collect (fun (_, turns) -> turns |> List.sortBy (fun _ -> random.Next()) |> List.truncate 4)

File.WriteAllLines(table, chosen |> List.mapi (fun index turn -> $"S{index + 1:D2}\t{turn.Run}\t{turn.Story}\t{turn.Page.Number}"))
File.WriteAllLines(packet, [
    for index, turn in List.indexed chosen do
        let world = PlayersView.world turn.Earlier turn.Before
        let people place = world.Characters.Values |> Seq.filter (fun who -> who.Location = place && who.Life <> Dead && not (List.contains who.Id world.Party)) |> Seq.map _.Name |> String.concat ", "
        let last = (List.last turn.Earlier).Narration.Trim()
        $"## S{index + 1:D2}"
        "Heroes: " + (world.Party |> List.map (fun who -> $"{world.Characters[who].Name} ({world.Characters[who].Concept})") |> String.concat "; ")
        $"They are at: {World.placeName world world.PartyLocation}. People here: {people world.PartyLocation}"
        "Known places near by: " + (near turn |> List.map (fun place -> $"{place.Name} (there: {people place.Id})") |> String.concat "; ")
        $"The page before ends: …{last.Substring(max 0 (last.Length - 700))}\n" ])
printfn $"{chosen.Length} starts"
