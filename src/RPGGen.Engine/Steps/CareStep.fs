/// Paid care that nobody asked for is not given (#585, docs/design/unasked.md).
module RPGGen.Engine.CareStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// The end of the last page: enough to hold an offer made there.
let private ending (pages: Page list) =
    match List.tryLast pages with
    | Some page when page.Narration.Length > 400 -> page.Narration.Substring(page.Narration.Length - 400)
    | Some page -> page.Narration
    | None -> ""

/// Do the player's words ask for this care? The odds in each order, and the calls. `before`: the end of the last page.
let askAfter (engine: Engine) (world: World) (before: string) (input: string) healer patient ct =
    task {
        let name = World.characterName world

        let! answers =
            askClosed
                engine
                "carecheck"
                QuestionPrompts.careRule
                Care.answers
                Care.isUnasked
                (QuestionPrompts.careQuestion (name (Id.ofHealer healer)) (name patient) before input)
                QuestionPrompts.yesNoOrders
                ct

        return List.map fst answers, List.map snd answers
    }

/// A dying hero may have help that nobody asked for: a gold is little for a life.
let private isDown (world: World) patient =
    world.Characters.TryFind patient |> Option.exists (fun hero -> hero.Life <> Alive)

/// The answer without the paid care that the player's words do not ask for, its price written a second time too, and the line
/// that tells the page so.
/// `answer`: what the person asked on this page said. A healer who said yes gives the care, and nothing is asked.
let judge (engine: Engine) (world: World) pages (answer: Asked.Answer option) input (resolution: Resolution) ct =
    task {
        let ops = resolution.Ops

        let isGranted healer =
            answer |> Option.exists (fun answer -> answer.Yes && answer.Ask.Person = Id.ofHealer healer)

        let isAsked =
            function
            | TendWound(healer, patient, _, _) -> not (isDown world patient || isGranted healer)
            | _ -> false

        if not (ops |> List.exists isAsked) then
            return resolution, []
        else
            let! judged =
                Care.once ops
                |> inOrder (fun op ->
                    task {
                        match op with
                        | TendWound(healer, patient, _, _) when isAsked op ->
                            let! odds, calls = askAfter engine world (ending pages) input healer patient ct
                            let isUnasked = Care.isUnasked odds

                            return
                                (if isUnasked then None else Some op),
                                calls @ [ marker "careasked" ] @ markers "careunasked" (if isUnasked then 1 else 0)
                        | _ -> return Some op, []
                    })

            // The care that goes, with a `Heal` that tells of it too.
            let untended =
                List.zip (Care.once ops) judged
                |> List.choose (function
                    | TendWound(healer, patient, _, _), (None, _) -> Some(Id.ofHealer healer, patient)
                    | _ -> None)

            let name = World.characterName world

            let isOfCare op =
                match op with
                | Heal(who, reason, _) ->
                    untended
                    |> List.exists (fun (healer, patient) ->
                        who = patient && Cues.namesSomeone (name healer) (Id.character healer) reason)
                | _ -> false

            let kept =
                { resolution with
                    Ops = judged |> List.choose fst |> List.filter (isOfCare >> not) }

            let told =
                untended
                |> List.fold
                    (fun answer (healer, patient) ->
                        Settle.telling
                            $"But {name healer} does not tend {name patient}'s wound, and takes no coin for it."
                            answer)
                    kept

            return told, List.collect snd judged
    }
