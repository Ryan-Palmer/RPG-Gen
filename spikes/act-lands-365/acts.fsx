// Plans and act 2s written with and without a land for each act (#365). Marks: docs/design/map-acts-build.md section 3b.
//   dotnet fsi spikes/act-lands-365/acts.fsx check                   no model: the sets, by the name each land has on the map
//   dotnet fsi spikes/act-lands-365/acts.fsx write tune|blind <out> [seeds]  Gemma, through gpu.sh: act 2 in both arms, act 3 with the lands; blind is run once
//   dotnet fsi spikes/act-lands-365/acts.fsx judge tune|gate       Gemma, through gpu.sh: the question about an event's words, over evals/lands; gate is asked once
//   dotnet fsi spikes/act-lands-365/acts.fsx count <out>             no model: the marks' counts by code
//   dotnet fsi spikes/act-lands-365/acts.fsx sheet <out>             no model: M2's page for the readers, and its key
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open System.Text.Json
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

let sets =
    Map
        [ "tune",
          [ "berry-bogs-of-the-one-sluice"
            "city-on-the-bridge"
            "charcoal-forest"
            "tide-farms-and-drowned-lane" ]
          // Two of the unseen, for the worlds that `tell` needs (they are spent).
          "worlds", [ "hanging-houses-cave"; "ship-breakers-port" ]
          "blind",
          [ "ship-breakers-port"
            "cider-valley-cellars"
            "cheese-caves-and-herd-lift"
            "hanging-houses-cave"
            "valley-of-the-long-bones"
            "city-of-painted-streets" ] ]

/// `without`: the story has one map, as today. `with`: a land for each act, drawn before the plan.
let arms = [ "without"; "with" ]

type Written =
    { Land: string
      Next: string
      Arm: string
      /// The act that is written: 2, and 3 in the arm with lands.
      Act: int
      Aim: string
      Act1: string list
      Turn: string
      /// Its place, and which land that is in, as for `Events`.
      TurnAt: string * string
      Question: string
      /// Each smaller event, its place, and where that is: `own` (one of the new land's four), `new` (a place the act
      /// added, which code puts there), `given` (one of the four, which the event's words do not name) or `old`.
      Events: (string * string * string) list
      /// How far the new land is.
      Far: string
      /// Whom or what the events in the new land need that is somewhere else.
      Away: string list
      /// Events of acts 2 and 3 that wait in another act's land, by code (H). The rule's own function: read the words too.
      Strays: string list
      /// Places of the story's other lands that an event's words name, for reading.
      Mentions: string list
      /// Whether the turning point of the act before, and this one's, tell of the next land; and any other event that does.
      Tells: bool * bool * string list
      /// Each draft of the act asked for, and what its checks found.
      Notes: string list
      Seed: uint64
      Problems: string list }

let none = CancellationToken.None
let orFail result = result |> Result.defaultWith (fun error -> failwith $"%A{error}")
let args = fsi.CommandLineArgs

/// As a new story begins, with its trouble picked by `seed`.
let setup arm (seed: uint64) id =
    let spec = Lands.openings[id]
    let events = Setup.opening spec |> orFail
    let trouble, _ = Sequel.pickTrouble seed []
    events @ (if arm = "with" then NextLand.first spec events else []) @ [ TroublePicked(trouble, []) ]

let empty =
    """{"Number":0,"Input":"","Actions":[],"Rolls":[],"Requested":[],"Rejected":[],"Repaired":false,"Beat":"","Events":[],"Narration":"","Summary":"","Timings":{}}"""
    |> Json.deserialize<Page>
    |> orFail

let blank number : Page = { empty with Number = number }

let engine = lazy (Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults)

