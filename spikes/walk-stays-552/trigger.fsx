// How often would the question be asked (#552)? Saved turn pages with no move, whose line names a place near by, or somebody who stands there. No model.
//   dotnet fsi spikes/walk-stays-552/trigger.fsx [from] [out.json]
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
let argument index otherwise = fsi.CommandLineArgs |> Array.tryItem index |> Option.defaultValue otherwise
let from = argument 1 "20261220"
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
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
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
printfn "%d turn pages, %d with no move that name a place near by or somebody there; two places or more on %d" turns.Length asked.Length (asked |> List.filter (snd >> List.length >> fun count -> count > 1) |> List.length)
for turn, found in asked do
    printfn "%s %s p%d | %s -> %s | %s" turn.Run turn.Story turn.Page.Number turn.Before.Locations[turn.Before.PartyLocation].Name (found |> List.map (fun (place, who) -> turn.Before.Locations[place].Name + (if who = "" then "" else $" ({who})")) |> String.concat "; ") turn.Page.Input
