/// A job that is over is paid once in the whole story (#334, docs/design/jobs-in-play.md section 4p). Once its quest has ended,
/// no coin goes between the one who asked and the party for it: none is given or promised again, whatever the sum, and none
/// is taken back. A job that failed pays nothing (Ryan: "No pay"). Coin for something else goes as before: a thing sold, another promise or
/// quest, a price, and whatever somebody else gives.
module RPGGen.Core.JobClosed

open System.Text.RegularExpressions

type Pay =
    | Paid
    /// Still promised: the promise pays it.
    | Owed
    /// Done, and no pay was ever offered: coin between them is a gift, as with anybody.
    | Free
    | Nothing

/// A job whose quest is over.
type Closed =
    { Job: Hook
      Quest: QuestId
      Asker: CharacterId
      Pay: Pay }

let private closed (world: World) : Closed list =
    world.Hooks
    |> List.choose (fun hook ->
        match hook.Holder, hook.Taken with
        | ContactPerson who, Some(quest, _) when hook.Place.IsSome ->
            World.tryQuest quest world
            |> Option.bind (fun quest ->
                match quest.Status with
                | Active -> None
                | Failed _ -> Some Nothing
                | Completed _ when JobPayment.isOwed world who hook -> Some Owed
                | Completed _ when hook.Pay.IsUnpaid -> Some Free
                | Completed _ -> Some Paid)
            |> Option.map (fun pay ->
                { Job = hook
                  Quest = quest
                  Asker = who
                  Pay = pay })
        | _ -> None)

let private isDealing (person: Character) = person.Life <> Dead && person.Attitude <> Hostile

/// The jobs that are over and settled, whose asker is one of `people`. An enemy may still owe the pay (`JobPayment.after`), and what they
/// part with is no pay, nor is what comes from the dead: it is found.
let settledWith (world: World) (people: Character list) : Closed list =
    closed world
    |> List.filter (fun job ->
        not job.Pay.IsOwed
        && people |> List.exists (fun person -> person.Id = job.Asker && isDealing person))

