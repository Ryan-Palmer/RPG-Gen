/// The questions about roads, asked and read (#348, docs/design/travel.md section 13). Core (Road.fs) turns the answers into
/// miles and a journey.
module RPGGen.Engine.RoadStep

open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core

/// One closed question in one option order: an agent's name, a rule, the question, its answer words; their odds.
type Ask = string -> string -> string -> string list -> Task<Map<string, float> option>

/// A way that a page made, as the questions see it.
type NewWay =
    { From: string * string
      Toward: string * string
      Label: string
      Beat: string }

let private aboutWay (ask: Ask) agent rule question (words: string list) (way: NewWay) =
    [ words; List.rev words ]
    |> Shared.untilShort Shared.everyOrder (fun order ->
        task {
            let! odds = ask agent rule (question way.From way.Toward way.Label way.Beat order) words
            return odds, ()
        })
    |> Task.map (List.map fst)

/// How long the way is.
let stretch (ask: Ask) (way: NewWay) =
    aboutWay ask "waycheck" RoadPrompts.lengthRule RoadPrompts.lengthQuestion Road.stretchWords way
    |> Task.map Road.stretch

/// Whether its land is rough: asked only of a way of an hour or more.
let land (ask: Ask) (way: NewWay) =
    aboutWay ask "roughcheck" RoadPrompts.roughRule RoadPrompts.roughQuestion [ "YES"; "NO" ] way
    |> Task.map Road.land

/// The lengths of the ways that the last page made (#348), as events for it. Gemma says how far each looks, code rolls the
/// miles, the same for the same way of the same page. One that is a few steps, or that could not be asked, has none, unless
/// a long road joins its ends already (#458). Nor is a way asked about when all that is known of an end is its name: the answer
/// was then a guess, and a stair was seven miles long (docs/design/looks-and-roads.md).
let measureNew (ask: Ask) (pages: Page list) : Task<Event list> =
    match List.rev pages with
    | [] -> Task.FromResult []
    // The next book's page 0 holds the last one's ways (#223), each asked about on the page that made it.
    | [ first ] when first.Events |> List.exists _.IsSecretsCarried -> Task.FromResult []
    | last :: earlier ->
        let before = Evolve.ofPages (List.rev earlier)
        let world = Evolve.ofPages pages
        let beat = if last.Beat = "" then last.Narration else last.Beat

        let described place =
            let location = world.Locations[place]
            World.placeName world place, location.Description

        let isNameOnly place =
            let name, description = described place
            description.Trim() = "" || Names.isSameThing name description

        // The places of the jobs dealt on this page: near those who ask, whatever road the page tells of. Only a job's own words
        // make its place a far one, and then they are what the question reads.
        let jobs =
            Evolve.pageEvents last
            |> List.collect (function
                | HooksSeeded(_, _, hooks) -> hooks
                | _ -> [])
            |> List.choose (fun hook -> hook.Place |> Option.map (fun place -> place.At, $"{hook.Goal} {place.Why}"))

        let jobOf (from, exit: Exit) =
            jobs |> List.tryFind (fun (place, _) -> place = from || place = exit.To) |> Option.map snd

        Road.newWays before world
        |> List.filter (jobOf >> Option.forall Road.tellsFar)
        |> List.filter (fun (from, exit) -> not (isNameOnly from || isNameOnly exit.To))
        |> TaskSeq.ofList
        |> TaskSeq.mapAsync (fun (from, exit) ->
            task {
                let way =
                    { From = described from
                      Toward = described exit.To
                      Label = exit.Label
                      Beat = jobOf (from, exit) |> Option.defaultValue beat }

                let! stretch = stretch ask way

                let key = $"way {world.Bible.Title} {Id.location from} {Id.location exit.To}"

                match Road.miles (Rng.forKey 0UL last.Number key) stretch with
                | None -> return []
                | Some miles ->
                    // Under an hour the land makes no difference worth a question.
                    let! terrain = if stretch = Road.Stretch.Walk then Task.FromResult Terrain.Open else land ask way

                    return
                        [ WayMeasured
                              { One = from
                                Other = exit.To
                                Miles = miles
                                Terrain = terrain } ]
            })
        |> TaskSeq.toListAsync
        |> Task.map (List.concat >> Road.noShortCuts before world)
