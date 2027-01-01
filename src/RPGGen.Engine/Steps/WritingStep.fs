/// What the writings say that a hero reads on this page (docs/design/paper-read.md): asked for once, and a fact of the log from then on.
module RPGGen.Engine.WritingStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// The most letters of what a writing says.
let private longest = 400

let private tidy (text: string) =
    let text = text.Replace('\n', ' ').Trim()

    if text.Length <= longest then
        text
    else
        let cut = text[.. longest - 1]

        match cut.LastIndexOf ". " with
        | -1 -> cut.TrimEnd() + "…"
        | stop -> cut[..stop]

/// The events, and the calls. A call that fails leaves the page as it was without this step.
let read (engine: Engine) (pages: Page list) (input: string) (mechanics: Mechanics.Outcome) (before: World) ct =
    task {
        let unread =
            Writings.onPage before pages input mechanics.Played
            |> List.filter (fun (reading, isRead) -> isRead && (Writings.known before reading).IsNone)
            |> List.map fst

        let! answers =
            unread
            |> inOrder (fun reading ->
                task {
                    use _ = Telemetry.span "writing"

                    let! answer, call =
                        tryJson<Schema.WritingDraft>
                            engine.WritingWriter
                            "writing"
                            Schema.writing
                            (WritingPrompts.user mechanics.World pages input reading)
                            ct

                    let events =
                        match answer |> Result.map (_.Says >> tidy) with
                        | Ok words when words <> "" ->
                            let name = Text.capital (Writings.name reading)
                            [ FactSet(Writings.key pages.Length reading, $"{name} says: {words}") ]
                        | _ -> []

                    return events, call
                })

        return answers |> List.collect fst, answers |> List.map snd
    }
