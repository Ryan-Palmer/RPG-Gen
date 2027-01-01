/// The first part of the plot step (docs/design/page-place-2.md): the player's words went to a place and the log stayed, so where does
/// the page leave the party? Core (PagePlace) says when it is asked, what is sure and what the log does then. The move is recorded with the arc's events, which no page tells.
module RPGGen.Engine.PagePlaceStep

open System.Threading
open System.Threading.Tasks
open RPGGen.Core

let asker (engine: Shared.Engine) : BesideStep.Ask =
    fun rule question letters ct ->
        task {
            let! odds, _ = Shared.askSecretOdds engine "pageplace" rule question letters ct
            return odds
        }

/// What both orders say after the last of `pages`. Empty: nothing was asked. Public for the sets, so that they measure this code.
let ask (put: BesideStep.Ask) (pages: Page list) (ct: CancellationToken) =
    task {
        match PagePlace.choices pages, List.rev pages with
        | (_ :: _ as listed), last :: earlier ->
            let world = Evolve.ofPages pages
            let heroes = world.Party |> List.choose world.Characters.TryFind |> List.map _.Name |> Names.joinAnd
            let before = List.tryHead earlier |> Option.map _.Narration |> Option.defaultValue ""

            let! answers =
                PagePlace.orders listed
                |> Shared.inOrder (fun order ->
                    task {
                        let question =
                            PagePlacePrompts.question
                                heroes
                                (World.placeName world)
                                world.PartyLocation
                                before
                                last.Input
                                last.Narration
                                order

                        let! odds = put PagePlacePrompts.rule question (PagePlace.letters order.Length) ct
                        return (order, odds), ()
                    })

            return List.map fst answers
        | _ -> return []
    }

/// The log's move after the last of `pages`: to where the player's words went, when the page surely leaves the party there. Most
/// pages are not asked about.
let step (put: BesideStep.Ask) (pages: Page list) (ct: CancellationToken) : Task<Event list> =
    task {
        match PagePlace.asked pages with
        | Some goal ->
            let! answers = ask put pages ct

            return if PagePlace.answered answers = Some(PagePlace.At goal) then PagePlace.moves pages goal else []
        | None -> return []
    }
