/// The first part of the plot step (#573, docs/design/log-behind.md): somebody whom the page has with the heroes while the log
/// has them elsewhere is moved to them in the log. Core (Beside) says who is asked about and what is sure. The move is
/// recorded with the arc's events, which no page tells, so nobody arrives a second time (#493).
module RPGGen.Engine.BesideStep

open System.Threading
open System.Threading.Tasks
open RPGGen.Core

/// The question about a person in one option order: its rule, its wording and the answers' letters, to their odds.
type Ask = string -> string -> string list -> CancellationToken -> Task<Map<string, float> option>

let asker (engine: Shared.Engine) : Ask =
    fun rule question letters ct ->
        task {
            let! odds, _ = Shared.askSecretOdds engine "besidecheck" rule question letters ct
            return odds
        }

/// The moves that the last of `pages` calls for.
let step (ask: Ask) (pages: Page list) (ct: CancellationToken) : Task<Event list> =
    task {
        match Beside.asked pages, List.rev pages with
        | (_ :: _ as people), last :: earlier ->
            let world = Evolve.ofPages pages

            let heroes = world.Party |> List.choose world.Characters.TryFind |> List.map _.Name |> Names.joinAnd

            let before = List.tryHead earlier |> Option.map _.Narration |> Option.defaultValue ""

            let! moves =
                people
                |> Shared.inOrder (fun person ->
                    task {
                        let! answers =
                            Beside.orders
                            |> Shared.untilShort Beside.isWith (fun order ->
                                task {
                                    let question =
                                        BesidePrompts.question heroes person.Name before last.Narration order

                                    let! odds = ask BesidePrompts.rule question Beside.letters ct
                                    return (order, odds), ()
                                })

                        return
                            if Beside.isWith (List.map fst answers) then
                                Some(CharacterMoved(person.Id, world.PartyLocation))
                            else
                                None
                    })

            return List.choose id moves
        | _ -> return []
    }
