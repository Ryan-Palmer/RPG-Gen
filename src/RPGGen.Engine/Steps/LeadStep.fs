/// How the party learns where an act leads (#486, docs/design/clues-heal.md): one call before the opening page, and at most
/// one after a page, to lay the first lead, add one more who can tell, or mend what was lost. Code picks when and checks.
module RPGGen.Engine.LeadStep

open System.Threading
open System.Threading.Tasks
open RPGGen.Core

/// What is wanted after `pages`, drafted: its events, and the problem of a failed draft for the log. A failed draft is asked
/// for again after the next page. `world`: after `pages`; before the opening page there are none.
let step
    (writer: ArcStep.LeadWriter)
    (world: World)
    (pages: Page list)
    (ct: CancellationToken)
    : Task<Event list * string option> =
    task {
        match Leads.destination world, Leads.wanted pages world with
        | Some destination, Some want ->
            let! drafted =
                match want with
                | Leads.Want.New ->
                    ArcStep.twice
                        writer.New
                        (Leads.ofDraft world pages.Length)
                        (LeadPrompts.leadUser world pages destination)
                        ct
                | Leads.Want.More(carriers, first) ->
                    ArcStep.twice
                        (writer.More(carriers |> List.map (fst >> Leads.carrierId)))
                        (Leads.withPointer world carriers first)
                        (LeadPrompts.pointerUser world pages destination carriers)
                        ct

            return
                match drafted with
                | Ok events -> events, None
                | Error error -> [], Some $"the way to the act's place: {error}"
        | _ -> return [], None
    }
