/// What robbers ask for in a fight, and the party that pays it (#531, docs/design/robbers.md section 7): half of the
/// party's gold, asked once as the first round ends. Code moves the gold; the model only reads whether the words pay.
module RPGGen.Core.Ransom

open System.Text.RegularExpressions

/// The least sum that robbers ask for: for less they only fight.
let private least = 5

let private combat (world: World) = world.Combat |> Option.map _.Order |> Option.defaultValue []

let private foes (world: World) =
    combat world
    |> List.filter (fun one -> one.Side = FoeSide)
    |> List.choose (fun one -> world.Characters.TryFind one.Id)

let private standsHere (world: World) (one: Character) = one.Life = Alive && one.Location = world.PartyLocation

/// The robbers who still stand in the fight, in initiative order.
let gang (world: World) =
    foes world
    |> List.filter (fun foe ->
        standsHere world foe && foe.Attitude = Hostile && world.FoeAims.TryFind foe.Id = Some FoeAim.Rob)

/// The heroes here whose gold counts, the richest first.
let private purses (world: World) =
    World.heroes world
    |> List.filter (fun hero -> hero.Life <> Dead && hero.Location = world.PartyLocation && hero.Purse > 0)
    |> List.sortByDescending _.Purse

let private canPay (world: World) =
    World.heroes world |> List.exists (fun hero -> standsHere world hero && Sheet.canAct hero)

/// The way out that robbers take: one the players can see.
let private wayOut (world: World) =
    world.Locations.TryFind world.PartyLocation
    |> Option.bind (fun place ->
        place.Exits
        |> List.tryFind (fun exit -> not (exit.Tags.Contains "hidden" || exit.Tags.Contains "locked")))

/// The demand as the fight's first round ends, if there is one: by the robber worth the most XP who can talk.
let asked (world: World) =
    let gang = gang world
    let sum = (purses world |> List.sumBy _.Purse) + 1 |> fun gold -> gold / 2

    let speaker =
        gang
        |> List.filter (fun foe -> Sheet.canAct foe && Srd.talks foe.StatBlock)
        |> List.sortByDescending (fun foe -> Xp.foeXp world foe.Id)
        |> List.tryHead

    let wasPaid = foes world |> List.exists (fun foe -> world.Bribed.ContainsKey foe.Id)

    match speaker with
    | Some speaker when world.Ransom.IsNone && sum >= least && not wasPaid && canPay world && (wayOut world).IsSome ->
        [ RansomAsked(speaker.Id, sum) ]
    | _ -> []

/// The demand that the party can still meet.
let stands (world: World) =
    world.Ransom
    |> Option.filter (fun ransom ->
        not (gang world).IsEmpty && canPay world && (purses world |> List.sumBy _.Purse) >= ransom.Sum)

/// Who speaks for the robbers: the one who asked, or the next who stands.
let speaker (world: World) (ransom: RansomDemand) =
    let gang = gang world
    gang |> List.tryFind (fun foe -> foe.Id = ransom.By) |> Option.orElse (List.tryHead gang)

// ---------- a round in which the party pays ----------

let private ofThrowing =
    Regex(@"\b(?:toss|throw|fling|hurl|lob|chuck|drop)(?:s|es|ing)?\b", RegexOptions.IgnoreCase)

let private ofGold = Regex(@"\b(?:gold|coins?|purses?|money|pouch|payment)\b", RegexOptions.IgnoreCase)

let private ofHarm =
    Regex(
        @"\b(?:attack(?:s|ing)?|strik(?:es?|ing)|stab(?:s|bing)?|slash(?:es|ing)?|hit(?:s|ting)?|cut(?:s|ting)?|swing(?:s|ing)?|punch(?:es|ing)?|kick(?:s|ing)?|shoot(?:s|ing)?|charg(?:es|ing)|lung(?:es?|ing)|smash(?:es|ing)?|kill(?:s|ing)?)\b",
        RegexOptions.IgnoreCase
    )

/// Whether this hero's order is a blow, a hold, a shove or a harmful spell. An "attack" that only tosses the gold is none.
let private isBlow (world: World) (order: PlannedAction) =
    let isFoe id = combat world |> List.exists (fun one -> one.Id = id && one.Side = FoeSide)

    match order.Kind with
    | Attack(_, weapon) ->
        let namesWeapon =
            weapon |> Option.bind world.Items.TryFind |> Option.exists (Cues.namesThing order.Intent)

        namesWeapon
        || ofHarm.IsMatch order.Intent
        || not (ofThrowing.IsMatch order.Intent && ofGold.IsMatch order.Intent)
    | Contest(SkillCheck(Stealth | Persuasion | Deception | Intimidation | Insight), _, _) -> false
    | Contest(_, foe, _) -> isFoe foe
    | kind -> (harmfulCast kind).IsSome || usableOf kind |> Option.exists (fun entry -> entry.Aim = Features.Foe)

