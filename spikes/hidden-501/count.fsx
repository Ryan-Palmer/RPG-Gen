/// #501 offline (no model): where the party looks, whether the place was there before the party came, and what a won look
/// made. Usage, after `dotnet build src/RPGGen.Eval`: dotnet fsi spikes/hidden-501/count.fsx <runs folder> <regex of run names>
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let isLook =
    function
    | Checked(_, SkillCheck(Perception | Investigation), _, _, won) -> Some won
    | _ -> None

let turns =
    Directory.GetDirectories fsi.CommandLineArgs[1]
    |> Array.sort
    |> Seq.filter (fun folder -> Regex.IsMatch(Path.GetFileName folder, fsi.CommandLineArgs[2]))
    |> Seq.collect (fun folder ->
        match StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.map Saved.turns
    |> Seq.filter (fun story -> story.Length >= 6)
    |> List.ofSeq
    // A story replayed in another run has the same first page.
    |> List.distinctBy (fun story -> story.Head.Earlier.Head.Narration, story.Head.Page.Narration)

let share part whole = $"{part} of {whole} ({100.0 * float part / float (max 1 whole):F0}%%)"

let flat = turns |> List.concat |> List.filter _.Before.Combat.IsNone
let looks = flat |> List.filter (_.Page.Rolls >> List.exists (isLook >> Option.isSome))
let won (turn: Saved.Turn) = turn.Page.Rolls |> List.exists (isLook >> (=) (Some true))

let madePlaces (turn: Saved.Turn) =
    turn.Page.Events |> List.choose (function LocationCreated place -> Some place.Id | _ -> None)

let madeThings (turn: Saved.Turn) =
    turn.Page.Events |> List.choose (function ItemCreated item -> Some item.Id | _ -> None)

printfn $"stories {turns.Length}, turn pages out of a fight {flat.Length}, pages with a look rolled {share looks.Length flat.Length}"
printfn $"looks won {share (looks |> List.filter won |> List.length) looks.Length}"

let start = turns |> List.map (fun story -> story.Head.Story + story.Head.Run, story.Head.Before.PartyLocation) |> Map.ofList
let atStart = looks |> List.filter (fun turn -> start[turn.Story + turn.Run] = turn.Before.PartyLocation)
printfn $"looks at the start place {share atStart.Length looks.Length}"

// Arrivals: was the place made on an earlier page than the one that moved the party there?
let arrivals =
    [ for story in turns do
          for turn in story do
              let from, into = turn.Before.PartyLocation, turn.After.PartyLocation
              let seen = turn.Earlier |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.map _.PartyLocation
              if from <> into && not (List.contains into seen) then turn, into ]

let ahead = arrivals |> List.filter (fun (turn, into) -> turn.Before.Locations.ContainsKey into)
printfn $"first arrivals {arrivals.Length}; the place existed before that page {share ahead.Length arrivals.Length}"

// The first look at each place, counted from the page the party arrived.
let firstLooks =
    [ for story in turns do
          for place, there in story |> List.filter _.Before.Combat.IsNone |> List.groupBy _.Before.PartyLocation do
              match there |> List.tryFindIndex (_.Page.Rolls >> List.exists (isLook >> Option.isSome)) with
              | Some index -> index, (there |> List.filter (_.Page.Rolls >> List.exists (isLook >> Option.isSome)) |> List.length)
              | None -> () ]

printfn $"places looked at {firstLooks.Length}; looked at again {share (firstLooks |> List.filter (snd >> (<) 1) |> List.length) firstLooks.Length}"
for wait in 0..2 do
    printfn $"  first look {wait} pages after arriving: {firstLooks |> List.filter (fst >> (=) wait) |> List.length}"

let wonLooks = looks |> List.filter won
printfn $"won looks that made a thing {share (wonLooks |> List.filter (madeThings >> List.isEmpty >> not) |> List.length) wonLooks.Length}"
printfn $"won looks that made a place {share (wonLooks |> List.filter (madePlaces >> List.isEmpty >> not) |> List.length) wonLooks.Length}"

let holds (turn: Saved.Turn) =
    let things = World.itemsAt turn.Before.PartyLocation turn.Before
    let clues = Notebook.cluesOnOffer turn.Before turn.Page.Number
    not things.IsEmpty, not clues.IsEmpty

printfn $"looks with a thing lying there before {share (looks |> List.filter (holds >> fst) |> List.length) looks.Length}; a clue on offer {share (looks |> List.filter (holds >> snd) |> List.length) looks.Length}; neither {share (looks |> List.filter (holds >> (=) (false, false)) |> List.length) looks.Length}"

let places = [ for story in turns do (List.last story).After.Locations.Count, (story |> List.map _.After.PartyLocation |> List.distinct |> List.length) ]
printfn $"places a story, mean {places |> List.averageBy (fst >> float):F1}; been to {places |> List.averageBy (snd >> float):F1}"

// Lines to read: a random sample of looks, spread over stories.
if fsi.CommandLineArgs.Length > 3 then
    let rng = System.Random 501
    looks
    |> List.groupBy _.Story
    |> List.map (snd >> fun list -> list[rng.Next list.Length])
    |> List.sortBy (fun _ -> rng.Next())
    |> List.truncate (int fsi.CommandLineArgs[3])
    |> List.iter (fun turn ->
        let place = turn.Before.Locations[turn.Before.PartyLocation]
        printfn $"{(if won turn then 'W' else 'L')} | {place.Name} | {turn.Page.Input}")

// Of the look pages with a clue on offer: does one lie here (the place, or a thing here), or is it with somebody or anywhere?
let liesHere (turn: Saved.Turn) =
    Notebook.cluesOnOffer turn.Before turn.Page.Number
    |> List.exists (fun (_, clue) -> clue.Site.IsAtPlace || clue.Site.IsOnThing)

let foundOne (turn: Saved.Turn) =
    turn.After.Notebook.Secrets |> List.collect _.Clues |> List.exists (fun clue -> clue.FoundOn = Some turn.Page.Number)

for name, some in [ "all looks", looks; "won looks", wonLooks ] do
    let offered = some |> List.filter (holds >> snd)
    let here, elsewhere = offered |> List.partition liesHere
    let found = List.filter foundOne >> List.length
    printfn $"{name} with a clue on offer {offered.Length}: one lies here {share here.Length offered.Length}, found {found here}; none lies here {elsewhere.Length}, found {found elsewhere}"
