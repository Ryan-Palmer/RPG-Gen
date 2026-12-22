/// The page's beat, shot and summary, made true where the rules refused a gain they tell of (#309,
/// docs/design/refused-gains.md): one short call, only on a page with a lost gain (`LostGains.ofPage`).
module RPGGen.Engine.AmendStep

open System.Threading
open RPGGen.Core
open RPGGen.Engine.Shared

/// The answer with its words made true, and the call. With nothing lost, the answer as it is and no call. Where the
/// call fails or leaves a field empty, code says it: `lost` after the beat and the summary, and the marker "amendfailed".
let amend
    (engine: Engine)
    (input: string)
    (lost: string list)
    (facts: string list)
    (resolution: Resolution)
    (ct: CancellationToken)
    =
    task {
        if lost.IsEmpty then
            return resolution, []
        else
            use span = Telemetry.span "amend"
            span.Tag("rpggen.lost", String.concat " " lost)

            let! drafted, call =
                tryJson<Schema.Amended>
                    engine.Amender
                    "amended"
                    Schema.amended
                    (AmendPrompts.user input resolution lost facts)
                    ct

            let written (text: string) = text.Trim() <> ""

            match drafted with
            | Ok draft when written draft.Beat && written draft.Shot && written draft.Summary ->
                span.Tag("rpggen.beat", draft.Beat)
                span.Tag("rpggen.summary", draft.Summary)

                return
                    { resolution with
                        Beat = draft.Beat
                        Summary = draft.Summary
                        Illustration =
                            { resolution.Illustration with
                                Shot = draft.Shot } },
                    [ call ]
            | _ ->
                span.Fail "the draft stays, with code's sentences"

                return
                    { resolution with
                        Beat = LostGains.toldAfter lost resolution.Beat
                        Summary = LostGains.toldAfter lost resolution.Summary },
                    [ call; marker "amendfailed" ]
    }
