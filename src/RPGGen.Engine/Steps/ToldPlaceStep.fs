/// As a press brings the party to a place (#498, docs/design/told-places.md section 6): is one of the things they were told
/// about it? The Resolver's note says so. Core (ToldPlace) has what they were told and what is sure.
module RPGGen.Engine.ToldPlaceStep

open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core

/// The question in one option order: its rule, its wording and the answers' letters, to their odds and the call.
type Ask = string -> string -> string list -> CancellationToken -> Task<Map<string, float> option * Llm.CallRecord>

let asker (engine: Shared.Engine) : Ask = Shared.askOdds engine "toldcheck"

/// The one of `tellings` whose words put it at the place, and the calls: each asked by itself, in both orders unless the first
/// settles that it is not.
let pick (ask: Ask) (place: Location) (tellings: ToldPlace.Telling list) (ct: CancellationToken) =
    task {
        let! asked =
            tellings
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun telling ->
                task {
                    let! answers =
                        ToldPlace.orders
                        |> Shared.untilShort (List.forall ToldPlace.isHere) (fun order ->
                            task {
                                let letters = Creatures.letters order.Length
                                let question = ArrivalPrompts.toldQuestion place telling order
                                let! odds, call = ask ArrivalPrompts.toldRule question letters ct
                                return (order, odds), call
                            })

                    return (telling, List.map fst answers), List.map snd answers
                })
            |> TaskSeq.toListAsync

        return ToldPlace.chosen (List.map fst asked), List.collect snd asked
    }

/// What the party was told of `place` since it last stood there, and the calls.
let find (ask: Ask) (world: World) (pages: Page list) (place: LocationId) (ct: CancellationToken) =
    pick ask world.Locations[place] (ToldPlace.since pages world place) ct
