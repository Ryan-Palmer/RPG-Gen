/// Who in the story already knows whom (#276, docs/design/ordinary-ties.md): code picks two people who share nothing of
/// the plot (Ties.others), and one question picks how they know each other, if at all.
module RPGGen.Engine.TieStep

open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine.Shared

/// A question put to the model with its answers listed in each of these orders: its odds, None where there were none.
type Ask = string list list -> (string list -> string) -> CancellationToken -> Task<Map<string, float> option list>

/// Asked of the model. It holds an arc person's role and aim, the DM's secrets. A failed call has no odds, so no tie.
let asker (engine: Engine) : Ask =
    fun orders question ct ->
        orders
        |> inOrder (fun order ->
            task {
                try
                    let! odds, _ = askSecretOdds engine "tiecheck" TiePrompts.rule (question order) order ct
                    return odds
                with _ ->
                    return None
            })

/// The first of the people `person` may know that the questions give a tie to.
let pick (ask: Ask) (world: World) (person: Character) (ct: CancellationToken) : Task<Tie option> =
    let onePerson name role wants =
        task {
            let! odds = ask QuestionPrompts.yesNoOrders (TiePrompts.onePerson name role wants) ct
            return Ties.isPerson odds
        }

    let tieTo (other: CastEntry) =
        task {
            match! onePerson other.Name other.Role other.Wants with
            | false -> return None
            | true ->
                let! odds = ask TiePrompts.orders (TiePrompts.question world person other) ct
                return Ties.kindOf odds |> Option.map (fun kind -> { Kind = kind; To = other.Key })
        }

    task {
        match! onePerson person.Name person.Concept (Ties.aimOf world person) with
        | false -> return None
        | true -> return! Ties.others world person |> TaskSeq.ofList |> TaskSeq.tryPickAsync tieTo
    }
