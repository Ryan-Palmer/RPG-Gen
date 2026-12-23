/// Who in the story already knows whom (#276, docs/design/ordinary-ties.md): code picks two people who share nothing of
/// the plot (Ties.others), and one question picks how they know each other, if at all.
module RPGGen.Engine.TieStep

open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine.Shared

/// The question put to the model in each order (TiePrompts.orders): its odds, None where there were none.
type Ask = (string list -> string) -> CancellationToken -> Task<Map<string, float> option list>

/// Asked of the model. It holds an arc person's role and aim, the DM's secrets. A failed call has no odds, so no tie.
let asker (engine: Engine) : Ask =
    fun question ct ->
        TiePrompts.orders
        |> inOrder (fun order ->
            task {
                try
                    let! odds, _ = askSecretOdds engine "tiecheck" TiePrompts.rule (question order) order ct
                    return odds
                with _ ->
                    return None
            })

/// The first of the people `person` may know that the question gives a tie to.
let pick (ask: Ask) (world: World) (person: Character) (ct: CancellationToken) : Task<Tie option> =
    Ties.others world person
    |> TaskSeq.ofList
    |> TaskSeq.tryPickAsync (fun other ->
        task {
            let! odds = ask (TiePrompts.question world person other) ct
            return Ties.kindOf odds |> Option.map (fun kind -> { Kind = kind; To = other.Key })
        })
