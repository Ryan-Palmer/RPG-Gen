// The pages of the second try of #552 (the field): saved turns that can be played again, by kind. No model.
//   dotnet fsi spikes/walk-stays-552/pages.fsx            counts only
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
let private bare (name: string) = System.Text.RegularExpressions.Regex.Replace(name.ToLowerInvariant(), @"^(the|an?)\s+", "")
let names (name: string) (line: string) = Cues.hasWord (bare name) (line.ToLowerInvariant()) || PlayersView.named name line
let d20s (page: Page) =
    page.Rolls |> List.collect (function Checked(_, _, _, roll, _) -> roll.Faces | Contested(_, roll, _, opposing, _) -> roll.Faces @ opposing.Faces | Attacked(_, _, _, roll, _, _, _, _) -> roll.Faces | _ -> [])
let replays (before: World) (page: Page) =
    try (Mechanics.run (Rng.fixedRolls (d20s page)) before page.Actions).Rolls = page.Rolls with _ -> false
let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261220" && Path.GetFileName folder < "20261228" && not ((Path.GetFileName folder).Contains "395"))
    |> Seq.sort
    |> Seq.collect (fun folder -> match RPGGen.Eval.StoryJudge.readStories folder with Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story) | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Number > 0 && turn.Page.Round.IsNone && turn.Before.Combat.IsNone && not (System.String.IsNullOrWhiteSpace turn.Page.Input) && not (turn.Story.Contains "heldout") && not turn.Page.Actions.IsEmpty)
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat)
    |> List.ofSeq
let near (turn: Saved.Turn) =
    let players = PlayersView.world turn.Earlier turn.Before
    let places = players.Locations.Values |> Seq.filter (fun place -> names place.Name turn.Page.Input) |> Seq.map _.Id
    let people = players.Characters.Values |> Seq.filter (fun person -> not (List.contains person.Id turn.Before.Party) && person.Life.IsAlive && names person.Name turn.Page.Input) |> Seq.map _.Location
    Seq.append places people |> Seq.distinct |> Seq.filter (fun place -> place <> turn.Before.PartyLocation && Road.isNear turn.Earlier turn.Before place) |> List.ofSeq
let moved (turn: Saved.Turn) = turn.Page.Events |> List.exists _.IsPartyMoved
