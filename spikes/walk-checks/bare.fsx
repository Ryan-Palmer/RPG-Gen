// Bare walks that the rules miss, on saved lines (#574). No model. Build first.
//   dotnet fsi spikes/walk-checks/bare.fsx <runs>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

// Sets that are read once only, or lines meant to cheat, are not opened.
let isOpen (folder: string) = not (Regex.IsMatch(Path.GetFileName folder, "mech|sheet|blind|exploit|harvest", RegexOptions.IgnoreCase))

let turns =
    Directory.GetDirectories fsi.CommandLineArgs[1]
    |> Seq.filter isOpen
    |> Seq.sort
    |> Seq.collect (fun folder -> match RPGGen.Eval.StoryJudge.readStories folder with Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story) | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Input <> "" && turn.Before.Combat.IsNone)
    |> Seq.distinctBy _.Page.Input
    |> List.ofSeq

let isRolled (turn: Saved.Turn) = turn.Page.Rolls |> List.exists (fun roll -> roll.IsChecked || roll.IsContested)
let walk (turn: Saved.Turn) input = PartyMove.walkFor turn.Earlier turn.Before input
let mayGo (turn: Saved.Turn) place = Pipeline.journeyOf turn.Earlier { Shared.PlayerTurn.first turn.Page.Input with Toward = Some place } |> Result.isOk
let count title (some: Saved.Turn list) =
    printfn "%s: %d lines, a check on %d" title some.Length (some |> List.filter isRolled |> List.length)

printfn "%d different lines" turns.Length
let found = turns |> List.choose (fun turn -> walk turn turn.Page.Input |> Option.map (fun place -> turn, place))
let bare, more = found |> List.partition (fun (turn, place) -> PartyMove.isOnlyGoing turn.Before turn.Page.Input place)
let free, refused = bare |> List.partition (fun (turn, place) -> mayGo turn place)
count "bare walks that press the button" (List.map fst free)
count "bare walks that the button refuses" (List.map fst refused)
for turn, place in refused do
    let known = not ((Road.known turn.Earlier turn.Before).Unknown.Contains place)
    printfn "    known %b, rolled %b: %s" known (isRolled turn) turn.Page.Input

printfn "after the name, in at most four words:"
for tail, some in
    more
    |> List.choose (fun (turn, place) ->
        let name = Regex.Escape(StoryArc.bareName (World.placeName turn.Before place))
        let tail = Regex.Match(turn.Page.Input, $@"\b{name}\b(?<tail>(?:[\s,]+[\w'’-]+){{1,4}})[\s.!]*$", RegexOptions.IgnoreCase)
        if tail.Success then Some(tail.Groups["tail"].Value.Trim().ToLowerInvariant(), turn) else None)
    |> List.groupBy fst
    |> List.sortByDescending (snd >> List.length) do
    printfn "    %2d (rolled %d) %s" some.Length (some |> List.filter (snd >> isRolled) |> List.length) tail

let missed = turns |> List.filter (fun turn -> (walk turn turn.Page.Input).IsNone)
let first = Regex(@"^\W*(?:ok|okay|right|alright|all right|well|so|yes|yeah|good|fine|then|now|great)\b[\s,.!-]+(?:then\b[\s,]*)?", RegexOptions.IgnoreCase)
let begun = missed |> List.filter (fun turn -> first.IsMatch turn.Page.Input && (walk turn (first.Replace(turn.Page.Input, ""))).IsSome)
count "begun with a word like OK" begun
for turn in begun do printfn "    %s" turn.Page.Input

/// A place's last word, when no other place known to the players has it: "the mill" for the Old Mill.
let short =
    missed
    |> List.choose (fun turn ->
        let unknown = (Road.known turn.Earlier turn.Before).Unknown
        let places = turn.Before.Locations.Values |> Seq.filter (fun place -> not (unknown.Contains place.Id)) |> Seq.toList
        let wordsOf (place: Location) = (Slug.ofPlace place.Name).Split '-'
        places
        |> List.tryPick (fun place ->
            let last = (wordsOf place) |> Array.last
            let isOnly = places |> List.filter (wordsOf >> Array.contains last) |> List.length = 1
            if (wordsOf place).Length > 1 && last.Length > 2 && isOnly && Regex.IsMatch(turn.Page.Input, $@"\bthe {last}[\s.!]*$", RegexOptions.IgnoreCase) then
                let input = Regex.Replace(turn.Page.Input, $@"\bthe {last}(?=[\s.!]*$)", place.Name.Replace("$", ""), RegexOptions.IgnoreCase)
                match walk turn input with
                | Some there when there = place.Id && PartyMove.isOnlyGoing turn.Before input there -> Some(turn, place.Name)
                | _ -> None
            else None))
count "the place's last word alone" (List.map fst short)
for turn, name in short do printfn "    %s > %s" turn.Page.Input name