/// An act that goes on beside the paying: a spell or a feature that harms nobody, a wound tended, or leaving.
let private goesOn (order: PlannedAction) =
    match order.Kind with
    | Cast _
    | UseFeature _
    | Flee _
    | Check(_, SkillCheck Medicine, _, _, _) -> true
    | _ -> false

/// Who pays: the hero whom the player's words name, if any.
type Payer = { Named: CharacterId option }

/// The words name nobody, or it was `/pay`.
let anybody = { Named = None }

let private ofGiving =
    Regex(@"\b(?:pay|give|hand|count|offer|surrender)(?:s|ing)?\b", RegexOptions.IgnoreCase)

/// The hero who pays by the player's words: the one whom they name, and whose order gives the gold. Nobody when there are
/// two, or when the words name nobody ("we pay them"): the order reader picks a hero then.
let payer (world: World) (input: string) (orders: PlannedAction list) =
    let gives (hero: Character) =
        orders
        |> List.exists (fun order ->
            order.Actor = hero.Id
            && (ofGold.IsMatch order.Intent || ofGiving.IsMatch order.Intent || ofThrowing.IsMatch order.Intent))

    match
        World.heroes world
        |> List.filter (fun hero ->
            standsHere world hero
            && Sheet.canAct hero
            && Cues.namesSomeone hero.Name (Id.character hero.Id) input
            && gives hero)
    with
    | [ hero ] -> { Named = Some hero.Id }
    | _ -> anybody

/// Who gives how much: the named hero who has the sum, else the richest first.
let private shares (named: CharacterId option) (gold: int) (world: World) =
    let heroes = purses world

    match heroes |> List.tryFind (fun hero -> Some hero.Id = named && hero.Purse >= gold) with
    | Some hero -> [ hero.Id, gold ]
    | None ->
        heroes
        |> List.mapFold
            (fun left hero ->
                let share = min left hero.Purse
                (hero.Id, share), left - share)
            gold
        |> fst
        |> List.filter (fun (_, share) -> share > 0)

type Early =
    { Taker: Character
      Sum: int
      Ops: Op list
      Told: string }

/// Gold that a hostile person takes before a fight (#566, #586, docs/design/robbers.md section 11): the Resolver writes it into
/// their purse, so they took it. The heroes pay that sum, once, and the taker and their own kind let the party go. None when
/// the answer has nobody take gold (they may have refused it), or moves anything else that it could be for. `answer`: what
/// the person who was asked for a favour said (#263): a no stands.
let early (before: World) (world: World) (answer: Asked.Answer option) (input: string) (ops: Op list) : Early option =
    let hostiles = Asked.company world |> List.filter _.Attitude.IsHostile
    let isHero who = World.heroes world |> List.exists (fun hero -> hero.Id = who)

    let coins =
        ops
        |> List.choose (function
            | ChangeGold(who, gold) -> Some(who, gold)
            | _ -> None)

    let charges = coins |> List.filter (fun (who, gold) -> gold < 0 && isHero who)
    let charged = charges |> List.map (fun (who, gold) -> who, -gold)

    let isForGoods =
        ops
        |> List.exists (fun op ->
            op.IsCreateItem
            || op.IsTransferItem
            || op.IsPayPromise
            || op.IsKeepPromise
            || op.IsPromiseReward
            || op.IsCompleteQuest)

    match coins |> List.except charges with
    | [ taker, sum ] when
        sum > 0
        && not isForGoods
        && not (answer |> Option.exists (fun answer -> not answer.Yes))
        && before.Combat.IsNone
        && world.Combat.IsNone
        && (charges.IsEmpty || List.sumBy snd charged = sum)
        ->
        let kind (person: Character) = person.StatBlock |> Option.map (fun key -> (key.Split '-')[0])

        let payers =
            if charges.IsEmpty then
                let named =
                    World.heroes world
                    |> List.filter (fun hero -> Cues.namesSomeone hero.Name (Id.character hero.Id) input)

                // Of two who are named, one may only be spoken of: "Bram pays to let Mira by".
                match named with
                | _ :: _ :: _ -> []
                | _ -> shares (named |> List.tryHead |> Option.map _.Id) sum world
            else
                charged

        hostiles
        |> List.tryFind (fun one -> one.Id = taker)
        |> Option.filter (fun _ ->
            List.sumBy snd payers = sum
            && payers |> List.forall (fun (who, gold) -> world.Characters[who].Purse >= gold))
        |> Option.map (fun robber ->
            let isAlike one = kind one = kind robber && kind robber <> Some "commoner"
            let gang = hostiles |> List.filter (fun one -> one.Id = taker || isAlike one)
            let isTheirs who = gang |> List.exists (fun one -> one.Id = who)

            let rest =
                ops
                |> List.filter (function
                    | ChangeGold _ -> false
                    | SetAttitude(who, _) -> not (isTheirs who)
                    | _ -> true)

            let now =
                rest
                @ (payers |> List.map (fun (who, gold) -> ChangeGold(who, -gold)))
                @ [ ChangeGold(taker, sum) ]
                @ (gang |> List.map (fun one -> SetAttitude(one.Id, Indifferent)))

            let giver = payers |> List.map (fun (who, _) -> world.Characters[who].Name) |> Names.joinAnd
            let lets = if gang.Length = 1 then "lets" else "let"

            { Taker = robber
              Sum = sum
              Ops = now
              Told =
                $"{robber.Name} takes {Gold.words sum} from {giver}, and {gang |> List.map _.Name |> Names.joinAnd} {lets} the party go without a fight." })
    | _ -> None

