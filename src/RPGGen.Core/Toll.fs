/// Gold for hostile people before a fight (#566, #586 fault 43, docs/design/robbers.md section 12): they may refuse it, but who
/// takes it lets the party go. The Resolver writes the hero's coin, the robber's coin and the peace as orders that nothing ties
/// together, so one comes without the others. Code does all of it, or none.
module RPGGen.Core.Toll

open System.Text.RegularExpressions

type Settled =
    {
        Ops: Op list
        /// The ops that are not as the Resolver wrote them.
        Changed: Op list
        Told: string
        /// The reply was written of something else: a refusal, or coin nobody has moved.
        IsReplyOld: bool
    }

let private ofGiving =
    Regex(
        @"\b(?:pay|give|hand|count|offer|surrender|toss|throw|fling|drop|slide|hold|bribe|press|leave|let (?:them|him|her) have)(?:s|es|ing)?\b",
        RegexOptions.IgnoreCase
    )

let private ofGold =
    Regex(@"\b(?:gold|coins?|purses?|money|silver|toll|bribe|pouch|payment)\b", RegexOptions.IgnoreCase)

/// An offer of the hero's own gold, told as done: not "hand over your gold", nor "gives them nothing".
let private ofOwn =
    Regex(@"\b(?:offers?|pays?|gives|hands|counts|slides|tosses|holds out|presses)\b", RegexOptions.IgnoreCase)

let private ofTheirs =
    Regex(@"\b(?:your|their|nothing|refuses?|not|never|instead of)\b|n['’]t\b", RegexOptions.IgnoreCase)

let private swaying = set [ Persuasion; Deception; Intimidation; Performance ]

/// The hero's own roll to sway: won, lost, or none.
let private swayed (skills: Set<Skill>) (who: CharacterId) (played: (PlannedAction * RollResult list) list) =
    let rolls =
        played
        |> List.filter (fun (action, _) ->
            action.Actor = who
            && (match action.Kind with
                | AbilityOrSkillCheck(_, SkillCheck skill, _)
                | Contest(SkillCheck skill, _, _) -> skills.Contains skill
                | _ -> false))
        |> List.collect snd
        |> List.choose (function
            | Checked(actor, _, _, _, isWon)
            | Contested(actor, _, _, _, isWon) when actor = who -> Some isWon
            | _ -> None)

    if rolls.IsEmpty then None else Some(List.contains true rolls)

let private hostiles (world: World) = Asked.company world |> List.filter _.Attitude.IsHostile

/// The same band: bandits and their captain ("bandit", "bandit-captain").
let private band (person: Character) = person.StatBlock |> Option.map (fun key -> (key.Split '-')[0])

