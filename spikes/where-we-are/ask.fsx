/// #502: the question alone, on every different saved line on which `Sought.find` speaks. NEEDS THE GPU: only through .run/gpu.sh
///   dotnet fsi spikes/where-we-are/ask.fsx <runs> <out.tsv>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

let cases =
    [ for turn in Saved.stories runs |> Seq.collect Saved.turns do
          if turn.Before.Combat.IsNone then
              let players = Sought.known turn.Earlier turn.Before
              match Sought.find turn.Earlier players turn.Page.Input with
              | Some name -> turn, players, name
              | None -> () ]
    |> List.distinctBy (fun (turn, _, _) -> turn.Page.Input)

/// The scenes of `scenes-502-ask.tsv`, with their group before the answer.
let scenes =
    File.ReadAllLines (if fsi.CommandLineArgs.Length > 3 then fsi.CommandLineArgs[3] else "spikes/where-we-are/scenes-502-ask.tsv")
    |> Array.map (_.Split('\t'))
    |> List.ofArray
    |> List.choose (fun cells ->
        let turn =
            StoryJudge.readStories (Path.Combine(runs, cells[3]))
            |> Result.defaultWith failwith
            |> List.collect (fun story -> Saved.turns (cells[3], story))
            |> List.find (fun turn -> turn.Story = cells[4] && turn.Page.Number = int cells[5])
        let players = Sought.known turn.Earlier turn.Before
        Sought.find turn.Earlier players cells[6] |> Option.map (fun name -> cells[0], cells[6], turn, players, name))

if fsi.CommandLineArgs.Length > 4 then
    printfn $"{cases.Length} saved, {scenes.Length} scenes: no question asked"
    exit 0

// Does the question name a place that the players do not know?
for id, line, turn, players, name in scenes do
    let hidden = (PlayersView.seenOnMap turn.Earlier turn.Before).Unknown
    let page = turn.Earlier |> List.last |> _.Narration
    let words = SoughtPrompts.question players page (Sought.toldBefore turn.Earlier name) line name Sought.words
    for place in hidden |> Seq.choose turn.Before.Locations.TryFind do
        if not (Sought.isUndiscovered turn.Earlier turn.Before name) && (words.Contains place.Name || words.Contains place.Description) then
            printfn $"GIVEN AWAY {id}: {place.Name}"

for id, line, turn, players, name in [ for turn, players, name in cases -> "saved", turn.Page.Input, turn, players, name ] @ scenes do
    let sought, _ = (SoughtStep.judge engine turn.Earlier turn.Before line CancellationToken.None).Result
    let said =
        match sought with
        | None -> "SAME\t-\t-"
        | Some(Sought.MayBeNear _) -> "NEW\t-\t-"
        | Some(Sought.NotHere _) -> "NO\t-\t-"
        | Some(Sought.KnownAs(_, place)) ->
            // #589: which place, and whether the rules for its name let them walk there.
            let walk = PartyMove.walkFor turn.Earlier turn.Before (Sought.inItsName turn.Before line name place)
            let held = if walk = Some place then "walks" else "held"
            $"SAME\t{World.placeName players place}\t{held}"
    File.AppendAllText(out, $"{id}\t{said}\t{name}\t{World.placeName players players.PartyLocation}\t{line}\n")
printfn $"{cases.Length + scenes.Length} asked"