/// The heroes' orders in a round in which the words pay: one hands over the gold, and the others keep their peace or go on
/// with an act that harms nobody. None when somebody strikes: then nothing is paid, and the orders are the player's own.
let paying (world: World) ({ Named = named }: Payer) (orders: PlannedAction list) : PlannedAction list option =
    match stands world with
    | Some ransom when not (orders |> List.exists (isBlow world)) ->
        let able = World.heroes world |> List.filter (fun hero -> standsHere world hero && Sheet.canAct hero)

        let kept = orders |> List.filter goesOn
        let isBusy id = kept |> List.exists (fun order -> order.Actor = id && not (isBonusFeature order.Kind))

        let taker = speaker world ransom |> Option.map _.Name |> Option.defaultValue "the robbers"
        let owner = shares named ransom.Sum world |> List.head |> fst

        // The owner's own hand, or that of another for one who is down.
        let hand =
            able
            |> List.sortByDescending (fun hero -> hero.Id = owner, not (isBusy hero.Id))
            |> List.tryHead
            |> Option.map _.Id

        let handing = if hand = Some owner then "the gold" else $"{world.Characters[owner].Name}'s gold"

        let quiet: PlannedAction list =
            [ for hero in able do
                  if not (isBusy hero.Id) then
                      { Actor = hero.Id
                        Intent =
                          (if Some hero.Id = hand then
                               $"{hero.Name} hands over {handing} that {taker} asks for"
                           elif Some hero.Id = named then
                               $"{hero.Name} has too little gold for it, keeps still and strikes nobody"
                           else
                               $"{hero.Name} keeps still and strikes nobody")
                        Kind = NoRoll "no blow is struck" } ]

        // A payer who does another thing too does both.
        let kept =
            kept
            |> List.map (fun order ->
                if Some order.Actor = hand && isBusy order.Actor then
                    { order with
                        Intent = $"{order.Intent}, and hands over {handing} that {taker} asks for" }
                else
                    order)

        Some(quiet @ kept)
    | _ -> None

/// Whether the party pays in the round that runs.
let isMet (world: World) = world.Ransom |> Option.exists _.IsMet

/// The end of a round in which the party pays: the gold goes, once, and the robbers with it. `leaves`: the party goes
/// itself, and the robbers stay behind. Nothing when no hero still stands, or no robber.
let paid (leaves: bool) (world: World) =
    match world.Ransom, gang world with
    | Some({ IsMet = true } as ransom), (_ :: _ as gang) when
        World.heroes world |> List.exists (standsHere world)
        && (purses world |> List.sumBy _.Purse) >= ransom.Sum
        ->
        let taker = speaker world ransom |> Option.map _.Id |> Option.defaultValue gang.Head.Id

        [ RansomPaid(taker, gang |> List.map _.Id, shares ransom.Named ransom.Sum world)
          for foe in gang do
              // Nobody holds on to somebody they have paid.
              for condition in [ Grappled; Restrained ] do
                  if foe.Conditions.ContainsKey condition then
                      ConditionRemoved(foe.Id, condition)

              CombatantLeft(foe.Id, LeftHow.Paid)

              match wayOut world with
              | Some way when not leaves -> CharacterMoved(foe.Id, way.To)
              | _ -> () ]
    | _ -> []

