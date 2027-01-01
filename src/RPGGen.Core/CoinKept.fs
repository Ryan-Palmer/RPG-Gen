/// Coin that does not leave a hero (#586, docs/design/typed-deal.md): "counts five gold out, thinks better of it and sweeps it
/// back". The Resolver charges them. A side question asks where the coin is at the end of the player's words, only when nothing
/// else on the page says what it went for, and a clear KEEP drops the charge.
module RPGGen.Core.CoinKept

open System.Text.RegularExpressions

let answers = [ "GONE"; "KEEP"; "UNCLEAR" ]
let orders = [ answers; List.rev answers ]

/// The hero who alone pays, and the sum, when the answer has nobody get it and nothing come for it.
let asked (world: World) (ops: Op list) (op: Op) : (Character * int) option =
    let buys other =
        match other with
        | ChangeGold _ -> other <> op
        // Theirs already: nobody gets anything.
        | TransferItem(id, Destination target) ->
            world.Items.TryFind id |> Option.map _.Holder
            <> (Denials.holderOf world Set.empty target |> Option.map HeldBy)
        | CreateItem _
        | PayPromise _
        | KeepPromise _
        | PromiseReward _
        | TendWound _
        | CompleteQuest _
        | StartQuest _ -> true
        | _ -> false

    match op with
    | ChangeGold(who, gold) when
        gold < 0
        && List.contains who world.Party
        && not (ops |> List.exists buys)
        && (ops |> List.filter ((=) op)).Length = 1
        ->
        world.Characters.TryFind who |> Option.map (fun payer -> payer, -gold)
    | _ -> None

/// This hero talked to somebody on the page and the roll was lost: an offer of theirs may have been turned down, which the player's words
/// cannot tell (rob-07).
let isTalkLost (actions: PlannedAction list) (rolls: RollResult list) (payer: CharacterId) =
    let isContest =
        actions
        |> List.exists (fun action ->
            action.Actor = payer
            && match action.Kind with
               | Contest(check, _, _) -> Menaces.isTalk check
               | _ -> false)

    rolls
    |> List.exists (function
        | Checked(who, check, _, _, false) -> who = payer && Menaces.isTalk check
        | Contested(who, _, _, _, false) -> who = payer && isContest
        | _ -> false)

/// An enemy of the party is here: coin may buy them off (`Dangers`).
let isEnemyHere (world: World) =
    world.Characters.Values
    |> Seq.exists (fun person ->
        person.Location = world.PartyLocation
        && person.Attitude = Hostile
        && person.Life = Alive
        && not (List.contains person.Id world.Party))

