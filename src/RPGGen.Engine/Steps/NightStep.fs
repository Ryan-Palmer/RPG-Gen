/// Events in the night (#338, docs/design/night-events.md), in the plot step after a turn page: the act's are written once,
/// those the party has done enough for are marked ready, so is one that its page left out (#437), and a visitor goes home once the party has gone on.
module RPGGen.Engine.NightStep

open System.Threading
open System.Threading.Tasks
open RPGGen.Core

/// The events, and the problem of a failed draft for the log. An act whose draft failed has no such events: it is not
/// asked for again.
let step (writer: ArcStep.ArcWriter) (pages: Page list) (ct: CancellationToken) : Task<Event list * string option> =
    task {
        let world = Evolve.ofPages pages

        let! written, problem =
            match Night.unwritten world with
            | None -> Task.FromResult([], None)
            | Some(arc, act) ->
                task {
                    let arc = PlayersView.arcAsMet pages world arc
                    let writer = ArcStep.unnamed writer world act.Number
                    let afters = Night.afters pages world arc act
                    let people = Night.people world arc act

                    let! drafted =
                        if afters.IsEmpty then
                            Task.FromResult(Ok [])
                        else
                            ArcStep.twice
                                (writer.Nights (List.map fst afters) (people |> List.map _.Name))
                                (Night.ofDraft world arc act afters)
                                (NightPrompts.nightsUser world pages arc act (List.map fst afters) people)
                                ct

                    return
                        match drafted with
                        | Ok nights -> [ NightsWritten(act.Number, nights) ], None
                        | Error error -> [ NightsWritten(act.Number, []) ], Some $"the events in the night: {error}"
                }

        let ready = Night.ready pages (Evolve.fold world written) @ Night.missed pages world
        return written @ ready @ Night.home pages world, problem
    }