/// Words with which the party itself parts with coin: a price, a gift, a bet. "Give us our pay" is none.
let private parting =
    Regex(
        @"\b(?:(?:give|hand|return|offer|slip|press|push)(?:s|es|ing)?\s+(?!(?:us|me|our|my)\b)(?:[\w'’-]+\s+){0,6}(?:back|coins?|gold|silver|money|pay|purse|reward)\b|keep\s+(?:your|the)\s+(?:coins?|gold|silver|money|pay|purse|reward)|buy(?:s|ing)?|bought|rent(?:s|ing)?|hir(?:e|es|ing)|pay(?:s|ing)?\s+(?:for|her|him|them|the)\b|tip(?:s|ping)?|bet(?:s|ting)?|wager(?:s|ing)?|donat(?:e|es|ing)|refund(?:s|ing)?|order(?:s|ing)?)",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private owing =
    Regex(@"\b(?:repa(?:y|id)\w*|debts?|owe[sd]?|owing)\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// The op gives a member something other than coin, so coin that goes may be its price.
let private isBought (world: World) (op: Op) =
    let isMember target =
        Denials.holderOf world Set.empty target |> Option.exists (fun who -> List.contains who world.Party)

    match op with
    | CreateItem { Destination = Destination target
                   Category = category } -> category <> ItemCategory.Treasure && isMember target
    | TransferItem(_, Destination target) -> isMember target
    | TendWound _ -> true
    | _ -> false

let private paidOnce =
    "the job is over and has been paid: nobody pays or promises coin for it again. Leave this out, and write the Beat, the Reply and the Summary anew, so that the one who asked answers in words only"

let private noPay =
    "the party did not do the job, so the one who asked pays nothing and promises nothing, not even for their trouble. Leave this out, and write the Beat, the Reply and the Summary anew, without any coin"

let private notBack =
    "nobody takes back what they paid for a job. Leave this out, and write the Beat, the Reply and the Summary anew, without it"

let private owed =
    "this is the pay that is still owed for the job: pay it with KeepPromise, and give no coin beside it"

/// Did these rules refuse the op?
let isRefusal (refused: Rejection) =
    refused.Errors |> List.exists (fun error -> List.contains error [ paidOnce; noPay; notBack; owed ])

/// The coin and the promises of an answer that a job which is over does not call for, by position, each with its reason. `accepted`: as
/// `Promises.duplicates` takes them; `after`: the world after them all.
let refused (denials: Denials.Denials) (accepted: (int * Op * World) list) (after: World) : (int * string) list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let ops = accepted |> List.map (fun (_, op, _) -> op)
        let isMember (world: World) who = List.contains who world.Party

        // A job that this answer completes is paid by code (`JobPaid`); one that it fails pays nothing at once.
        let isOver (job: Closed) =
            not job.Pay.IsFree
            && (job.Pay.IsNothing || World.tryQuest job.Quest start |> Option.exists _.Status.IsCompleted)

        let jobs = closed after |> List.filter isOver
        let people = World.present start @ World.present after |> List.distinctBy _.Id

        let ofJob (job: Closed) =
            let sum = SideQuests.gold start job.Job.Pay

            /// The coin that `JobCoin` gives to this job.
            let pay =
                let moves =
                    JobAnswer.moves
                        (JobPayment.isPayOf job.Asker job.Job)
                        [ job.Quest ]
                        [ job.Asker ]
                        people
                        denials.Said
                        denials.WonByHand
                        (Denials.withoutPay denials accepted)
                        after
                    |> JobCoin.searched denials.Said

                // The sum alone shows nothing here: it would refuse such a find for the rest of the story.
                if JobCoin.mayBeOf after job.Asker (JobCoin.isShownIn after job.Asker ops) 0 moves denials.Said then
                    JobCoin.ofJob sum 0 moves |> List.map _.At
                else
                    []

            let isHere (world: World) =
                World.present world |> List.exists (fun person -> person.Id = job.Asker && isDealing person)

            let gone =
                accepted
                |> List.sumBy (function
                    | _, ChangeGold(who, gold), world when gold < 0 && isMember world who && isHere world ->
                        -(int64 gold)
                    // What another hero or somebody else gets is not the asker's.
                    | _, ChangeGold(who, gold), _ when gold > 0 && who <> job.Asker -> -(int64 gold)
                    | _ -> 0L)

            /// "Mira pays Wend", "settles her debt".
            let isPaying =
                owing.IsMatch denials.Said
                || World.tryCharacter job.Asker start
                   |> Option.exists (fun asker ->
                       let names =
                           Text.words asker.Name
                           |> Seq.filter (fun word -> word.Length > 2)
                           |> Seq.map Regex.Escape
                           |> String.concat "|"

                       names <> ""
                       && Regex.IsMatch(
                           denials.Said,
                           $@"\bpay(?:s|ing)?\s+(?:[\w'’-]+\s+){{0,2}}(?:{names})\b",
                           RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
                       ))

            let isTakenBack =
                // Half the pay or more: a drink or a bed costs less.
                gone > 0L
                // Coin that the party spends is no coin to a companion.
                && not (isMember after job.Asker)
                && sum > 0
                && gone * 2L >= int64 sum
                && not (parting.IsMatch denials.Said || isPaying)
                && not (accepted |> List.exists (fun (_, op, world) -> isBought world op))

            accepted
            |> List.choose (fun (index, op, world) ->
                if not (isHere world) then
                    None
                else
                    match op with
                    | ChangeGold(who, gold) when gold < 0 && isMember world who && isTakenBack -> Some(index, notBack)
                    | PromiseReward(who, gold, None, _) when
                        who = job.Asker && gold > 0 && not (ops |> List.exists _.IsStartQuest)
                        ->
                        Some(index, (if job.Pay.IsNothing then noPay else paidOnce))
                    | _ when List.contains index pay ->
                        Some(
                            index,
                            match job.Pay with
                            | Paid
                            | Free -> paidOnce
                            | Owed -> owed
                            | Nothing -> noPay
                        )
                    | _ -> None)

        jobs |> List.collect ofJob |> List.distinctBy fst

/// Coin that the rules refused to give a hero, and a repair turns round: the hero pays it, or the giver gets it. `refused`: what
/// they refused. Not when another hero gets it: that is a share, put right. `party`: the heroes.
let withoutTurnedBack (party: CharacterId list) (refused: Op list) (ops: Op list) : Op list =
    let isHero who = List.contains who party

    let isShare who gold =
        ops
        |> List.exists (function
            | ChangeGold(other, given) -> other <> who && isHero other && given = -gold
            | _ -> false)

    ops
    |> List.filter (function
        | ChangeGold(who, gold) when gold < 0 || not (isHero who) ->
            not (List.contains (ChangeGold(who, -gold)) refused) || gold < 0 && isShare who gold
        | _ -> true)
