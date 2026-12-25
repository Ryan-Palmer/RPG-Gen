/// Behind a page (#380, docs/design/earned-shown.md): a proof of a truth that the party has earned where nobody can tell it.
/// Not in play yet: the plot step does not call it.
module RPGGen.Engine.ProofStep

open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Core.Proofs
open RPGGen.Engine.Shared

/// The writer's agent.
let agent client = Llm.agent client "proofwriter" ProofPrompts.writer 0.7f

type Calls =
    {
        /// One proof: the schema and the request.
        Write: string -> string -> CancellationToken -> Task<Result<Proof, string>>
        /// One closed question: its name, rule and wording.
        Odds: string -> string -> string -> CancellationToken -> Task<Map<string, float> option>
    }

let calls (engine: Engine) (writer: Llm.Agent) : Calls =
    { Write =
        fun schema prompt ct ->
            task {
                let! answer, _ = tryJson<Proof> writer "proof" schema prompt ct
                return answer |> Result.mapError firstLine
            }
      Odds =
        fun name rule question ct ->
            task {
                let! odds, _ = askSecretOdds engine name rule question [ "YES"; "NO" ] ct
                return odds
            } }

/// What came of it: the proof, if one held, and each try with what was wrong with it.
type Outcome =
    { Proof: Proof option
      Tries: (Result<Proof, string> * string option) list }

/// Two tries at most. A truth that nothing there can show has no second one.
let private tries = 2

let private isYes (calls: Calls) name rule (question: string list -> string) ct =
    task {
        let! answers =
            QuestionPrompts.yesNoOrders
            |> untilShort Notebook.yes (fun order ->
                task {
                    let! odds = calls.Odds name rule (question order) ct
                    return odds, ()
                })

        return answers |> List.map fst |> Notebook.yes
    }

/// What is wrong with a proof: code first, then the two questions.
let private fault (calls: Calls) (moment: Moment) (proof: Proof) ct =
    task {
        match problem moment proof with
        | Some problem -> return Some problem
        | None ->
            let! shows =
                isYes calls "proofshowscheck" ProofPrompts.showsRule (ProofPrompts.showsQuestion moment proof) ct

            if not shows then
                return Some "a reader would not know the whole truth from it"
            else
                let! fits =
                    isYes calls "prooffitscheck" ProofPrompts.fitsRule (ProofPrompts.fitsQuestion moment proof) ct

                return if fits then None else Some "it could not be there, by the last page"
    }

let write (calls: Calls) (moment: Moment) (ct: CancellationToken) : Task<Outcome> =
    let schema = Schema.proof (places moment)

    let rec next (before: (Result<Proof, string> * string option) list) =
        task {
            let refused =
                match before with
                | (Ok proof, Some problem) :: _ -> Some(proof, problem)
                | _ -> None

            let! answer = calls.Write schema (ProofPrompts.user moment refused) ct

            match answer with
            | Ok proof when proof.Where = nowhere ->
                return
                    { Proof = None
                      Tries = List.rev ((answer, Some "nothing there can show it") :: before) }
            | Ok proof ->
                let! fault = fault calls moment proof ct
                let done' = (answer, fault) :: before

                match fault with
                | None ->
                    return
                        { Proof = Some proof
                          Tries = List.rev done' }
                | Some _ when done'.Length < tries -> return! next done'
                | Some _ -> return { Proof = None; Tries = List.rev done' }
            | Error error ->
                let done' = (answer, Some error) :: before

                if done'.Length < tries then return! next done' else return { Proof = None; Tries = List.rev done' }
        }

    next []