let write (id: string) (arm: string) (seed: uint64) =
    let notes = Collections.Concurrent.ConcurrentQueue<string>()
    let real = ArcStep.writer engine.Value

    let writer =
        { real with
            Noted = fun note -> notes.Enqueue note; real.Noted note
            Act = fun count places prompt ct -> notes.Enqueue "draft"; real.Act count places prompt ct }

    let events = setup arm seed id
    let world = Evolve.fold Evolve.empty events
    let drafted, problem = (ArcStep.draft writer world [] world.PartyLocation 0 none).Result |> orFail
    let there = Evolve.fold world drafted
    problem |> Option.iter (fun problem -> notes.Enqueue $"problem: {problem}")
    let firstNotes = notes.ToArray() |> List.ofArray

    let tells (arc: Arc) number (words: string) =
        arc.Acts
        |> List.tryFind (fun act -> act.Number = number + 1)
        |> Option.bind _.Land
        |> Option.exists (fun land ->
            let id = Tables.Neighbours.maps |> List.find (snd >> (=) land) |> fst

            [ land; Lands.openings[id].StartName ]
            |> List.exists (fun name -> StoryArc.repeats (StoryArc.bareName name) words))
    let people = ArcStep.openingPeople there
    let sites = ArcStep.siteRoutes (Evolve.fold there people) 0

    let opening =
        { blank 0 with
            Events = events @ drafted @ people
            Arced = Some sites
            Summary = there.Arc.Value.Opening.Situation }

    let calls: ArcStep.Calls =
        { Ask = fun _ _ _ -> Task.FromResult false
          Sure = fun _ _ _ -> Task.FromResult false
          Writer = writer }

    // The act before is taken as happened as it was planned: a page for each event, the turning point last. Then the act is
    // written by the step that play takes.
    let writeAct (pages: Page list) (number: int) =
        notes.Clear()
        let told =
            StoryArc.beatsOf (number - 1) (Evolve.ofPages pages).Arc.Value
            |> List.filter StoryArc.waiting
            |> List.sortBy _.Turn

        let first = (List.last pages).Number + 1

        let pages =
            pages
            @ (told
               |> List.mapi (fun index beat ->
                   { blank (first + index) with
                       Summary = beat.What
                       Events =
                           [ BeatReached(beat.Key, first + index)
                             if index = told.Length - 1 then
                                 ActEnded(number - 1, first + index)
                                 ActBegan(number, first + index) ] }))

        let events, problems = (ArcStep.before calls pages none).Result
        let last = List.last pages
        let pages = (List.take (pages.Length - 1) pages) @ [ { last with Arced = Some events } ]
        let world = Evolve.ofPages pages
        let arc = world.Arc.Value
        let act = (StoryArc.tryAct number arc).Value

        let region = world.Regions |> List.tryFind (fun region -> Some region.Name = act.Land)

        // The land as it was made: its own four places, without what the act added.
        let four =
            region
            |> Option.map (fun region ->
                let id = Tables.Neighbours.maps |> List.find (snd >> (=) region.Name) |> fst
                let names = Lands.openings[id].StartName :: (Lands.openings[id].Nearby |> List.map _.Name)
                region.Places |> Set.filter (fun place -> names |> List.contains world.Locations[place].Name))
            |> Option.defaultValue Set.empty

        let isThere place = region |> Option.exists _.Places.Contains(place)

        let site (beat: Beat) =
            match StoryArc.placeOf arc beat with
            | Some place ->
                let name = world.Locations[place].Name

                let kind =
                    if four.Contains place then
                        // `given`: the event's words do not name the place, so code may have put it there. Counts for nothing.
                        if StoryArc.repeats (StoryArc.bareName name) beat.What then "own" else "given"
                    elif isThere place then "new"
                    else "old"

                name, kind
            | None -> StoryArc.placeNeed arc.Cast beat |> Option.map _.Name |> Option.defaultValue "no place", "old"

        let waiting = StoryArc.beatsOf number arc |> List.filter StoryArc.waiting
        let smaller = waiting |> List.filter (_.Turn >> not)
        let turn = waiting |> List.tryFind _.Turn

        pages,
        { Land = id
          Next = act.Land |> Option.defaultValue ""
          Arm = arm
          Act = number
          Aim = arc.Throughline
          Act1 = told |> List.map _.What
          Turn = turn |> Option.map _.What |> Option.defaultValue ""
          TurnAt = turn |> Option.map site |> Option.defaultValue ("no place", "old")
          Question = act.Question
          Events = smaller |> List.map (fun beat -> beat.What, fst (site beat), snd (site beat))
          Far = NextLand.whereabouts [] world arc act |> Option.bind _.Away |> Option.defaultValue ""
          Away =
            [ for beat in waiting do
                  if snd (site beat) <> "old" then
                      for key in beat.Needs do
                          match StoryArc.tryCast key arc with
                          | Some { Kind = CastPlace } -> ()
                          | Some { Bound = Some(Character who, _); Name = name } when
                              not (isThere world.Characters[who].Location)
                              ->
                              name
                          | _ -> () ]
          Strays =
            // An act that is not written yet has no event that waits.
            NextLand.strays [] world arc
            |> List.filter (fun key -> waiting |> List.exists (fun beat -> beat.Key = key))
            |> List.map StoryArc.beatKey
          Mentions =
            [ for beat in waiting do
                  for place in world.Locations.Values do
                      if not (isThere place.Id) && StoryArc.repeats (StoryArc.bareName place.Name) beat.What then
                          $"{place.Name}: {beat.What}" ]
          Tells =
            tells arc (number - 1) (told |> List.last).What,
            turn |> Option.exists (fun beat -> tells arc number beat.What),
            smaller |> List.map _.What |> List.filter (tells arc number)
          Notes = (if number = 2 then firstNotes |> List.map (fun note -> "act 1: " + note) else []) @ (notes.ToArray() |> List.ofArray)
          Seed = seed
          Problems = problems }

    let second, act2 = writeAct [ opening ] 2

    if arm = "with" then
        let third, act3 = writeAct second 3
        // For `tell`: the story as each act begins.
        if args[1] = "write" then
            Directory.CreateDirectory(args[3] + ".pages") |> ignore
            for act, pages in [ 2, second; 3, third ] do
                File.WriteAllText(args[3] + $".pages/{id}-{seed}-{act}.json", Json.serialize pages)

        [ act2; act3 ]
    else
        [ act2 ]

