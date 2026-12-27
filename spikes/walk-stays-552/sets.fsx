// The two sets of #552, from saved runs: tuning (from 20 December) and gate (earlier, unread). Prints counts only. No model.
//   dotnet fsi spikes/walk-stays-552/sets.fsx <tune or gate>
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
let argument index otherwise = fsi.CommandLineArgs |> Array.tryItem index |> Option.defaultValue otherwise
let isTune = argument 1 "tune" = "tune"
/// The whole name in any case, or one of its naming words as the name writes it.
let names (name: string) (line: string) =
    let bare = System.Text.RegularExpressions.Regex.Replace(name, @"^(the|an?)\s+", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
    Cues.hasWord (bare.ToLowerInvariant()) (line.ToLowerInvariant()) || PlayersView.named name line
let candidates (pages: Page list) (world: World) (line: string) =
    let players = PlayersView.world pages world
    let near (place: LocationId) = place <> world.PartyLocation && Road.isNear pages world place
    let places = players.Locations.Values |> Seq.filter (fun place -> names place.Name line) |> Seq.map (fun place -> place.Id, "")
    let people =
        players.Characters.Values
        |> Seq.filter (fun person -> not (List.contains person.Id world.Party) && person.Life.IsAlive && names person.Name line)
        |> Seq.map (fun person -> person.Location, person.Name)
    Seq.append places people |> Seq.filter (fst >> near) |> Seq.distinctBy fst |> List.ofSeq
let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> (Path.GetFileName folder >= "20261220") = isTune && Path.GetFileName folder < "20261227-1950")
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect (fun story -> let turns = Saved.turns story |> List.ofSeq in turns |> List.map (fun turn -> turn, turns |> List.map _.Page |> List.filter (fun page -> page.Number < turn.Page.Number)))
    |> Seq.distinctBy (fun (turn, _) -> turn.Page.Input, turn.Page.Narration)
    |> Seq.filter (fun (turn, _) -> turn.Page.Number > 0 && turn.Page.Round.IsNone && turn.Before.Combat.IsNone && not (System.String.IsNullOrWhiteSpace turn.Page.Input))
    |> List.ofSeq
let asked =
    turns
    |> List.filter (fun (turn, _) -> not (turn.Page.Events |> List.exists (fun event -> event.IsPartyMoved) && turn.After.Combat.IsNone))
    |> List.choose (fun (turn, pages) -> match candidates pages turn.Before turn.Page.Input with [] -> None | found -> Some(turn, found))
let items =
    asked
    |> List.filter (fun (turn, _) -> not (turn.Story.Contains "heldout"))
    |> List.groupBy (fun (turn, _) -> turn.Page.Input)
    |> List.collect (snd >> List.truncate 3)
    |> List.collect (fun (turn, found) ->
        let name (place: LocationId) = turn.Before.Locations[place].Name
        found
        |> List.map (fun (place, who) ->
            {| Party = World.heroes turn.Before |> List.map _.Name |> Names.joinAnd; Page = $"{turn.Run} {turn.Story} {turn.Page.Number}"; Here = name turn.Before.PartyLocation; Place = name place; Who = who; Input = turn.Page.Input; Beat = turn.Page.Beat |}))
    // Two places of one name cannot be told apart by anybody.
    |> List.filter (fun item -> item.Here <> item.Place)
    |> List.distinctBy (fun item -> item.Place, item.Beat)
    |> List.sortBy (fun item -> System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(item.Page + item.Place))))
    |> fun sorted -> (let named, people = sorted |> List.partition (fun item -> item.Who = "") in named @ (if isTune then List.truncate 70 people else people))
    |> List.mapi (fun index item -> {| item with Id = (if isTune then "t" else "g") + string (index + 1) |})
let file = if isTune then "tune" else "gate"
let options = System.Text.Json.JsonSerializerOptions(WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)
File.WriteAllText($"evals/arrivals/{file}.json", (System.Text.Json.JsonSerializer.Serialize(items, options)).Replace("\r\n", "\n") + "\n")
printfn "%s: %d items, %d lines, %d that name only a person" file items.Length (items |> List.distinctBy _.Input |> List.length) (items |> List.filter (fun item -> item.Who <> "") |> List.length)