/// "They share their rations" is a meal and no money (evening 9), though a job's share is pay.
let private shared = Regex(@"\bshares?\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// "Each pays 1 gold for the comforts of the road", at a camp: coin that heroes lose to nobody, for nothing, and that neither the player's
/// words nor the page (`told`) speak of, stays with them. Coin that the words do speak of is for the questions. Not in front of an enemy: it may
/// be what buys them off (`Dangers`).
let withoutUntold (world: World) (said: string) (told: string) (ops: Op list) =
    let isLost op =
        match op with
        | ChangeGold(who, gold) -> gold < 0 && List.contains who world.Party
        | _ -> false

    let isFor op =
        not (isLost op)
        && (Sales.exchanges op
            || op.IsPayPromise
            || op.IsKeepPromise
            || op.IsPromiseReward
            || op.IsTendWound
            || op.IsCompleteQuest
            || op.IsStartQuest)

    if
        ops |> List.exists isLost
        && not (isEnemyHere world)
        && not (ops |> List.exists isFor)
        && not (JobCoin.isTold (shared.Replace($"{said} {told}", " ")))
    then
        ops |> List.filter (isLost >> not)
    else
        ops

/// Words that hand coin over now, just after the one who pays. "I put five gold in your hand yesterday", "offers", "if" and "promises him five gold" do not.
let private handing =
    @"(?:\w+ly\s+)?(?:counts?|gives?|hands?|pays?|puts?|press(?:es)?|slips?|lays?|toss(?:es)?|drops?|passes)\b"

let private notNow =
    Regex(
        @"\?|n['’]t\b|\b(?:not|never|if|unless|until|when|once|would|will|could|might|yesterday|earlier|already|before|ago|later|tomorrow|back|offer\w*|promis\w*|pretend\w*|tr(?:y|ies)|wants?|refus\w*|asks?|counted|gave|paid)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The line may take the coin back further on: "thinks better of it and sweeps it back". That is for the question.
let private takenBack =
    Regex(
        @"\b(?:back|thinks?\s+better|mind|instead|keeps?|pockets?|snatch\w*|sweeps?)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The player's own line pays this sum to this person, in one clause: "Mira counts five gold into Pell's hand and promises her a slice
/// too". Nobody need be asked where the coin is (docs/design/one-job-thing.md).
let isPlainlyPaid (payer: Character) (taker: Character) (gold: int) (input: string) =
    let names =
        payer.Name :: List.ofArray (payer.Name.Split ' ') @ [ "I"; "we" ]
        |> List.map Regex.Escape
        |> String.concat "|"

    not (takenBack.IsMatch input)
    && Regex.Split(input, @"[.!;,]|\band\b|\bbut\b")
       |> Array.exists (fun clause ->
           Regex.IsMatch(
               clause,
               $@"\b(?:{names})\s+{handing}",
               RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
           )
           && not (notNow.IsMatch clause)
           && Text.sums clause = Set.singleton gold
           && Cues.namesSomeone taker.Name (Id.character taker.Id) clause)

/// The only coin of the answer comes to somebody who is no hero, and nobody pays it: "he lays a gold piece on the bar", or a thing comes to the
/// party for it, which would then be free. The hero who alone acts on the page and may have given it, and the answer with their side written. Not when a hero paid that sum on the last two pages (`pages`): the
/// other half may come late. Coin that somebody else pays is not asked about: `BothSides` refuses
/// it, for the repair to write both sides (a wager that the hero wins).
let oneSided (world: World) (pages: Page list) (actions: PlannedAction list) (input: string) (ops: Op list) =
    let isIn (person: Character) = List.contains person.Id world.Party
    let isHero (person: Character) = isIn person && person.Joined.IsNone && not (World.isAnimal person)

    let isTaker (person: Character) =
        not (isHero person)
        && not (World.isAnimal person)
        && (isIn person || person.Location = world.PartyLocation)

    let actors =
        actions
        |> List.map _.Actor
        |> List.distinct
        |> List.choose world.Characters.TryFind
        |> List.filter isIn

    let hasPaid gold =
        pages
        |> List.skip (max 0 (pages.Length - 2))
        |> List.collect Evolve.pageEvents
        |> List.exists (function
            | GoldChanged(who, paid) -> paid = -gold && List.contains who world.Party
            | _ -> false)

    let holder place = Denials.holderOf world Set.empty place
    let isMember who = List.contains who world.Party

    /// What moves within the party, or stays where it is, is not what the coin is for.
    let isWithin =
        function
        | TransferItem(id, Destination target) ->
            holder (Id.item id) |> Option.exists isMember && holder target |> Option.exists isMember
        | _ -> false

    let coin, goods =
        ops
        |> List.filter (fun op -> (Sales.exchanges op || op.IsKeepPromise || op.IsCompleteQuest) && not (isWithin op))
        |> List.partition _.IsChangeGold

    let isBoughtOf seller =
        function
        | CreateItem { Destination = Destination target } -> holder target |> Option.exists isMember
        | TransferItem(id, Destination target) ->
            holder (Id.item id) = Some seller && holder target |> Option.exists isMember
        | _ -> false

    /// Of several who act, the one who gets what is bought: the other stands watch.
    let payers =
        let getters =
            goods
            |> List.choose (function
                | CreateItem { Destination = Destination target }
                | TransferItem(_, Destination target) -> holder target
                | _ -> None)
            |> List.distinct

        match actors, getters with
        | _ :: _ :: _, [ getter ] -> actors |> List.filter (fun actor -> actor.Id = getter)
        | _ -> actors

    match coin, payers with
    | [ ChangeGold(who, gold) ], [ payer ] when
        gold > 0
        && goods |> List.forall (isBoughtOf who)
        // What they cannot pay for they do not get, and coin that the words plainly pay is not made from nothing: the rules refuse both.
        && (gold <= payer.Purse
            || not goods.IsEmpty
            || world.Characters.TryFind who |> Option.exists (fun taker -> isPlainlyPaid payer taker gold input))
        && isHero payer
        && world.Characters.TryFind who |> Option.exists isTaker
        && not (hasPaid gold)
        && world.Combat.IsNone
        && world.Ransom.IsNone
        ->
        Some(payer, gold, ops @ [ ChangeGold(payer.Id, -gold) ])
    | _ -> None

let isGone (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold answers "GONE" odds

let isKept (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold answers "KEEP" odds
