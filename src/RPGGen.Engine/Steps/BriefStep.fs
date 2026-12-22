/// The quest builder's steps (#222, docs/design/quest-builder.md): one answer read, and the brief written. Code asks the
/// questions and checks the brief (Core/Brief.fs); the model answers narrow questions and fills gaps.
module RPGGen.Engine.BriefStep

open System
open System.Threading
open System.Threading.Tasks
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine.Shared

/// The builder's calls, so a fake can stand in for them. Each takes the request text.
type Builder =
    {
        /// The fit question, for an option order: the odds in each order.
        Fits: (string list -> string) -> CancellationToken -> Task<Map<string, float> option list>
        Offer: string -> CancellationToken -> Task<Result<Schema.BriefOffer, string>>
        /// The gaps it may pick from.
        Ask: Brief.Gap list -> string -> CancellationToken -> Task<Result<Schema.BriefAsk, string>>
        Write: string -> CancellationToken -> Task<Result<Brief.Draft, string>>
    }

let private run<'T> (engine: Engine) (name: string) (schema: string) (prompt: string) (ct: CancellationToken) =
    task {
        let! result, _, _ = Llm.runJson<'T> engine.QuestBuilder name schema prompt ct
        return result |> Result.mapError firstLine
    }

/// The builder's calls against the model.
let builder (engine: Engine) : Builder =
    { Fits = fun question ct -> yesNoOdds engine "fitcheck" BriefPrompts.fitRule question ct
      Offer = fun prompt ct -> run<Schema.BriefOffer> engine "offer" Schema.briefOffer prompt ct
      Ask = fun gaps prompt ct -> run<Schema.BriefAsk> engine "followup" (Schema.briefAsk gaps) prompt ct
      Write = fun prompt ct -> run<Brief.Draft> engine "brief" Schema.briefDraft prompt ct }

/// NO by this much in both orders steers the player (the notebook's threshold; not yet tuned).
let threshold = 0.8

/// What the storyteller makes of one answer. An answer that fits may have a follow-up; one that does not has an offer,
/// or none when it could not be written (the brief's writer then turns it to fantasy itself).
type Reading =
    { Odds: Map<string, float> option list
      Steered: bool
      Offer: string option
      FollowUp: Brief.Gap option }

/// No odds in either order: the model did not answer (yesNoOdds never throws), so nothing was read.
let unread = "the storyteller did not answer"

/// Read one answer. `gap`: the follow-up the words answer, so there is no other; None: the topic's own question.
let read
    (builder: Builder)
    (topic: Brief.Topic)
    (gap: Brief.Gap option)
    (words: string)
    (ct: CancellationToken)
    : Task<Result<Reading, string>> =
    let judged (odds: Map<string, float> option list) =
        task {
            let steered = Odds.allAtLeast threshold [ "YES"; "NO" ] "NO" odds

            let! offer =
                if steered then
                    task {
                        let! offered = builder.Offer (BriefPrompts.offerUser topic gap words) ct

                        return
                            offered
                            |> Option.ofResult
                            |> Option.map (_.Offer >> Notebook.tidy)
                            |> Option.filter ((<>) "")
                    }
                else
                    Task.FromResult None

            let! followUp =
                if steered || gap.IsSome then
                    Task.FromResult None
                else
                    task {
                        let gaps = Brief.gaps topic
                        let! picked = builder.Ask gaps (BriefPrompts.askUser topic words) ct

                        return
                            picked
                            |> Option.ofResult
                            |> Option.bind (fun reply -> gaps |> List.tryFind (fun gap -> string gap = reply.Ask))
                    }

            return
                { Odds = odds
                  Steered = steered
                  Offer = offer
                  FollowUp = followUp }
        }

    task {
        let! odds = builder.Fits (BriefPrompts.fitQuestion topic gap words) ct

        if odds |> List.forall _.IsNone then
            return Error unread
        else
            let! reading = judged odds
            return Ok reading
    }

/// The brief for a talk, checked by code and asked for once more with its problems.
let write (builder: Builder) (talk: Brief.Talk) (ct: CancellationToken) : Task<Result<QuestBrief, string>> =
    ArcStep.twice
        builder.Write
        (Brief.ofDraft (talk.Scale |> Option.defaultValue StoryScale.Full))
        (BriefPrompts.briefUser talk)
        ct