/// The line that `tell` tries, after the event's own words.
let farLine =
    "Another land that this speaks of is days of walking away, and nobody here can see or hear what happens there. What it says of that land reaches this page only as news that somebody here tells, or as a sign that has come all the way here."

let read path =
    File.ReadAllLines path |> Array.filter ((<>) "") |> Array.map (Json.deserialize<Written> >> orFail) |> List.ofArray

match args[1] with
| "check" ->
    for KeyValue(set, lands) in sets do
        for id in lands do
            let world = Evolve.fold Evolve.empty (setup "with" 1UL id)
            printfn $"{set} {id}: {world.Regions.Head.Name}"
| "judge" ->
    // The question about the words, over a labelled set (evals/lands/<set>.json): ids and odds.
    let items =
        JsonSerializer.Deserialize<{| Id: string; Label: string; Family: string; Behind: string list; Land: string; Place: string; What: string |} list>(
            File.ReadAllText $"evals/lands/{args[2]}.json", Json.options)

    let land (id: string) =
        let spec = Lands.openings[id]
        Map.ofList Tables.Neighbours.maps |> Map.find id, (spec.StartName, spec.StartDescription) :: (spec.Nearby |> List.map (fun place -> place.Name, place.Description))

    let writer = ArcStep.writer engine.Value

    let judged =
        [ for item in items do
              let name, places = land item.Land
              let where: ArcPrompts.Where = { Behind = List.map land item.Behind; Name = name; Away = None; Places = places; Onward = None }
              let share = (ArcStep.behindShare writer where item.Place item.What CancellationToken.None).Result |> Option.get
              printfn $"{item.Id} {item.Label} {item.Family}: {share:F3}"
              item.Label, share >= ArcStep.behindFrom ]

    let caught label = judged |> List.filter ((=) (label, true)) |> List.length
    let all label = judged |> List.filter (fst >> (=) label) |> List.length
    printfn $"""faults found {caught "BACK"} of {all "BACK"}, good ones refused {caught "HERE"} of {all "HERE"}"""
| "write" ->
    let seeds = if args.Length > 4 then uint64 args[4] else 1UL
    // More stories in one land: its id, and how many.
    let more = if args.Length > 6 then Some(args[5], uint64 args[6]) else None

    for id in sets[args[2]] do
      for seed in 1UL .. seeds + (more |> Option.filter (fst >> (=) id) |> Option.map snd |> Option.defaultValue 0UL) do
        for arm in arms do
            for written in (try write id arm seed with error -> printfn $"{id} {seed} {arm} BROKE: {error.Message}"; []) do
                File.AppendAllText(args[3], Json.serialize written + "\n")
                printfn $"""{written.Land} {written.Arm}, act {written.Act}, {written.Next}: {written.Events |> List.map (fun (_, _, kind) -> kind) |> String.concat " "}; turning point {snd written.TurnAt}; in another act's land {written.Strays.Length}; {written.Problems}"""
