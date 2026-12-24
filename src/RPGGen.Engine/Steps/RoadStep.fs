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
