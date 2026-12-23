/// The page's shot line, written after its words (#371, #372, docs/design/picture-moment.md): one short call, its typed
/// answer joined into the line by code (`ShotLine.shot`). A page never fails for it.
module RPGGen.Engine.ShotStep

open System
open System.Diagnostics
open System.Threading
open RPGGen.Core
open RPGGen.Engine.Shared

/// The people a line may hold: those the players can see in `seen` (PlayersView.worldWith), the party first.
let people (seen: World) =
    PlayersView.present seen
    |> List.sortBy (fun character ->
        seen.Party |> List.tryFindIndex ((=) character.Id) |> Option.defaultValue Int32.MaxValue)

/// The answer's schema: these people, and every distance but the last page's.
let schema (people: Character list) (last: string option) =
    let offered = ShotLine.offered last

    let barred =
        ShotLine.distances
        |> List.filter (fun distance -> not (List.contains distance offered))
        |> List.map (fun distance -> typeof<ShotLine.Distance>, string distance)

    Schema.forTypeHiding<ShotLine.Draft>
        barred
        { Schema.Ids.Empty with
            Characters = people |> List.map (_.Id >> Id.character) }
    |> Schema.capTopList "People" ShotLine.maxPeople

/// The shot of a page from its words, with the call's seconds. `seen`: the world as the players see it once the page is
/// read. `last`: the page before's line. Error when there is no usable answer.
let write (engine: Engine) (seen: World) (narration: string) (last: string option) (ct: CancellationToken) =
    task {
        let clock = Stopwatch.StartNew()

        match people seen with
        | [] -> return Error "nobody to draw", 0.0
        | here ->
            use span = Telemetry.span "shot"
            let place = World.tryLocation seen.PartyLocation seen |> Option.map _.Name

            let! answer, _ =
                tryJson<ShotLine.Draft>
                    engine.ShotWriter
                    "Shot"
                    (schema here last)
                    (ShotPrompts.user narration place here)
                    ct

            let shot = answer |> Result.bind (ShotLine.shot here)

            match shot with
            | Ok shot -> span.Tag("rpggen.shot", shot.Shot)
            | Error error -> span.Fail(firstLine error)

            return shot, Math.Round(clock.Elapsed.TotalSeconds, 2)
    }
