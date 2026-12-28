// #453: saved turns since 24 December whose words name a place that the map would offer a button for, and where the party went. No model.
//   dotnet fsi spikes/typed-journeys-453/named.fsx <absolute out.jsonl> [<stories folder>]
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out, play =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ out ] -> out, None
    | [ out; play ] -> out, Some play
    | _ -> failwith "usage"

/// What the map's button and "Go on" write themselves (web/src/main.ts).
let isPress (input: string) (name: string) =
    List.contains input [ $"We go to {name}."; $"We go back to {name}."; $"We go on to {name}." ]

let norm (text: string) = Regex.Replace(text.ToLowerInvariant().Replace("’", "'"), @"[^a-z0-9']+", " ").Trim()

/// How the words name the place: whole = its name without "the"; every = all its naming words; some = one of them.
let naming (input: string) (place: Location) =
    let line = $" {norm input} "
    let whole = Regex.Replace(norm place.Name, "^(the|a|an) ", "")
    let words = Cues.namingWords (place.Name.ToLowerInvariant())

    if line.Contains $" {whole} " then Some "whole"
    elif not words.IsEmpty && words |> List.forall (fun word -> line.Contains $" {word} ") then Some "every"
    elif Cues.namesSomeone place.Name (Id.location place.Id) input then Some "some"
    else None

let movedTo (page: Page) =
    page.Events |> List.choose (function PartyMoved(toward, _) -> Some toward | _ -> None) |> List.tryLast

let turns =
    match play with
    | Some folder ->
        Directory.GetDirectories folder
        |> Seq.collect (fun story ->
            match Store.load (Store.StoriesRoot folder) (Path.GetFileName story) with
            | Ok saved -> Saved.turns ("PLAY", { Scenario = Path.GetFileName story; Seed = 1; Pages = saved.Pages })
            | Error _ -> [])
    | None ->
        Saved.stories "I:/Repos/RPGGen/evals/runs"
        |> Seq.filter (fun (run, _) -> String.CompareOrdinal(run, "20261224") > 0)
        |> Seq.collect Saved.turns

let all =
    turns
    |> Seq.filter (fun turn ->
        let input = turn.Page.Input.Trim()
        input <> "" && not (input.StartsWith '/') && turn.Page.Round.IsNone && turn.Before.Combat.IsNone)
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> Seq.map (fun turn ->
        let world = turn.Before
        let here = world.PartyLocation
        let seen = PlayersView.seenOnMap turn.Earlier world
        let visited = turn.Earlier |> Seq.collect _.Events |> Evolve.visited
        // Only a place that a page has shown or named is on the players' map.
        let known = seen.World.Locations.Values |> Seq.toList
        let offered = known |> List.filter (fun place -> (Travel.maySetOut seen visited place.Id).IsOk)
        let input = turn.Page.Input

        let named places =
            places
            |> List.choose (fun (place: Location) ->
                naming input place
                |> Option.map (fun how ->
                    {| Id = Id.location place.Id
                       Name = place.Name
                       How = how
                       Visited = visited.Contains place.Id
                       IsJourney = (Road.alone turn.Earlier world place.Id).IsSome |}))

        // Once the page is written: the places it could offer, of those that the words name.
        let told = turn.Earlier @ [ turn.Page ]
        let seenAfter = PlayersView.seenOnMap told turn.After
        let visitedAfter = told |> Seq.collect _.Events |> Evolve.visited

        let shown =
            named (seenAfter.World.Locations.Values |> Seq.toList |> List.filter (fun place -> (Travel.maySetOut seenAfter visitedAfter place.Id).IsOk))

        let endsAt = turn.After.Locations[turn.After.PartyLocation].Name

        let standsIn (place: LocationId) =
            let name = turn.After.Locations[place].Name
            Slug.samePlace name endsAt || Slug.isInsideOf name endsAt || Slug.isEdgeOf name endsAt

        {| Run = turn.Run
           Story = turn.Story
           Page = turn.Page.Number
           Input = input
           IsPress = known |> List.exists (fun place -> isPress (input.Trim()) place.Name)
           Here = seen.World.Locations[here].Name
           NamesHere = (naming input seen.World.Locations[here])
           Offered = offered.Length
           Named = named offered
           Barred = named (known |> List.filter (fun place -> place.Id <> here && not (List.contains place offered)))
           Shown = shown
           // Of those, the place they stand in by another name, or a part of it; and the one they left on this page.
           StandsIn = shown |> List.filter (fun place -> standsIn (LocationId place.Id)) |> List.map _.Id
           GoesOn = turn.After.Going.IsSome
           FightAfter = turn.After.Combat.IsSome
           Moved = movedTo turn.Page |> Option.map Id.location
           Ends = Id.location turn.After.PartyLocation
           Before = (List.last turn.Earlier).Narration
           Beat = turn.Page.Beat
           Text = turn.Page.Narration |})
    |> Seq.toList

File.WriteAllLines(out, all |> List.map Json.serialize)
let count what test = printfn $"  {what}: {all |> List.filter test |> List.length} pages, {all |> List.filter test |> List.map _.Input |> List.distinct |> List.length} lines"
printfn $"{all |> List.map _.Run |> List.distinct |> List.length} runs, {all.Length} different turns outside a fight"
count "pressed" _.IsPress
count "the map offers at least one place" (fun turn -> turn.Offered > 0)
for how in [ "whole"; "every"; "some" ] do
    count $"typed, names an offered place ({how})" (fun turn -> not turn.IsPress && turn.Named |> List.exists (fun place -> place.How = how))
count "typed, names more than one offered place by its whole name" (fun turn -> not turn.IsPress && (turn.Named |> List.filter (fun place -> place.How = "whole")).Length > 1)
count "typed, names a known place with no button (whole)" (fun turn -> not turn.IsPress && turn.Barred |> List.exists (fun place -> place.How = "whole"))
