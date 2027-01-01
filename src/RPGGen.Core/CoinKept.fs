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

/// Words for paying together, with nobody's part said.
let private sharing =
    Regex(
        @"\b(?:together|between (?:us|them)|hal(?:f|ves) each|(?:go|goes|going) halves|splits?|splitting|chips? in|pools?|pooling|shares? the (?:cost|price))\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private buying =
    @"(?:buys?|pays?|purchase|splits?|shares?|chips?|pools?|puts?|counts?|hands?|covers?|gives?|lays?)\b"

/// Two heroes who pay this sum together (docs/design/bought-unpaid.md): the part of each as the line says it ("Mira counts out twenty and Bram
/// puts in the other thirty"), where the parts make the sum; else, where the line has both pay and names no parts, half each, the odd coin
/// from the one named first. Nobody's part is guessed: None when the line says neither.
let parts (heroes: Character list) (gold: int) (input: string) : (Character * int) list option =
    let flags = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    let firstName (hero: Character) = Regex.Escape((hero.Name.Split ' ')[0])

    let named =
        heroes
        |> List.choose (fun hero ->
            let found = Regex.Match(input, $@"\b{firstName hero}\b", flags)
            if found.Success then Some(hero, found.Index) else None)
        |> List.sortBy snd
        |> List.map fst

    /// Who the clause is about: the hero named in it, or "I", who is the other of the two.
    let subject (clause: string) =
        match named |> List.filter (fun hero -> Regex.IsMatch(clause, $@"\b{firstName hero}\b", flags)) with
        | [ one ] -> Some one
        | [] when heroes.Length = 2 && Regex.IsMatch(clause, @"\bI\b") ->
            match named with
            | [ other ] -> heroes |> List.tryFind (fun hero -> hero.Id <> other.Id)
            | _ -> None
        | _ -> None

    let said =
        Regex.Split(input, @"[.!;,]|\band\b|\bbut\b|\bwhile\b|\bthen\b", flags)
        |> List.ofArray
        |> List.choose (fun clause ->
            subject clause
            |> Option.bind (fun hero ->
                let number = Regex.Match(clause, $@"\b{Text.number}\b", flags)

                if number.Success then
                    Text.numberOf number.Value |> Option.map (fun part -> hero, Some part)
                elif Regex.IsMatch(clause, @"\b(?:the rest|the remainder|what is left)\b", flags) then
                    Some(hero, None)
                else
                    None))

    let told = said |> List.sumBy (snd >> Option.defaultValue 0)

    let whole =
        match said |> List.filter (snd >> Option.isNone) with
        | [] -> said |> List.map (fun (hero, part) -> hero, defaultArg part 0)
        | [ _ ] -> said |> List.map (fun (hero, part) -> hero, defaultArg part (gold - told))
        | _ -> []

    let isBoth =
        match named with
        | [ first; second ] ->
            let pair = $@"\b{firstName first}\b[^.!?;,]{{0,20}}\b(?:and|&)\s+{firstName second}"

            Regex.IsMatch(input, $@"{pair}\s+(?:\w+\s+){{0,2}}?{buying}", flags) || sharing.IsMatch input
        | _ -> sharing.IsMatch input && Regex.IsMatch(input, @"\b(?:we|they|both|us)\b", flags)

    match whole with
    | [ (one, part); (other, rest) ] when one.Id <> other.Id && part > 0 && rest > 0 && part + rest = gold -> Some whole
    // Parts that do not make the sum: nobody can say whose is wrong.
    | _ :: _ :: _ -> None
    | _ when isBoth && gold > 1 ->
        match named @ (heroes |> List.filter (fun hero -> not (List.contains hero named))) with
        | [ first; second ] -> Some [ first, gold - gold / 2; second, gold / 2 ]
        | _ -> None
    | _ -> None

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

    /// Whom the line plainly has pay the whole sum.
    let plain =
        match coin with
        | [ ChangeGold(who, gold) ] ->
            world.Characters.TryFind who
            |> Option.map (fun taker -> actors |> List.filter (fun actor -> isPlainlyPaid actor taker gold input))
            |> Option.defaultValue []
        | _ -> []

    /// Of several who act, the one whom the line has pay it, else the one who gets what is bought: the other stands watch.
    let payers =
        let getters =
            goods
            |> List.choose (function
                | CreateItem { Destination = Destination target }
                | TransferItem(_, Destination target) -> holder target
                | _ -> None)
            |> List.distinct

        match plain, actors, getters with
        | [ payer ], _, _ -> [ payer ]
        | _, _ :: _ :: _, [ getter ] -> actors |> List.filter (fun actor -> actor.Id = getter)
        | _ -> actors

    /// Two heroes who pay together for what comes.
    let together =
        match coin with
        | [ ChangeGold(_, gold) ] when gold > 0 && not goods.IsEmpty ->
            World.heroes world
            |> List.filter (fun hero -> isHero hero && hero.Location = world.PartyLocation)
            |> fun heroes -> parts heroes gold input
        | _ -> None

    let shares gold =
        match plain, together, payers with
        | [ payer ], _, _ -> [ payer, gold ]
        | _, Some shares, _ -> shares
        | _, None, [ payer ] -> [ payer, gold ]
        | _ -> []

    match
        coin,
        (match coin with
         | [ ChangeGold(_, gold) ] -> shares gold
         | _ -> [])
    with
    | [ ChangeGold(who, gold) ], ((payer, _) :: _ as shares) when
        gold > 0
        && goods |> List.forall (isBoughtOf who)
        // What they cannot pay for they do not get, and coin that the words plainly pay is not made from nothing: the rules refuse both.
        && (gold <= payer.Purse
            || not goods.IsEmpty
            || world.Characters.TryFind who |> Option.exists (fun taker -> isPlainlyPaid payer taker gold input))
        && shares |> List.forall (fst >> isHero)
        && world.Characters.TryFind who |> Option.exists isTaker
        && not (hasPaid gold)
        && world.Combat.IsNone
        && world.Ransom.IsNone
        ->
        Some(shares, ops @ (shares |> List.map (fun (hero, part) -> ChangeGold(hero.Id, -part))))
    | _ -> None

let isGone (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold answers "GONE" odds

let isKept (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold answers "KEEP" odds