/// `before`: the world before the page's mechanics. `answer`: what the person asked for a favour said (#263).
let settle
    (before: World)
    (world: World)
    (played: (PlannedAction * RollResult list) list)
    (answer: Asked.Answer option)
    (input: string)
    (ops: Op list)
    : Settled option =
    let hostiles = hostiles world
    let isHostile who = hostiles |> List.exists (fun one -> one.Id = who)
    let isOurs who = List.contains who world.Party

    let coins =
        ops
        |> List.choose (function
            | ChangeGold(who, gold) -> Some(who, gold)
            | _ -> None)

    let taken = coins |> List.filter (fun (who, gold) -> gold > 0 && isHostile who)
    let charged = coins |> List.filter (fun (who, gold) -> gold < 0 && isOurs who)

    // Goods, a promise or anybody else's coin: another thing than a bribe.
    let isOther op =
        match op with
        | ChangeGold(who, gold) -> not ((gold > 0 && isHostile who) || (gold < 0 && isOurs who))
        | _ ->
            op.IsCreateItem
            || op.IsTransferItem
            || op.IsPayPromise
            || op.IsKeepPromise
            || op.IsPromiseReward
            || op.IsCompleteQuest

    let named (person: Character) = Cues.namesSomeone person.Name (Id.character person.Id) input

    // Somebody else here may be the one who is paid.
    let isForAnother =
        taken.IsEmpty
        && Asked.company world |> List.exists (fun person -> not person.Attitude.IsHostile && named person)

    let sums = Text.sums input

    let isOffer = ofGiving.IsMatch input && (ofGold.IsMatch input || not sums.IsEmpty)

    if
        before.Combat.IsSome
        || world.Combat.IsSome
        || hostiles.IsEmpty
        || not isOffer
        || isForAnother
        || taken.Length > 1
        || ops |> List.exists isOther
    then
        None
    else
        let taker =
            taken
            |> List.tryHead
            |> Option.bind (fun (who, _) -> hostiles |> List.tryFind (fun one -> one.Id = who))
            |> Option.orElse (hostiles |> List.tryFind named)
            // The words name nobody: the band with the most people here.
            |> Option.defaultWith (fun () ->
                hostiles |> List.groupBy band |> List.map snd |> List.maxBy _.Length |> List.head)

        let sum =
            match charged, taken, Set.toList sums with
            | _ :: _, _, _ -> Some(charged |> List.sumBy (fun (_, gold) -> -gold))
            | [], (_, gold) :: _, _ -> Some gold
            | [], [], [ gold ] -> Some gold
            | _ -> None

        let heroes = Trade.party world

        let payer =
            charged
            |> List.tryHead
            |> Option.bind (fun (who, _) -> world.Characters.TryFind who)
            |> Option.orElse (heroes |> List.filter named |> List.tryHead)
            |> Option.orElse (heroes |> List.sortByDescending _.Purse |> List.tryHead)

        match payer, sum with
        | Some payer, Some sum when sum > 0 ->
            let roll = swayed swaying payer.Id played

            // Won over with an offer of a sum, though the answer moves no coin.
            let isWonOver =
                swayed (set [ Persuasion ]) payer.Id played = Some true
                && ofOwn.IsMatch input
                && not (ofTheirs.IsMatch input)

            let isRefused =
                roll = Some false
                || answer |> Option.exists (fun answer -> not answer.Yes && isHostile answer.Ask.Person)

            let isMoved = not (charged.IsEmpty && taken.IsEmpty)
            let shares = if charged.IsEmpty then [ payer.Id, -sum ] else charged

            let canPay = shares |> List.forall (fun (who, gold) -> world.Characters[who].Purse >= -gold)

            let rest = ops |> List.filter (_.IsChangeGold >> not)

            // Their own kind, who stand there with them.
            let gang = hostiles |> List.filter (fun one -> one.Id = taker.Id || band one = band taker)

            let isOfGang who = gang |> List.exists (fun one -> one.Id = who)

            let settled ops told isReplyOld =
                Some
                    { Ops = ops
                      Changed = []
                      Told = told
                      IsReplyOld = isReplyOld }

            if isMoved && (isRefused || not canPay) then
                let why =
                    if isRefused then
                        $"{taker.Name} does not take the gold"
                    else
                        $"{payer.Name} has only {payer.Purse} gold, too little to pay {Gold.words sum}"

                settled rest $"{why}: no gold changes hands." true
            elif not isRefused && canPay && (isMoved || isWonOver) then
                let calm = gang |> List.map (fun one -> SetAttitude(one.Id, Indifferent))

                let others =
                    rest
                    |> List.filter (function
                        | SetAttitude(who, _) -> not (isOfGang who)
                        | _ -> true)

                let payers = shares |> List.map (fun (who, _) -> world.Characters[who].Name) |> Names.joinAnd

                let who = gang |> List.map _.Name |> Names.joinAnd
                let lets = if gang.Length = 1 then "lets" else "let"

                settled
                    (others @ List.map ChangeGold shares @ [ ChangeGold(taker.Id, sum) ] @ calm)
                    $"{taker.Name} takes {Gold.words sum} from {payers}, and {who} {lets} the party go without a fight."
                    (not isMoved)
            else
                None
        | _ -> None
    |> Option.map (fun settled ->
        { settled with
            Changed = ops |> List.filter (fun op -> not (List.contains op settled.Ops)) })
