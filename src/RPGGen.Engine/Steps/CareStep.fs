/// Paid care that nobody asked for is not given (#585, docs/design/unasked.md).
module RPGGen.Engine.CareStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// The last page, whole: the offer may stand anywhere on it.
let private lastPage (pages: Page list) = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""

/// Do the player's words ask for this care? The odds in each order, and the calls. `before`: the last page. `isAgain`: this
/// healer tended this wound on one of the last two pages (#617).
let askAfter (engine: Engine) (world: World) (isAgain: bool) (before: string) (input: string) healer patient ct =
    task {
        let name = World.characterName world
        let question = if isAgain then QuestionPrompts.careAgainQuestion else QuestionPrompts.careQuestion

        let! answers =
            askClosed
                engine
                "carecheck"
                QuestionPrompts.careRule
                Care.answers
                Care.isUnasked
                (question (name (Id.ofHealer healer)) (name patient) before input)
                QuestionPrompts.yesNoOrders
                ct

        return List.map fst answers, List.map snd answers
    }

/// A dying hero may have help that nobody asked for: a gold is little for a life.
let private isDown (world: World) patient =
    world.Characters.TryFind patient |> Option.exists (fun hero -> hero.Life <> Alive)

/// The answer with the line that this care is not given.
let tellUntended (world: World) (pages: Page list) (healer, patient) answer =
    let name = World.characterName world

    Settle.telling
        (if Care.isRecent pages healer patient then
             $"But {name healer} does nothing more for {name patient}'s wound now, and takes no more coin."
         else
             $"But {name healer} does not tend {name patient}'s wound, and takes no coin for it.")
        answer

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
                            let! odds, calls =
                                askAfter
                                    engine
                                    world
                                    (Care.isRecent pages (Id.ofHealer healer) patient)
                                    (lastPage pages)
                                    input
                                    healer
                                    patient
                                    ct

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

            // The price of a thing that comes, which was the care's sum too (gold-01, docs/design/bought-unpaid.md): the line plainly pays it.
            let price =
                let person who = World.tryCharacter who world

                let isBought =
                    ops
                    |> List.exists (function
                        | CreateItem spec -> (TypedDeal.memberAt world spec.Destination).IsSome
                        | TransferItem(id, toward) ->
                            (TypedDeal.memberAt world toward).IsSome
                            && World.tryItem id world
                               |> Option.exists (fun item -> not (Rulings.isHeldByParty world item))
                        | _ -> false)

                ops
                |> List.tryPick (function
                    | TendWound(healer, patient, payer, price) when
                        isBought && List.contains (Id.ofHealer healer, patient) untended
                        ->
                        match person payer, person (Id.ofHealer healer) with
                        | Some hero, Some trader when CoinKept.isPlainlyPaid hero trader price input ->
                            Some [ ChangeGold(payer, -price); ChangeGold(trader.Id, price) ]
                        | _ -> None
                    | _ -> None)
                |> Option.defaultValue []

            let kept =
                { resolution with
                    Ops = (judged |> List.choose fst |> List.filter (isOfCare >> not)) @ price }

            let told = untended |> List.fold (fun answer care -> tellUntended world pages care answer) kept

            return told, List.collect snd judged
    }
