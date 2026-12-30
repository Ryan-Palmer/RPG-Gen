/// As a press brings the party to a place (#498, docs/design/told-places.md section 6): which of the things they were told
/// is about it? The Resolver's note says so. Core (ToldPlace) has what they were told and what is sure.
module RPGGen.Engine.ToldPlaceStep

open System.Threading
open System.Threading.Tasks
open RPGGen.Core

/// The question in one option order: its rule, its wording and the answers' letters, to their odds and the call.
type Ask = string -> string -> string list -> CancellationToken -> Task<Map<string, float> option * Llm.CallRecord>

let asker (engine: Shared.Engine) : Ask = Shared.askOdds engine "toldcheck"

/// What the party was told of `place`, and the calls. No question when they were told nothing since they stood there.
let find (ask: Ask) (world: World) (pages: Page list) (place: LocationId) (ct: CancellationToken) =
    task {
        match ToldPlace.since pages world place with
        | [] -> return None, []
        | tellings ->
            let there = world.Locations[place]

            let! answers =
                ToldPlace.orders tellings
                |> Shared.untilShort (List.forall ToldPlace.isSure) (fun order ->
                    task {
                        let letters = Creatures.letters order.Length
                        let question = ArrivalPrompts.toldQuestion there tellings order
                        let! odds, call = ask ArrivalPrompts.toldRule question letters ct
                        return (order, odds), call
                    })

            return ToldPlace.chosen tellings (List.map fst answers), List.map snd answers
    }
