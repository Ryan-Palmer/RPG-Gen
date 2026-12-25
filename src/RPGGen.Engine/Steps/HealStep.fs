/// Clues that heal themselves (#486, docs/design/clue-healing.md), in the plot step after a turn page: a clue whose holder is
/// lost gets a new one. Asked only then; at most one clue a page.
module RPGGen.Engine.HealStep

open System.Threading
open System.Threading.Tasks
open RPGGen.Core

/// The holders' ids, the request, and the clue as the model writes it.
type Writer = string list -> string -> CancellationToken -> Task<Result<Healing.HealDraft.Clue, string>>

/// The notebook after the move, and the problem of a failed draft for the log: the clue then stays as it was, and is tried again
/// after the next page. `world`: after `pages`, with the notebook as code moved it.
let step (writer: Writer) (pages: Page list) (world: World) (ct: CancellationToken) : Task<DmNotebook * string option> =
    task {
        match Healing.wanted pages world with
        | None -> return world.Notebook, None
        | Some loss ->
            let! drafted =
                ArcStep.twice
                    (writer (loss.Carriers |> List.map (_.Site >> Healing.siteId)))
                    (Healing.moved loss world.Notebook)
                    (HealPrompts.healUser world pages loss)
                    ct

            return
                match drafted with
                | Ok notebook -> notebook, None
                | Error error -> world.Notebook, Some $"a clue without a holder was not moved: {error}"
    }
