// Act 2 written with and without the land made for it (#365). Marks: docs/design/map-acts-build.md section 3b.
//   dotnet fsi spikes/act-lands-365/acts.fsx check                   no model: the sets, and where each land's act 2 goes
//   dotnet fsi spikes/act-lands-365/acts.fsx write tune|blind <out>  Gemma, through gpu.sh; blind is run once
//   dotnet fsi spikes/act-lands-365/acts.fsx count <out>             no model: M1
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
      /// Each smaller event, its place, and whether that is in the new land.
      Events: (string * string * bool) list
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

              let world = Evolve.fold world (NextLand.peopled pages world page 2 added)
              let arc = world.Arc.Value
              let next = NextLand.waiting pages world
              let isThere place = next |> Option.exists _.Places.Contains(place)
              let smaller = StoryArc.beatsOf 2 arc |> List.filter (_.Turn >> not)

              let placed =
                  smaller
                  |> List.map (fun beat ->
                      match StoryArc.placeOf arc beat with
                      | Some place -> beat, world.Locations[place].Name, isThere place
                      | None ->
                          let own = StoryArc.placeNeed arc.Cast beat |> Option.map _.Name |> Option.defaultValue "nowhere"
                          beat, $"{own} (not made)", false)

              { Land = id
                Next = next |> Option.map _.Name |> Option.defaultValue ""
                Arm = arm
                Aim = arc.Throughline
                Act1 = told |> List.map _.What
                Turn = StoryArc.turnOf 2 arc |> Option.map _.What |> Option.defaultValue ""
                Question = (StoryArc.tryAct 2 arc).Value.Question
                Events = placed |> List.map (fun (beat, place, isThere) -> beat.What, place, isThere)
                Away =
                  [ for beat, _, there in placed do
                        if there then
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
            let page = { blank 0 with Events = setup id }
            let world = Evolve.ofPages [ page ]

            for number in 3..5 do
                let next = NextLand.opened [ page ] world number 3 |> List.tryPick (function RegionOpened region -> Some region.Name | _ -> None)
                printfn $"{set} {id}, page {number}: {next}"
| "write" ->
    for id in sets[args[2]] do
        for written in write id do
            File.AppendAllText(args[3], Json.serialize written + "\n")
            printfn $"{written.Land} {written.Arm}: {written.Events |> List.filter (fun (_, _, there) -> there) |> List.length} of {written.Events.Length} in {written.Next}"
| "count" ->
    for arm, all in read args[2] |> List.groupBy _.Arm do
        let there = all |> List.map (fun written -> written.Events |> List.filter (fun (_, _, there) -> there) |> List.length)
        printfn $"{arm}: {List.sum there} of {all |> List.sumBy _.Events.Length} events in the new land, in {there |> List.filter ((<) 0) |> List.length} of {all.Length} stories; people left behind: {all |> List.sumBy _.Away.Length}"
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
            written.Events |> List.iter (fun (what, place, _) -> printfn $"- At {place}: {what}")
            printfn ""
| other -> failwith $"no '{other}'"
