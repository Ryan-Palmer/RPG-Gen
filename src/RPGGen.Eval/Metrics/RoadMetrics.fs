/// The journeys of a story run (#348, #451; marks S1 and S2 in docs/design/travel.md), counted from its pages.
module RPGGen.Eval.RoadMetrics

open RPGGen.Core

/// Seconds that pages took to write.
type Seconds = { Pages: int; P50: float; P95: float }

type Roads =
    {
        Stories: int
        /// S1: stories with a journey.
        WithJourney: int
        Journeys: int
        /// Journeys with a night on the road.
        WithNight: int
        /// What stopped them, by kind, and how often.
        Stops: Map<string, int>
        /// Ways that the plot step gave a length (a stop splits its road in two, which is not counted).
        Measured: int
        /// S2: journey pages against the other turn pages.
        JourneySeconds: Seconds
        OtherSeconds: Seconds
    }

let isJourney (page: Page) = page.Events |> List.exists _.IsRoadTaken

let private secondsOf (pages: Page list) =
    let taken = pages |> List.choose (_.Timings >> Map.tryFind "total")

    { Pages = taken.Length
      P50 = Stats.median taken
      P95 = Stats.percentile 0.95 taken }

/// None when no story had a journey.
let ofStories (stories: Page list list) : Roads option =
    let journeys, others =
        stories |> List.concat |> List.filter (fun page -> page.Number > 0) |> List.partition isJourney

    if journeys.IsEmpty then
        None
    else
        let stops =
            journeys
            |> List.collect _.Events
            |> List.choose (function
                | RoadStopped stop -> Some stop.Kind
                | _ -> None)
            |> List.countBy (function
                | RoadKind.News _ -> "News"
                | kind -> string kind)

        Some
            { Stories = stories.Length
              WithJourney = stories |> List.filter (List.exists isJourney) |> List.length
              Journeys = journeys.Length
              WithNight = journeys |> List.filter (_.Events >> List.exists _.IsLongRestEnded) |> List.length
              Stops = Map.ofList stops
              Measured =
                stories
                |> List.concat
                |> List.collect (_.Arced >> Option.defaultValue [])
                |> List.filter _.IsWayMeasured
                |> List.length
              JourneySeconds = secondsOf journeys
              OtherSeconds = secondsOf others }
