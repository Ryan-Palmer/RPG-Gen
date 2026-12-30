/// Which job is told on this page, and by whom (#334, docs/design/jobs-in-play.md section 4i): decided before the dice. Code
/// reads whom the words are put to; only when they name nobody who has a job is the model asked whether they look for work.
module RPGGen.Engine.JobTelling

open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine.Shared

type Outcome =
    {
        Offer: JobOffer.Offer option
        /// The calls, and the counts as markers (`workasked`, `worktold`).
        Calls: Llm.CallRecord list
    }

let nothing = { Offer = None; Calls = [] }

let private words = [ "YES"; "NO" ]

/// A yes in both orders; any doubt is a no, so that no job is pushed on a party that asked for none.
let looks (odds: Map<string, float> option list) = Odds.allAtLeast Notebook.threshold words "YES" odds

/// Do the player's words look for work? The odds in each order asked, and the calls.
let askWork (engine: Engine) (party: string list) (input: string) ct =
    askClosed
        engine
        "workcheck"
        WorkPrompts.rule
        words
        looks
        (WorkPrompts.question party input)
        QuestionPrompts.yesNoOrders
        ct

/// Whoever is asked for a thing of theirs, or what something costs (#490), answers that, and nobody tells of a job on the page.
let private isBusy (asked: AskPerson.Outcome) (offer: JobOffer.Offer) =
    match asked.Answer with
    | _ when asked.Price |> Option.exists (fun price -> price.Of = Some offer.Asker.Id) -> true
    | Some { Ask = { Person = who
                     Favour = Asked.Favour.Thing _ } } -> who <> offer.Asker.Id
    | _ -> false

/// The job this page tells. `world`: before the page.
let find
    (engine: Engine)
    (world: World)
    (pages: Page list)
    (input: string)
    (actions: PlannedAction list)
    (asked: AskPerson.Outcome)
    ct
    =
    task {
        let offers = JobOffer.untold world pages.Length

        if offers.IsEmpty || not (JobOffer.isTalk actions) then
            return nothing
        else
            let players = PlayersView.world pages world

            let! offer, calls =
                match JobOffer.asked players (Asked.company players) offers input with
                | JobOffer.Of offer -> Task.FromResult(Some offer, [])
                | JobOffer.Perhaps named ->
                    task {
                        // Named, but maybe only spoken of: the question of #379, about them alone.
                        let! spoken, _, calls =
                            SideQuestions.spokenTo
                                false
                                (askOdds engine "spokencheck")
                                world
                                pages
                                input
                                (named |> List.map _.Asker)
                                ct

                        return (if spoken.IsEmpty then None else List.tryHead named), calls
                    }
                // Somebody here has told a job and waits for the party's answer: these words are for them (#553).
                | JobOffer.NoOne when not (JobPayment.onOffer world).IsEmpty && not (JobOffer.maySeekOther input) ->
                    Task.FromResult(None, [])
                | JobOffer.NoOne ->
                    task {
                        let! answers = askWork engine (world.Party |> List.map (Slice.name world)) input ct

                        return
                            (if answers |> List.map fst |> looks then List.tryHead offers else None),
                            (answers |> List.map snd) @ [ marker "workasked" ]
                    }

            let offer = offer |> Option.filter (isBusy asked >> not)

            return
                { Offer = offer
                  Calls = calls @ markers "worktold" (if offer.IsSome then 1 else 0) }
    }

/// The person's yes or no to a deed or a reward gives way to the job they tell.
let answerBeside (telling: JobOffer.Offer option) (answer: Asked.Answer option) =
    match telling, answer with
    | Some _, Some { Ask = { Favour = Asked.Favour.Thing _ } } -> answer
    | Some _, _ -> None
    | None, _ -> answer
