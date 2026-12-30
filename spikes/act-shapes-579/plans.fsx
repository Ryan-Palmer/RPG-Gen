// Plans of whole stories, written by one build from spines that all builds share (#579, #580): docs/design/act-shapes.md.
// Run a copy that lies beside a refs.fsx of the build to try (arm.sh makes both).
//   plans.fsx spines tune|gate <spines.jsonl>             Gemma, through gpu.sh: the first call of a plan, once for each world
//   plans.fsx write <spines.jsonl> <arm> <out.jsonl>      Gemma, through gpu.sh: the events of all three acts
//   plans.fsx count <out.jsonl>                           no model: is all of it written, and how alike are the plans
//   plans.fsx sheets <head> <count> <both> <folder>       no model: the blind sheets, and key.txt, which no reader sees
#load "refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

let sets =
    Map
        [ "tune", [ "berry-bogs-of-the-one-sluice"; "charcoal-forest"; "bell" ]
          "gate",
          [ "ladder-town-in-the-quarry"
            "ship-breakers-port"
            "raft-town-on-the-kelp"
            "cider-valley-cellars"
            "city-on-the-bridge"
            "cheese-caves-and-herd-lift"
            "college-warm-tunnels"
            "slate-mountain-cartway"
            "hanging-houses-cave"
            "valley-of-the-long-bones"
            "compass"
            "greyhollow" ] ]

type Spine = { World: string; Events: Event list }

type ActWritten =
    { Act: int
      Question: string
      Smaller: string list
      Turn: string
      /// Drafts asked for, and what the checks found.
      Notes: string list
      Problems: string list }

type Written = { World: string; Arm: string; Aim: string; Ending: string; Acts: ActWritten list }

let none = CancellationToken.None
let orFail result = result |> Result.defaultWith (fun error -> failwith $"%A{error}")
let args = fsi.CommandLineArgs