| "tell" ->
    // What the Resolver makes of a mixed event, with and without a line about far things: evals/lands/tell.json, over the stories
    // that a `write` saved. Each item is told args[4] times in each arm; read the beats.
    let items =
        JsonSerializer.Deserialize<{| Id: string; Story: string; Place: string; What: string |} list>(
            File.ReadAllText "evals/lands/tell.json", Json.options)

    for item in items do
     if args.Length < 6 || args[5].Split(',') |> Array.contains item.Id then
        let pages = File.ReadAllText $"{args[2]}.pages/{item.Story}.json" |> Json.deserialize<Page list> |> orFail
        let world = Evolve.ofPages pages
        let place = world.Locations.Values |> Seq.find (fun place -> place.Name = item.Place)
        let arc = world.Arc.Value
        // The place as an entry of the plan, whether or not this story's act used it.
        let entry =
            { (arc.Cast |> List.find (fun entry -> entry.Kind = CastPlace)) with
                Key = CastKey "tell"
                Name = place.Name
                Bound = Some(Location place.Id, 0) }
        let number = pages.Length
        let act = arc.Acts |> List.findBack _.Detailed
        let turn = StoryArc.beatsOf act.Number arc |> List.find _.Turn

        for arm, line in [ "without", ""; "with", "\n" + farLine ] do
            for time in 1 .. int args[4] do
                let beat = { turn with What = item.What + line; Needs = [ entry.Key ]; Turn = false; Waits = None }
                let before =
                    { Evolve.fold world [ PartyMoved(place.Id, world.Party) ] with
                        Arc = Some { arc with Cast = entry :: arc.Cast; Beats = beat :: (arc.Beats |> List.filter (fun other -> other.Act <> beat.Act)) }
                        Due = Some(beat.Key, number - 1) }

                let mechanics: Mechanics.Outcome =
                    { World = before; Events = []; Rolls = []; Attacked = Set.empty; Rested = false; Played = [] }

                let result =
                    (Resolve.resolveStep engine.Value before mechanics pages "We look around and take in the place." [] (Rng.seeded (uint64 time)) ignore none).Result

                let told, offered =
                    match result with
                    | Ok resolved -> resolved.Resolution.Beat, resolved.SettleCalls |> List.exists (fun call -> call.Agent = "eventdue")
                    | Error error -> $"FAILED {error}", false

                printfn $"{item.Id} {arm} {time} given={offered}\n    {told}"
| "count" ->
    for (arm, act), all in read args[2] |> List.groupBy (fun written -> written.Arm, written.Act) do
        let kinds = all |> List.map (fun written -> written.Events |> List.map (fun (_, _, kind) -> kind))
        let count kind = kinds |> List.concat |> List.filter ((=) kind) |> List.length
        let stories = kinds |> List.filter (List.contains "own") |> List.length
        printfn $"""{arm}, act {act}: at the land's own places {count "own"}, in {stories} of {all.Length} stories; at new places {count "new"}; placed by code {count "given"}; in the old land {count "old"}; people left behind {all |> List.sumBy _.Away.Length}; turning points {all |> List.countBy (_.TurnAt >> snd)}; waiting in another act's land {all |> List.sumBy _.Strays.Length}; turning points that tell the way on {all |> List.filter (fun one -> let _, own, _ = one.Tells in own) |> List.length}; other events that do {all |> List.sumBy (fun one -> let _, _, others = one.Tells in others.Length)}; left out {all |> List.sumBy (fun one -> one.Problems |> List.filter _.Contains("left out") |> List.length)}; drafts {all |> List.sumBy (fun one -> one.Notes |> List.filter ((=) "draft") |> List.length)}"""
| "sheet" ->
    // Both arms of a story on one sheet, in an order by chance that the key keeps.
    let rng = Random 365

    for land, all in read args[2] |> List.filter (fun written -> written.Act = 2 && written.Seed = 1UL) |> List.groupBy _.Land do
        let pair = all
        let pair = if rng.Next 2 = 0 then pair else List.rev pair
        File.AppendAllText(args[2] + ".key", $"""{land}: {pair |> List.map _.Arm |> String.concat ", "}""" + "\n")
        printfn $"## {land}\n"

        for name, written in List.zip [ "A"; "B" ] pair do
            printfn $"### Plan {name}\n\nThe story's aim: {written.Aim}\n\nAct 1, as it happened:"
            written.Act1 |> List.iter (printfn "- %s")
            printfn $"\nAct 2 asks: {written.Question}\nAct 2's events:"

            for what, place, kind in written.Events @ [ $"(ends the act) {written.Turn}", fst written.TurnAt, snd written.TurnAt ] do
                let where = if kind = "old" then "in the land of act 1" else $"in {written.Next}, {written.Far}"
                printfn $"- At {place}, {where}: {what}"

            printfn ""
| other -> failwith $"no '{other}'"
