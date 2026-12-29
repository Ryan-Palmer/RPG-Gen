// Plans and act 2s written with and without a land for each act (#365). Marks: docs/design/map-acts-build.md section 3b.
//   dotnet fsi spikes/act-lands-365/acts.fsx check                   no model: the sets, by the name each land has on the map
//   dotnet fsi spikes/act-lands-365/acts.fsx plans tune|blind <out>  Gemma, through gpu.sh: three plans for each land (M0)
//   dotnet fsi spikes/act-lands-365/acts.fsx write tune|blind <out>  Gemma, through gpu.sh: act 2 in both arms, act 3 with the lands; blind is run once
//   dotnet fsi spikes/act-lands-365/acts.fsx count <out>             no model: M1's count by code, and each turning point's land
//   dotnet fsi spikes/act-lands-365/acts.fsx sheet <out>             no model: M2's page for the readers, and its key
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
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

let write (id: string) (arm: string) =
    let writer = ArcStep.writer engine.Value
    let events = setup arm 1UL id
    let world = Evolve.fold Evolve.empty events
    let drafted, _ = (ArcStep.draft writer world [] world.PartyLocation 0 none).Result |> orFail
    let there = Evolve.fold world drafted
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

        let four =
            region
            |> Option.map (fun region ->
                region.Places
                |> Set.filter (fun place ->
                    NextLand.shown world act
                    |> Option.exists (fun land -> land.Places |> List.exists (fst >> Slug.samePlace world.Locations[place].Name))))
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
          Far = NextLand.shown world act |> Option.map _.Away |> Option.defaultValue ""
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
            NextLand.strays world arc
            |> List.filter (fun key -> waiting |> List.exists (fun beat -> beat.Key = key))
            |> List.map StoryArc.beatKey
          Mentions =
            [ for beat in waiting do
                  for place in world.Locations.Values do
                      if not (isThere place.Id) && StoryArc.repeats (StoryArc.bareName place.Name) beat.What then
                          $"{place.Name}: {beat.What}" ]
          Problems = problems }

    let pages, second = writeAct [ opening ] 2
    if arm = "with" then [ second; snd (writeAct pages 3) ] else [ second ]

let read path =
    File.ReadAllLines path |> Array.filter ((<>) "") |> Array.map (Json.deserialize<Written> >> orFail) |> List.ofArray

match args[1] with
| "check" ->
    for KeyValue(set, lands) in sets do
        for id in lands do
            let world = Evolve.fold Evolve.empty (setup "with" 1UL id)
            printfn $"{set} {id}: {world.Regions.Head.Name}"
| "plans" ->
    // Where each turning point of a plan is: the land that has its place, by the plan's needs, else by its words.
    for id in sets[args[2]] do
        for seed in 1UL..3UL do
            let world = Evolve.fold Evolve.empty (setup "with" seed id)

            match (ArcStep.draft (ArcStep.writer engine.Value) world [] world.PartyLocation 0 none).Result with
            | Error error -> printfn $"{id} {seed}: {error}"
            | Ok(events, _) ->
                let arc = (Evolve.fold world events).Arc.Value
                let home = world.Regions.Head.Name

                let lands =
                    (home, world.Locations.Values |> Seq.map _.Name |> List.ofSeq)
                    :: (NextLand.planned world world.PartyLocation (arc.Acts |> List.choose _.Land)
                        |> List.map (fun land -> land.Name, land.Places |> List.map fst))

                for number in 1..3 do
                    let beat = (StoryArc.turnOf number arc).Value
                    let needed =
                        StoryArc.placeNeed (arc.Cast |> List.filter (NextLand.isNoPlace world arc number >> not)) beat
                        |> Option.map _.Name
                    let all = lands |> List.collect snd
                    let place =
                        needed
                        |> Option.orElse (StoryArc.placeByWords all beat.What)
                        |> Option.orElse (all |> List.tryFind (fun name -> StoryArc.repeats (StoryArc.bareName name) beat.What))

                    let land =
                        lands
                        |> List.tryFind (fun (_, places) ->
                            place |> Option.exists (fun place -> places |> List.exists (Slug.samePlace place)))
                        |> Option.map fst

                    let verdict =
                        match land with
                        | Some land when land = fst lands[number - 1] -> "own"
                        | Some land -> $"in {land}"
                        | None when place.IsSome -> "new"
                        | None -> "none"

                    let row = {| Land = id; Seed = seed; Act = number; ActLand = fst lands[number - 1]; Verdict = verdict; Place = place |> Option.defaultValue ""; What = beat.What; Lead = beat.Lead; Aim = arc.Throughline |}
                    File.AppendAllText(args[3], Json.serialize row + "\n")
                    printfn $"{id} {seed} act {number} ({row.ActLand}): {verdict} | {row.Place} | {beat.What}"
| "write" ->
    for id in sets[args[2]] do
        for arm in arms do
            for written in write id arm do
                File.AppendAllText(args[3], Json.serialize written + "\n")
                printfn $"""{written.Land} {written.Arm}, act {written.Act}, {written.Next}: {written.Events |> List.map (fun (_, _, kind) -> kind) |> String.concat " "}; turning point {snd written.TurnAt}; in another act's land {written.Strays.Length}; {written.Problems}"""
| "count" ->
    for (arm, act), all in read args[2] |> List.groupBy (fun written -> written.Arm, written.Act) do
        let kinds = all |> List.map (fun written -> written.Events |> List.map (fun (_, _, kind) -> kind))
        let count kind = kinds |> List.concat |> List.filter ((=) kind) |> List.length
        let stories = kinds |> List.filter (List.contains "own") |> List.length
        printfn $"""{arm}, act {act}: at the land's own places {count "own"}, in {stories} of {all.Length} stories; at new places {count "new"}; placed by code {count "given"}; in the old land {count "old"}; people left behind {all |> List.sumBy _.Away.Length}; turning points {all |> List.countBy (_.TurnAt >> snd)}; waiting in another act's land {all |> List.sumBy _.Strays.Length}; asked again or placed by code {all |> List.sumBy _.Problems.Length}"""
| "sheet" ->
    // Both arms of a story on one sheet, in an order by chance that the key keeps.
    let rng = Random 365

    for land, all in read args[2] |> List.filter (fun written -> written.Act = 2) |> List.groupBy _.Land do
        let pair = all
        let pair = if rng.Next 2 = 0 then pair else List.rev pair
        File.AppendAllText(args[2] + ".key", $"""{land}: {pair |> List.map _.Arm |> String.concat ", "}""" + "\n")
        printfn $"## {land}\n"

        for name, written in List.zip [ "A"; "B" ] pair do
            printfn $"### Plan {name}\n\nThe story's aim: {written.Aim}\n\nAct 1, as it happened:"
            written.Act1 |> List.iter (printfn "- %s")
            printfn $"\nAct 2 asks: {written.Question}\nAct 2's events:"

            for what, place, kind in written.Events @ [ $"(ends the act) {written.Turn}", fst written.TurnAt, snd written.TurnAt ] do
                let where = if kind = "old" then "in the land of act 1" else $"in {written.Next}, {written.Far} away"
                printfn $"- At {place}, {where}: {what}"

            printfn ""
| other -> failwith $"no '{other}'"
