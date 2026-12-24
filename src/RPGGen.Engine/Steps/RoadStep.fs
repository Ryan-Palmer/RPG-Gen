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

let private inOrders (ask: Ask) agent rule (question: string list -> string) (words: string list) holds =
    [ words; List.rev words ]
    |> Shared.untilShort holds (fun order ->
        task {
            let! odds = ask agent rule (question order) words
            return odds, ()
        })
    |> Task.map (List.map fst)

let private aboutWay (ask: Ask) agent rule question words (way: NewWay) =
    inOrders ask agent rule (question way.From way.Toward way.Label way.Beat) words Shared.everyOrder

/// How long the way is.
let stretch (ask: Ask) (way: NewWay) =
    aboutWay ask "waycheck" RoadPrompts.lengthRule RoadPrompts.lengthQuestion Road.stretchWords way
    |> Task.map Road.stretch

/// Whether its land is rough: asked only of a way of an hour or more.
let land (ask: Ask) (way: NewWay) =
    aboutWay ask "roughcheck" RoadPrompts.roughRule RoadPrompts.roughQuestion [ "YES"; "NO" ] way
    |> Task.map Road.land

/// The place the player's words surely send the whole party to, with nothing else to play first: one of `places` (name and description), by its number.
let going (ask: Ask) (here: string) (places: (string * string) list) (input: string) =
    task {
        let named =
            List.zip (List.truncate places.Length Road.placeWords) (List.truncate Road.placeWords.Length places)

        let words = List.map fst named @ [ Road.nowhere ]
        let listed = named |> List.map (fun (word, (name, description)) -> word, name, description)

        let! odds =
            inOrders
                ask
                "setoutcheck"
                RoadPrompts.goingRule
                (RoadPrompts.goingQuestion here listed input)
                words
                (Road.goingTo words >> Option.isSome)

        match Road.goingTo words odds with
        | None -> return None
        | Some place ->
            let! first =
                inOrders
                    ask
                    "firstcheck"
                    RoadPrompts.firstRule
                    (RoadPrompts.firstQuestion here input)
                    [ "YES"; "NO" ]
                    Road.leavesAtOnce

            return if Road.leavesAtOnce first then Some place else None
    }
