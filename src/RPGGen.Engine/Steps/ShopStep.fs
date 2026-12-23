/// The shops' part of the plot step (#328, docs/design/trade-1b.md): one closed question about each new person whom the
/// party can deal with, what they sell as their trade. Core (Trade.fs) says who is asked about, reads the answer and stocks
/// the shop. The answer is recorded, so nobody is asked about twice.
module RPGGen.Engine.ShopStep

open System.Threading
open System.Threading.Tasks
open RPGGen.Core

/// The question about a person in one option order: its rule, its wording and the answers' words, to their odds.
type Ask = string -> string -> string list -> CancellationToken -> Task<Map<string, float> option>

/// The question to the engine's model. Behind the spoiler toggle: a person's Concept may be the DM's secret.
let asker (engine: Shared.Engine) : Ask =
    fun rule question words ct ->
        task {
            let! odds, _ = Shared.askSecretOdds engine "shopcheck" rule question words ct
            return odds
        }

/// What a person sells, and the odds in each order asked: one order without a clear kind settles it.
let sells (ask: Ask) (place: string) (name: string) (concept: string) (description: string) (ct: CancellationToken) =
    task {
        let! answers =
            QuestionPrompts.shopOrders
            |> Shared.untilShort (Trade.wares >> Option.isSome) (fun order ->
                task {
                    let! odds =
                        ask
                            QuestionPrompts.shopRule
                            (QuestionPrompts.shopQuestion name concept description place order)
                            order
                            ct

                    return odds, ()
                })

        let odds = answers |> List.map fst
        return Trade.wares odds, odds
    }

/// The shops of the people met by the last of `pages`: an event for each person asked about. A question that failed (no
/// odds at all) is asked again after the next page.
let step (ask: Ask) (pages: Page list) (ct: CancellationToken) : Task<Event list> =
    task {
        let world = Evolve.ofPages pages
        let place = world.Locations[world.PartyLocation].Name
        let number = (List.last pages).Number

        let! answers =
            Trade.unasked pages world
            |> Shared.inOrder (fun person ->
                task {
                    let! wares, odds = sells ask place person.Name person.Concept person.Description ct

                    return
                        if List.contains None odds then
                            None
                        else
                            // No story seed here, and none is needed: the shop is stored as it is made.
                            let rng = Rng.forKey 328UL number $"shop-{Id.character person.Id}-{person.Description}"
                            Some(Trade.answered rng world person wares)
                })

        return List.choose id answers
    }
