/// What is asked once about each new place, behind the page (#349; the length of a new way joins it with #348).
module RPGGen.Engine.PlaceStep

open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine.Shared

/// One closed choice: the agent's name, the rule, the answer words and the question for an order of them. The odds in that
/// order and in its reverse; None where there were none.
type Choose = string -> string -> string list -> (string list -> string) -> Task<Map<string, float> option list>

/// The kind the odds give: Other when the two orders do not agree on one, None when a call failed (it is asked again).
let kind (odds: Map<string, float> option list) =
    if odds.IsEmpty || List.exists Option.isNone odds then
        None
    else
        Odds.verdict 0.5 PlacePrompts.kindWords odds
        |> Option.map (fun word -> PlacePrompts.kindOf[word])
        |> Option.defaultValue PlaceKind.Other
        |> Some

let askKind (choose: Choose) (name: string) (description: string) =
    choose "kindcheck" PlacePrompts.kindRule PlacePrompts.kindWords (PlacePrompts.kindQuestion name description)

/// The places the last page made, and the one the party is in, each asked for its kind until it has one. So a story from
/// before this is asked about a place when the party next stands there. A stop on the road is not on the map.
let after (choose: Choose) (world: World) (last: Page) : Task<Event list> =
    task {
        let! kinds =
            StoryArc.unjudged world.Kinds world last.Events
            |> List.filter (World.isRoadside world >> not)
            |> inOrder (fun place ->
                task {
                    let location = world.Locations[place]
                    let! odds = askKind choose location.Name location.Description
                    return kind odds |> Option.map (fun kind -> KindJudged(place, kind))
                })

        return List.choose id kinds
    }
