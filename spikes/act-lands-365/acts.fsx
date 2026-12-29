// Act 2 written with and without the land made for it (#365). Marks: docs/design/map-acts-build.md section 3b.
//   dotnet fsi spikes/act-lands-365/acts.fsx check                   no model: the sets, by the name each land has on the map
//   dotnet fsi spikes/act-lands-365/acts.fsx write tune|blind <out>  Gemma, through gpu.sh; blind is run once
//   dotnet fsi spikes/act-lands-365/acts.fsx count <out>             no model: M1's count by code
//   dotnet fsi spikes/act-lands-365/acts.fsx sheet <out> <arm>       no model: M2's page for the readers, and its key
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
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

/// `Without`: no land is made. `Named`: it is among the known places of the request. `Told`: the request says so too.
let arms = [ "without"; "named"; "told" ]

type Written =
    { Land: string
      Next: string
      Arm: string
      Aim: string
      Act1: string list
      Turn: string
      Question: string
      /// Each smaller event, its place, and where that is: `own` (one of the new land's four), `new` (a place the act
      /// added, which code puts there) or `old`.
      Events: (string * string * string) list
      /// How far the new land is.
      Far: string
      /// Whom or what the events in the new land need that is somewhere else.
      Away: string list
      Problems: string list }

let none = CancellationToken.None
let orFail result = result |> Result.defaultWith (fun error -> failwith $"%A{error}")
let args = fsi.CommandLineArgs

let setup id =
    let spec = Lands.openings[id]
    let events = Setup.opening spec |> orFail
    events @ NextLand.first spec events

let empty =
    """{"Number":0,"Input":"","Actions":[],"Rolls":[],"Requested":[],"Rejected":[],"Repaired":false,"Beat":"","Events":[],"Narration":"","Summary":"","Timings":{}}"""
    |> Json.deserialize<Page>
    |> orFail

let blank number : Page = { empty with Number = number }

let write (id: string) =
    let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
    let writer = ArcStep.writer engine
    let events = setup id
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

    let told = StoryArc.beatsOf 1 (Evolve.ofPages [ opening ]).Arc.Value |> List.sortBy _.Turn

    // Act 1 as it was planned: a page for each event, the turning point last.
    let pages =
        opening
        :: (told
            |> List.mapi (fun index beat ->
                let number = index + 1

                { blank number with
                    Summary = beat.What
                    Arced =
                        Some
                            [ BeatReached(beat.Key, number)
                              if beat.Turn then
                                  ActEnded(1, number)
                                  ActBegan(2, number) ] }))

    let world = Evolve.ofPages pages
    let page = (List.last pages).Number

    [ for arm in arms do
          let opened = if arm = "without" then [] else NextLand.opened pages world page 2
          let world = Evolve.fold world opened
          let land = if arm = "told" then NextLand.shown pages world else None

          match (ArcStep.detailAct land writer world pages 2 page none).Result with
          | Error error -> printfn $"{id} {arm}: {error}"
          | Ok(event, problems) ->
              let world = Evolve.fold world [ event ]

              let added =
                  match event with
                  | ActDetailed(_, _, added) -> added
                  | _ -> []

              let next = NextLand.waiting pages world
              let four = next |> Option.map _.Places |> Option.defaultValue Set.empty

              // A writer who was not told that the act goes on there meant no new place to be there.
              let world =
                  if arm = "told" then Evolve.fold world (NextLand.peopled pages world page 2 added) else world

              let arc = world.Arc.Value

              let isThere place =
                  NextLand.waiting pages world |> Option.exists _.Places.Contains(place)

              let kind place =
                  if four.Contains place then "own"
                  elif isThere place then "new"
                  else "old"
              let smaller = StoryArc.beatsOf 2 arc |> List.filter (_.Turn >> not)

              let placed =
                  smaller
                  |> List.map (fun beat ->
                      match StoryArc.placeOf arc beat with
                      | Some place -> beat, world.Locations[place].Name, kind place
                      | None ->
                          let own = StoryArc.placeNeed arc.Cast beat |> Option.map _.Name |> Option.defaultValue "nowhere"
                          beat, own, "old")

              { Land = id
                Next = next |> Option.map _.Name |> Option.defaultValue ""
                Arm = arm
                Aim = arc.Throughline
                Act1 = told |> List.map _.What
                Turn = StoryArc.turnOf 2 arc |> Option.map _.What |> Option.defaultValue ""
                Question = (StoryArc.tryAct 2 arc).Value.Question
                Events = placed |> List.map (fun (beat, place, kind) -> beat.What, place, kind)
                Far = NextLand.shown pages world |> Option.map _.Away |> Option.defaultValue ""
                Away =
                  [ for beat, _, kind in placed do
                        if kind <> "old" then
                            for key in beat.Needs do
                                match StoryArc.tryCast key arc with
                                | Some { Kind = CastPlace } -> ()
                                | Some { Bound = Some(Character who, _); Name = name } when
                                    not (isThere world.Characters[who].Location)
                                    ->
                                    name
                                | _ -> () ]
                Problems = problems } ]

let read path =
    File.ReadAllLines path |> Array.filter ((<>) "") |> Array.map (Json.deserialize<Written> >> orFail) |> List.ofArray

match args[1] with
| "check" ->
    for KeyValue(set, lands) in sets do
        for id in lands do
            let world = Evolve.fold Evolve.empty (setup id)
            printfn $"{set} {id}: {world.Regions.Head.Name}"
| "write" ->
    for id in sets[args[2]] do
        for written in write id do
            File.AppendAllText(args[3], Json.serialize written + "\n")
            printfn $"""{written.Land} {written.Arm}, {written.Next}: {written.Events |> List.map (fun (_, _, kind) -> kind) |> String.concat " "}"""
| "count" ->
    for arm, all in read args[2] |> List.groupBy _.Arm do
        let kinds = all |> List.map (fun written -> written.Events |> List.map (fun (_, _, kind) -> kind))
        let count kind = kinds |> List.concat |> List.filter ((=) kind) |> List.length
        let stories = kinds |> List.filter (List.contains "own") |> List.length
        printfn $"""{arm}: at the land's own places {count "own"}, in {stories} of {all.Length} stories; at new places {count "new"}; in the old land {count "old"}; people left behind {all |> List.sumBy _.Away.Length}"""
| "sheet" ->
    // Both arms of a story on one sheet, in an order by chance that the key keeps.
    let rng = Random 365

    for land, all in read args[2] |> List.groupBy _.Land do
        let pair = all |> List.filter (fun written -> written.Arm = "without" || written.Arm = args[3])
        let pair = if rng.Next 2 = 0 then pair else List.rev pair
        let first = pair.Head
        File.AppendAllText(args[2] + ".key", $"""{land}: {pair |> List.map _.Arm |> String.concat ", "}""" + "\n")
        printfn $"## {land}\n\nThe story's aim: {first.Aim}\n\nAct 1, as it happened:"
        first.Act1 |> List.iter (printfn "- %s")
        printfn $"\nAct 2 asks: {first.Question}\nIt ends with: {first.Turn}\n"

        for name, written in List.zip [ "A"; "B" ] pair do
            printfn $"Act 2, version {name}:"

            for what, place, kind in written.Events do
                let where = if kind = "old" then "in the land of act 1" else $"in {written.Next}, {written.Far} away"
                printfn $"- At {place}, {where}: {what}"

            printfn ""
| other -> failwith $"no '{other}'"
