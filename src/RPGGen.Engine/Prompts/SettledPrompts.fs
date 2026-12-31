/// What code settled after the beat was written, told to the storyteller (#582, docs/design/told-facts.md): an order that
/// was not carried out, a use spent or given back, a reward's sum. Only on a page outside a fight, and empty on a page with
/// none of these. It says what is so in the world; why an act was refused only where the rules themselves gave the reason
/// (a use, a slot, a rest), never where a model judged the player's words (#382).
module RPGGen.Engine.SettledPrompts

open System.Text.RegularExpressions
open RPGGen.Core

/// Words that speak of coin. Without one in the player's line or the beat nobody thinks that any was paid.
let private speaksOfCoin =
    Regex(
        @"\b(coins?|gold|purses?|pouch(es)?|pay(s|ing|ment)?|paid|price|sum|reward)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private movesCoin (who: CharacterId) =
    function
    | GoldChanged(payer, _) -> payer = who
    | RansomPaid(_, _, shares)
    | RansomReturned(_, shares) -> shares |> List.exists (fun (payer, _) -> payer = who)
    | _ -> false

/// Coin that was to move and did not. A shopkeeper's own purse is bookkeeping, so only the party's count.
let private coinRefused (after: World) (events: Event list) (refused: Op list) (words: string) =
    let unpaid =
        refused
        |> List.choose (function
            | ChangeGold(who, _)
            | PayPromise(_, who, _, _) when List.contains who after.Party -> Some who
            | _ -> None)
        |> List.distinct
        |> List.filter (fun who -> events |> List.exists (movesCoin who) |> not)

    if unpaid.IsEmpty || not (speaksOfCoin.IsMatch words) then
        []
    elif after.Party |> List.exists (fun who -> events |> List.exists (movesCoin who)) then
        let names = unpaid |> List.map (Slice.name after) |> Names.joinAnd
        [ $"No coin leaves or reaches {names} on this page" ]
    else
        [ "No coin changes hands on this page: nobody pays, and nobody is paid" ]

/// A thing that was to change hands and did not, when the words name it: any other is a slip of the answer that no page
/// tells.
let private thingRefused seen (before: World) (after: World) (refused: Op list) (words: string) =
    let lower = words.ToLowerInvariant()

    refused
    |> List.choose (function
        | TransferItem(id, _) -> after.Items.TryFind id
        | _ -> None)
    |> List.distinctBy _.Id
    |> List.choose (fun item ->
        let isNamed = Slug.ofName(item.Name).Split '-' |> Array.last |> (fun word -> Cues.hasWord word lower)

        let isUnmoved = before.Items.TryFind item.Id |> Option.exists (fun was -> was.Holder = item.Holder)

        match item.Holder with
        | HeldBy holder when
            isNamed && isUnmoved && PlayersView.showsItem seen item.Id && PlayersView.showsCharacter seen holder
            ->
            Some $"{Slice.name after holder} still has the {item.Name}: it does not change hands"
        | _ -> None)

/// The party did not go where the answer had them go.
let private stayed (before: World) (after: World) (refused: Op list) =
    match after.Locations.TryFind after.PartyLocation with
    | Some place when before.PartyLocation = after.PartyLocation && refused |> List.exists _.IsMoveParty ->
        [ $"The party goes nowhere on this page: they are still at {place.Name}" ]
    | _ -> []

/// The class features whose use the player spends by an act of their own.
let private spentUse =
    [ for entry in Features.usable do
          match Features.poolName entry.Feature with
          | Some pool -> pool, entry.Name
          | None -> () ]
    |> List.groupBy fst
    // A pool that pays for several features does not say which one was used.
    |> List.choose (function
        | pool, [ _, name ] -> Some(pool, name)
        | _ -> None)
    |> Map.ofList

/// A use spent, and spell slots given back by an hour's rest. A night's rest gives everything back, and the page has the
/// night to tell.
let private uses (before: World) (after: World) (events: Event list) =
    let change (who: CharacterId) (pool: string) =
        let count (world: World) =
            World.tryCharacter who world |> Option.bind (_.Resources.TryFind(pool)) |> Option.map _.Current

        Option.map2 (-) (count after) (count before) |> Option.defaultValue 0

    if events |> List.exists _.IsLongRestEnded then
        []
    else
        events
        |> List.choose (function
            | ResourceSet(who, pool, _) when List.contains who after.Party -> Some(who, pool)
            | _ -> None)
        |> List.distinct
        |> List.choose (fun (who, pool) ->
            let name = Slice.name after who

            match spentUse.TryFind pool with
            | Some feature when change who pool < 0 -> Some $"{name} uses {feature}, and it is spent"
            | None when pool.StartsWith "spell-slots" && change who pool > 0 ->
                Some $"The rest does {name} good: the strength for a spell cast before has come back"
            | _ -> None)
        |> List.distinct

/// The coin of a promise that was paid on this page, by hero: the page leaves the sum out most often here.
let private reward (after: World) (events: Event list) =
    let gains =
        events
        |> List.choose (function
            | GoldChanged(who, gold) when gold > 0 && List.contains who after.Party -> Some(who, gold)
            | _ -> None)

    let isPaid =
        events
        |> List.exists (function
            | PromisePaid _
            | PromiseKept _ -> true
            | _ -> false)

    if not isPaid || gains.IsEmpty then
        []
    else
        let shares =
            gains
            |> List.map (fun (who, gold) -> $"{Slice.name after who} gets {Gold.words gold}")
            |> Names.joinAnd

        [ $"The reward is paid here: {shares}. Say this sum, in words" ]

/// Why the rules did not let a feature, a spell or a rest be used, without talk of rules. A reason with a number left in it
/// says only that it was not done.
let private ruleOf (reason: string) =
    let said =
        reason
        |> fun text -> Regex.Replace(text, @"has no level \d+ spell slot left", "has no strength left for it now")
        |> fun text ->
            Regex.Replace(
                text,
                @"^the party cannot take another long rest yet.*$",
                "the party gets no night's sleep: it is too soon after the last one, and lying down does nothing for them"
            )

    if Regex.IsMatch(said, @"\d") then said.Split(':')[0] else said

let private capital (text: string) = text[..0].ToUpperInvariant() + text[1..]

/// The party's features, spells and rests that Core refused. An act that a model called impossible is not told of here, nor a spell on
/// somebody whom this page has brought to the party since (#624): "not here" would be false of them.
let private ruledOut (before: World) (after: World) (played: (PlannedAction * RollResult list) list) =
    played
    |> List.choose (fun (action, rolls) ->
        let isHere (world: World) who =
            world.Characters.TryFind who |> Option.exists (fun person -> person.Location = world.PartyLocation)

        match action.Kind with
        | Cast(_, targets) when targets |> List.exists (fun who -> not (isHere before who) && isHere after who) -> None
        | UseFeature _
        | Cast _
        | TakeRest _ when
            List.contains action.Actor before.Party
            && World.tryCharacter action.Actor before |> Option.exists Sheet.canAct
            ->
            rolls
            |> List.tryPick (function
                | Refused(_, reason) -> Some(capital (ruleOf reason))
                | _ -> None)
        | _ -> None)
    |> List.distinct

/// A refusal that says whom the blow or spell was meant for is not here to be struck.
let private isNobodyThere (reason: string) =
    Targets.isNobodyHere reason
    || AttackChoice.isNobodyReason reason
    || reason.Contains "nobody here is its target"
    || reason.Contains "there is no such foe here" // claude/spells-keep-promises words it so
    || reason.Contains " is not here"
    || reason.EndsWith " is dead"

/// The attacks of heroes, by hand, weapon or magic, that code refused as nobody is there to be struck or was meant: each act with its
/// refusals. No die fell for them. Not a cut at a corpse here, which is done, nor an act of a hero who made another attack on the page.
let noAttacks (before: World) (played: (PlannedAction * RollResult list) list) =
    let isParty who = List.contains who before.Party && before.Characters.TryFind who |> Option.exists Sheet.canAct

    let isAway target =
        before.Characters.TryFind target
        |> Option.forall (fun person -> person.Location <> before.PartyLocation)

    let refused =
        played
        |> List.filter (fun (action, rolls) ->
            isParty action.Actor
            && not rolls.IsEmpty
            && rolls
               |> List.forall (function
                   | Refused(who, reason) when who = action.Actor ->
                       match action.Kind with
                       | Attack(target, _) ->
                           isAway target || Targets.isNobodyHere reason || AttackChoice.isNobodyReason reason
                       | Cast(SpellId key, _) ->
                           Spells.tryFind key |> Option.exists Spells.harms && isNobodyThere reason
                       | _ -> Targets.isNobodyHere reason || AttackChoice.isNobodyReason reason
                   | _ -> false))

    let attacks (action: PlannedAction, rolls: RollResult list) =
        (action.Kind.IsAttack || action.Kind.IsCast) && not (rolls |> List.exists _.IsRefused)

    refused
    |> List.filter (fun (action, _) ->
        not (played |> List.exists (fun other -> (fst other).Actor = action.Actor && attacks other)))

let private heroesOf (before: World) (refused: (PlannedAction * RollResult list) list) =
    refused |> List.map (fun (action, _) -> Slice.name before action.Actor) |> List.distinct

/// The acts and the dice that the Resolver is shown, without the attacks that were not made (`noAttacks`): under ACTIONS they read as
/// done, their dice line told the deed again, and the beat told it (docs/design/refused-beat.md).
let withoutRefused before (mechanics: Mechanics.Outcome) (actions: PlannedAction list) (rolls: RollResult list) =
    let refused = noAttacks before mechanics.Played
    let acts, refusals = List.map fst refused, List.collect snd refused

    actions |> List.filter (fun action -> not (List.contains action acts)),
    rolls |> List.filter (fun roll -> not (List.contains roll refusals))

/// The words that both writers read, without the refused attacks of heroes who do nothing else on the page.
let saidWithout (before: World) (mechanics: Mechanics.Outcome) (words: string) =
    let refused = noAttacks before mechanics.Played |> List.map fst

    refused
    |> List.map _.Actor
    |> List.distinct
    |> List.filter (fun hero ->
        mechanics.Played
        |> List.forall (fun (action, _) -> action.Actor <> hero || List.contains action refused))
    |> List.fold (CastChoice.withoutDeed before) words

/// What stands in their place, for the Resolver, whose beat the page follows.
let noAttackNote (before: World) (mechanics: Mechanics.Outcome) =
    match heroesOf before (noAttacks before mechanics.Played) with
    | [] -> ""
    | heroes ->
        let make = if heroes.Length = 1 then "makes" else "make"

        $"\n\nNO ATTACK IS MADE (true, whatever the player's words say): {Names.joinAnd heroes} {make} no attack on this page, by hand, weapon or magic. What it was meant for stays out of reach. The Beat tells no blow, shot or spell from them, not even as a try that fails or hits nothing: they only make ready. The rest of what the player's words ask still happens."

/// The note at the end of the storyteller's request. `words`: the player's line and the beat.
let note
    (seen: PlayersView.Seen)
    (before: World)
    (after: World)
    (events: Event list)
    (rejected: Rejection list)
    (played: (PlannedAction * RollResult list) list)
    (words: string)
    =
    let refused = rejected |> List.map _.Op
    let noAttack = noAttacks before played

    match
        ruledOut before after (played |> List.filter (fun act -> not (List.contains act noAttack)))
        @ (heroesOf before noAttack
           |> List.map (fun hero ->
               $"{hero} makes no attack on this page, by hand, weapon or magic, and what it was meant for is out of reach"))
        @ coinRefused after events refused words
        @ thingRefused seen before after refused words
        @ stayed before after refused
        @ uses before after events
        @ reward after events
    with
    | [] -> ""
    | lines ->
        let lines = lines |> List.map (fun line -> $"\n- {line}.") |> String.concat ""
        $"\n\nSETTLED (this is so, whatever the beat says; tell it in the story's own words):{lines}"
