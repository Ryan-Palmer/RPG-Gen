/// A dead one's part goes to somebody else (#486, docs/design/lost-part.md): after a page, for one event of the act in play
/// that a death took. A closed question picks who or what shows it, one call writes it anew, and Core (LostPart) checks.
module RPGGen.Engine.PartStep

open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Core.LostPart

/// The step's two calls, so that a fake can stand in for them.
type Calls =
    {
        /// The closed question and its answer words: the odds of each, None where there were none.
        Choose: string -> string list -> CancellationToken -> Task<Map<string, float> option>
        Write: string -> CancellationToken -> Task<Result<Draft, string>>
    }

let calls (engine: Shared.Engine) : Calls =
    { Choose =
        fun question words ct ->
            task {
                let! odds, _ = Shared.askSecretOdds engine "partcheck" PartPrompts.rule question words ct
                return odds
            }
      Write =
        fun prompt ct ->
            task {
                use span = Telemetry.span "arc"
                span.Tag("rpggen.call", "part")
                let! result, _, _ = Llm.runJson<Draft> engine.ArcWriter "part" Schema.part prompt ct
                return result |> Result.mapError Shared.firstLine
            } }

/// Who shows the event: the question in both orders, NONE last and then first.
let choose (calls: Calls) (world: World) (beat: Beat) (gone: CastEntry) (list: Carrier list) (ct: CancellationToken) =
    task {
        let words = List.truncate list.Length PartPrompts.words

        let! answers =
            [ list, false; List.rev list, true ]
            |> Shared.inOrder (fun (order, noneFirst) ->
                task {
                    let question = PartPrompts.choiceQuestion world beat gone order noneFirst

                    let answers = if noneFirst then PartPrompts.none :: words else words @ [ PartPrompts.none ]

                    let! odds = calls.Choose question answers ct

                    return
                        odds
                        |> Option.map (fun odds ->
                            let of' word = odds.TryFind word |> Option.defaultValue 0.0
                            List.zip order (List.map of' words), of' PartPrompts.none)
                })

        return chosen answers
    }

/// The threshold of the question whether the new event can happen, as the arc's own check of a situation has.
let private honest = 0.8

/// The event written anew, with one more try when code or a check refuses it.
let write
    (calls: Calls)
    (writer: ArcStep.ArcWriter)
    (pages: Page list)
    (beat: Beat)
    (gone: CastEntry)
    (carrier: Carrier)
    (ct: CancellationToken)
    : Task<Result<Draft, string>> =
    let world = Evolve.ofPages pages
    let prompt = PartPrompts.writeUser world pages beat gone carrier

    let once (prompt: string) =
        task {
            match! calls.Write prompt ct with
            | Error error -> return Error [ error ]
            | Ok draft ->
                match problems pages beat carrier draft with
                | [] ->
                    let! failed =
                        [ ArcStep.OnePlace, ArcPrompts.onePlaceFailed; ArcStep.Situation, ArcPrompts.situationFailed ]
                        |> Shared.inOrder (fun (check, words) ->
                            task {
                                let! ok = ArcStep.passes writer check draft.What ct
                                return if ok then None else Some $"What: {words}"
                            })

                    let! odds =
                        writer.Odds
                            "partcheck"
                            ArcPrompts.checkRule
                            (PartPrompts.honestQuestion world gone carrier draft.What)
                            ct

                    let failed =
                        if Odds.allAtLeast honest [ "YES"; "NO" ] "YES" odds then
                            failed
                        else
                            failed @ [ Some $"What: {PartPrompts.honestFailed gone carrier}" ]

                    return
                        match List.choose id failed with
                        | [] -> Ok draft
                        | failed -> Error failed
                | problems -> return Error problems
        }

    task {
        match! once prompt with
        | Ok draft -> return Ok draft
        | Error problems ->
            match! once (prompt + ArcStep.againWords problems) with
            | Ok draft -> return Ok draft
            | Error problems -> return Error(String.concat "; " problems)
    }

/// The part of one lost event after the last of `pages`: nothing when no death waits for it. Asked is answered: a failure
/// leaves the event lost. The event, and why nothing was written.
let step (calls: Calls) (writer: ArcStep.ArcWriter) (pages: Page list) (ct: CancellationToken) =
    task {
        match wanted pages with
        | None -> return [], None
        | Some(beat, gone, entry) ->
            let world = Evolve.ofPages pages
            let page = (List.last pages).Number

            let moved made =
                let beat', cast =
                    match made with
                    | Some(beat', cast) -> Some beat', cast
                    | None -> None, []

                [ PartMoved(beat.Key, gone, page, beat', cast) ]

            try
                match carriers pages beat with
                | [] -> return moved None, None
                | list ->
                    match! choose calls world beat entry list ct with
                    | None -> return moved None, None
                    | Some carrier ->
                        match! write calls writer pages beat entry carrier ct with
                        | Ok draft -> return moved (made world page beat carrier draft), None
                        | Error error -> return moved None, Some $"the lost part ({error})"
            with
            | :? System.OperationCanceledException when ct.IsCancellationRequested ->
                return raise (System.OperationCanceledException ct)
            | error -> return moved None, Some $"the lost part failed: {error.Message}"
    }