let read<'T> path =
    File.ReadAllLines path |> Array.filter ((<>) "") |> Array.map (Json.deserialize<'T> >> orFail) |> List.ofArray

let empty =
    """{"Number":0,"Input":"","Actions":[],"Rolls":[],"Requested":[],"Rejected":[],"Repaired":false,"Beat":"","Events":[],"Narration":"","Summary":"","Timings":{}}"""
    |> Json.deserialize<Page>
    |> orFail

let blank number : Page = { empty with Number = number }
let engine = lazy (Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults)

/// As a new story begins, each world with a trouble of its own.
let setup index id =
    let spec = Samples.openings |> Map.tryFind id |> Option.defaultWith (fun () -> Lands.openings[id])
    let events = Setup.opening spec |> orFail
    let trouble, _ = Sequel.pickTrouble (uint64 index + 579UL) []
    events @ NextLand.first spec events @ [ TroublePicked(trouble, []) ]

let spine index id =
    // The act's own calls fail at once, so the whole spine is kept, with nobody in it dropped as unused.
    let writer =
        { ArcStep.writer engine.Value with
            Detail = fun _ _ _ -> Task.FromResult(Error "not now")
            Act = fun _ _ _ _ -> Task.FromResult(Error "not now") }

    let events = setup index id
    let world = Evolve.fold Evolve.empty events
    let drafted, _ = (ArcStep.draft writer world [] world.PartyLocation 0 none).Result |> orFail
    { World = id; Events = events @ drafted }

let write arm (spine: Spine) =
    let notes = Collections.Concurrent.ConcurrentQueue<string>()
    let real = ArcStep.writer engine.Value

    let writer =
        { real with
            Noted = notes.Enqueue
            Detail = fun count prompt ct -> notes.Enqueue "draft"; real.Detail count prompt ct
            Act = fun count places prompt ct -> notes.Enqueue "draft"; real.Act count places prompt ct }

    let taken () =
        let all = notes.ToArray() |> List.ofArray
        notes.Clear()
        all

    let told number (world: World) problems =
        let arc = world.Arc.Value
        let turns, smaller = StoryArc.beatsOf number arc |> List.partition _.Turn

        { Act = number
          Question = (StoryArc.tryAct number arc).Value.Question
          Smaller = smaller |> List.map _.What
          Turn = turns |> List.tryLast |> Option.map _.What |> Option.defaultValue ""
          Notes = taken ()
          Problems = problems }

    let bare = { blank 0 with Events = spine.Events }

    let detailed, problems =
        match (ArcStep.detailAct writer (Evolve.ofPages [ bare ]) [ bare ] 1 0 none).Result with
        | Ok(detailed, problems) -> [ detailed ], problems
        | Error error -> [], [ error ]

    let there = Evolve.fold Evolve.empty (spine.Events @ detailed)
    let people = ArcStep.openingPeople there

    let opening =
        { blank 0 with
            Events = spine.Events @ detailed @ people
            Arced = Some(ArcStep.siteRoutes (Evolve.fold there people) 0)
            Summary = there.Arc.Value.Opening.Situation }

    let calls: ArcStep.Calls =
        { Ask = fun _ _ _ -> Task.FromResult false
          Sure = fun _ _ _ -> Task.FromResult false
          Writer = writer }

    let first = told 1 there problems

    // The act before is taken as happened as it was planned: a page for each event, the turning point last.
    let next (pages: Page list, acts: ActWritten list) number =
        let events =
            StoryArc.beatsOf (number - 1) (Evolve.ofPages pages).Arc.Value
            |> List.filter StoryArc.waiting
            |> List.sortBy _.Turn

        let from = (List.last pages).Number + 1

        let pages =
            pages
            @ (events
               |> List.mapi (fun index beat ->
                   { blank (from + index) with
                       Summary = beat.What
                       Events =
                           [ BeatReached(beat.Key, from + index)
                             if index = events.Length - 1 then
                                 ActEnded(number - 1, from + index)
                                 ActBegan(number, from + index) ] }))

        let made, problems = (ArcStep.before calls pages none).Result
        let last = List.last pages
        let pages = List.take (pages.Length - 1) pages @ [ { last with Arced = Some made } ]
        pages, acts @ [ told number (Evolve.ofPages pages) problems ]

    let _, acts = List.fold next ([ opening ], [ first ]) [ 2; 3 ]
    let arc = there.Arc.Value
    { World = spine.World; Arm = arm; Aim = arc.Throughline; Ending = arc.Ending; Acts = acts }

/// The words of an event that are no name and no small word, by their first six letters.
let words (what: string) =
    Regex.Matches(what, @"(?<![A-Za-z'])[a-z]{4,}")
    |> Seq.map _.Value
    |> Seq.filter (fun word -> not (List.contains word [ "that"; "with"; "from"; "into"; "their"; "they"; "have"; "been"; "them"; "this"; "while"; "which"; "what"; "when"; "where"; "until"; "there" ]))
    |> Seq.map (fun word -> word.Substring(0, min 6 word.Length))
    |> Set.ofSeq

let likeness left right =
    if Set.isEmpty left && Set.isEmpty right then 0.0
    else float (Set.intersect left right).Count / float (Set.union left right).Count

/// Counted in what is written, never named in a request.
let devices =
    [ "pressure of time", @"\b(hours?|midnight|deadline|countdown|before (dawn|sunset|nightfall)|running out|seconds)\b"
      "flight or chase", @"\b(chas\w+|pursu\w+|flee\w*|fled|escap\w+)\b"
      "ground or roof gives way", @"\b(collaps\w+|crumbl\w+|cav(es|ing) in|gives way|cracks?|splits?)\b"
      "rite", @"\b(ritual|rite|ceremony|altar|chant\w*)\b"
      "somebody unmasked", @"\b(betray\w*|traitor|reveal\w*|unmask\w*|confess\w*)\b"
      "messenger or letter", @"\b(messenger|courier|letter|ledger|note)\b" ]

match args[1] with
| "spines" ->
    for index, id in List.indexed sets[args[2]] do
        File.AppendAllText(args[3], Json.serialize (spine index id) + "\n")
        printfn $"{id}"
| "write" ->
    let had = if File.Exists args[4] then read<Written> args[4] |> List.map _.World else []

    for spine in read<Spine> args[2] |> List.filter (fun spine -> not (List.contains spine.World had)) do
        let written = write args[3] spine
        File.AppendAllText(args[4], Json.serialize written + "\n")
        let sizes = written.Acts |> List.map (fun act -> string act.Smaller.Length + (if act.Turn = "" then " and no turn" else "+1"))
        let sizes = String.Join(" ", sizes)
        printfn $"{written.World}: {sizes}"
| "count" ->
    let all = read<Written> args[2]

    for number in 1..3 do
        let acts = all |> List.map (fun story -> story.Acts |> List.find (fun act -> act.Act = number))
        let notes word = acts |> List.sumBy (fun act -> act.Notes |> List.filter (fun note -> note.StartsWith(word: string)) |> List.length)
        // Two events of each act, so that a longer act is not more alike by its length; then the turning points.
        let two = acts |> List.map (fun act -> act.Smaller |> List.truncate 2 |> List.map words |> Set.unionMany)
        let turns = acts |> List.map (_.Turn >> words)

        let pairs (sets: Set<string> list) =
            [ for left in 0 .. sets.Length - 2 do
                  for right in left + 1 .. sets.Length - 1 do likeness sets[left] sets[right] ]

        // Events of one act that say the same thing again.
        let within =
            acts |> List.collect (fun act -> pairs (act.Smaller |> List.map words))

        let mean values = if List.isEmpty values then 0.0 else List.average values

        printfn $"""act {number}: written {acts |> List.filter (fun act -> act.Turn <> "" && act.Smaller.Length >= 2) |> List.length} of {acts.Length}; smaller events {acts |> List.countBy _.Smaller.Length}; drafts {notes "draft"}; elsewhere {notes "elsewhere fired"}, kept {notes "elsewhere kept"}; problems {acts |> List.sumBy _.Problems.Length}"""
        printfn $"   likeness between stories: two events {mean (pairs two):F3} (most {List.max (pairs two):F2}), turning points {mean (pairs turns):F3} (most {List.max (pairs turns):F2}); within an act {mean within:F3} (most {List.max within:F2})"

        for name, pattern in devices do
            let has (what: string) = Regex.IsMatch(what, pattern, RegexOptions.IgnoreCase)
            let events = acts |> List.collect (fun act -> act.Turn :: act.Smaller)
            printfn $"   {name}: {events |> List.filter has |> List.length} of {events.Length} events, in {acts |> List.filter (fun act -> List.exists has (act.Turn :: act.Smaller)) |> List.length} stories"
| "sheets" ->
    let arms = [ for path in args[2..4] -> read<Written> path ]
    let folder = args[5]
    let rng = Random 579
    let shuffled items = items |> List.sortBy (fun _ -> rng.Next())
    // Two smaller events of an act, never how many it has.
    let two (act: ActWritten) = act.Smaller |> shuffled |> List.truncate 2
    let lines (texts: string list) = String.Join("\n", texts)
    let bullets texts = texts |> List.map (fun text -> $"- {text}") |> lines

    // Which act: each sheet has every world once, half of them from each of the two new arms.
    let worlds = arms[1] |> List.map _.World |> shuffled

    let whichAct name isFirst =
        let items =
            worlds
            |> List.indexed
            |> List.collect (fun (index, world) ->
                let story = arms[if (index % 2 = 0) = isFirst then 1 else 2] |> List.find (fun story -> story.World = world)
                story.Acts |> List.map (fun act -> story, act))
            |> shuffled
            |> List.indexed

        File.WriteAllText(
            Path.Combine(folder, $"which-act-{name}.md"),
            items
            |> List.map (fun (index, (story, act)) ->
                $"## {index + 1}\nThe story: {story.Aim}\nWhat its end answers: {story.Ending}\n{bullets (two act)}\n")
            |> lines
        )

        items |> List.map (fun (index, (story, act)) -> $"{name} {index + 1} {story.Arm} {act.Act} {story.World}")

    // Alike: for each act, the twelve stories of each arm as one set, two events and the turning point of each.
    let alike number =
        let sets = shuffled arms |> List.zip [ "P"; "Q"; "R" ]

        File.WriteAllText(
            Path.Combine(folder, $"alike-{number}.md"),
            sets
            |> List.map (fun (label, stories) ->
                let told =
                    shuffled stories
                    |> List.mapi (fun index story ->
                        let act = story.Acts |> List.find (fun act -> act.Act = number)
                        $"## {label}{index + 1}\n{bullets (two act @ [ act.Turn ])}\n")

                $"# Set {label}\n\n{lines told}")
            |> lines
        )

        sets |> List.map (fun (label, stories) -> $"alike {number} {label} {stories.Head.Arm}")

    let key = whichAct "a" true @ whichAct "b" false @ List.collect alike [ 1; 2; 3 ]
    File.WriteAllLines(Path.Combine(folder, "key.txt"), key)
    printfn $"{key.Length} lines in the key"
| other -> failwith $"no '{other}'"