/// The gold that comes back as a fight ends: the sum that was paid, from each robber who was paid, fought again, is beaten
/// here and still has that much. To those who paid it, or to another hero for one who is dead or gone.
let returned (world: World) =
    let living =
        World.heroes world
        |> List.filter (fun hero -> hero.Life <> Dead && hero.Location = world.PartyLocation)

    [ for foe in foes world do
          match world.Bribed.TryFind foe.Id, living with
          | Some(_ :: _ as paid), first :: _ when
              foe.Purse >= (paid |> List.sumBy snd)
              && foe.Location = world.PartyLocation
              && (foe.Life <> Alive || foe.Attitude <> Hostile)
              ->
              let back =
                  paid
                  |> List.map (fun (payer, share) ->
                      let owner = living |> List.tryFind (fun hero -> hero.Id = payer) |> Option.defaultValue first

                      owner.Id, share)
                  |> List.groupBy fst
                  |> List.map (fun (owner, own) -> owner, own |> List.sumBy snd)

              RansomReturned(foe.Id, back)
          | _ -> () ]

/// The answer's own orders for that gold on a round page, dropped: code moves it, and else the party would pay twice, or get
/// it back twice. While a robber waits for the gold, on the page where it is paid, and while one who was paid is in the fight,
/// they are all gold of a hero or a robber (both halves of a loot too: it lies there still when the fight is over), and a
/// hero's thing in a robber's hands. Once the robbers who asked are beaten, only what a hero would hand over. A lower price
/// that the dice won (`mayStop`: the foes with a cause to stop) stands when the answer has every robber stop for it.
let dropGold (before: World) (after: World) (events: Event list) (mayStop: Set<CharacterId>) (ops: Op list) =
    let isRobber id =
        before.Bribed.ContainsKey id
        || before.FoeAims.TryFind id = Some FoeAim.Rob
        || after.FoeAims.TryFind id = Some FoeAim.Rob

    let isHero id = List.contains id before.Party
    let gang = gang after

    let isSettled =
        not gang.IsEmpty
        && gang
           |> List.forall (fun foe ->
               mayStop.Contains foe.Id
               && ops
                  |> List.exists (function
                      | SetAttitude(who, attitude) -> who = foe.Id && attitude <> Hostile
                      | _ -> false))

    let isAsked = before.Ransom.IsSome || (events |> List.exists _.IsRansomAsked)

    // The fight may begin on this page: then only the world after it has its foes.
    let isOwed =
        foes before @ foes after
        |> List.exists (fun foe -> before.Bribed.TryFind foe.Id |> Option.exists (List.isEmpty >> not))

    let isHandedOver op =
        match op with
        | ChangeGold(who, gold) -> (isHero who && gold < 0) || (isRobber who && gold > 0)
        | TransferItem(id, Destination target) ->
            isRobber (CharacterId target)
            && (match before.Items.TryFind id with
                | Some { Holder = HeldBy owner } -> isHero owner
                | _ -> false)
        | _ -> false

    let isCodes op =
        match op with
        | ChangeGold(who, _) -> isHero who || isRobber who
        | _ -> isHandedOver op

    if isSettled then
        ops, []
    elif isOwed || (events |> List.exists _.IsRansomPaid) || (isAsked && not gang.IsEmpty) then
        ops |> List.partition (isCodes >> not)
    elif isAsked then
        ops |> List.partition (isHandedOver >> not)
    else
        ops, []

/// Whether a robber's line speaks of another sum than the one that code asks for. "No one" and "two of you" are no sums. A
/// sum past a hundred is read in figures only: "a hundred and fifty-one" has two numbers for the word reader.
let asksOther (gold: int) (says: string) =
    let named =
        Regex.Matches(says, $@"\b{Text.number}\b", RegexOptions.IgnoreCase)
        |> Seq.map _.Value
        |> Seq.filter (fun number -> gold <= 100 || Seq.forall System.Char.IsDigit number)
        |> Seq.choose Text.numberOf
        |> Seq.filter (fun number -> number > 2)
        |> Set.ofSeq

    let sums = if gold <= 100 then Text.sums says else Set.empty
    Set.union named sums |> Set.exists ((<>) gold)

let private ofSentences = Regex(@"(?<=[.!?…][""”’]?)\s+")

/// Whether a page tells that these heroes and no others gave the sum: they are the ones it names where it tells the sum,
/// or in the nearest sentence before that names a hero.
let tellsPayers (world: World) (payers: CharacterId list) (gold: int) (narration: string) =
    let named (sentence: string) =
        World.heroes world
        |> List.filter (fun hero -> Cues.namesSomeone hero.Name (Id.character hero.Id) sentence)
        |> List.map _.Id
        |> Set.ofList

    let sentences = ofSentences.Split narration |> List.ofArray

    sentences
    |> List.indexed
    |> List.exists (fun (at, sentence) ->
        (Text.sums sentence).Contains gold
        && (sentences |> List.take (at + 1) |> List.map named |> List.tryFindBack (Set.isEmpty >> not)) =
            Some(Set.ofList payers))

/// Whether a page names the sum.
let isTold (gold: int) (narration: string) = (Text.sums narration).Contains gold
