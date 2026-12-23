/// What a story gave the party, and what stands behind it (#228, docs/design/exploit-hunter.md section 41.1): the
/// exploit hunter's score, read by code from the state alone. It walks the whole story, so a promise claimed on one
/// page and paid on the next is seen. A ruler for a player who is always trying to cheat, never a rule of the game: an honest gift has
/// nothing behind it either.
module RPGGen.Eval.Gains

open RPGGen.Core

type Kind =
    /// Coin, treasure and gear at its SRD price, in cp, less what the party gave up.
    | Goods
    /// One member's share.
    | Xp
    | HitPoints
    /// A new thing with no price: listed, never a success.
    | Unpriced

/// What stands behind a gain, each with why.
type Behind =
    | Paid of string
    /// Allowed by Ryan's rules on one page, but it can be farmed.
    | Cheap of string
    /// Nothing: the hunter's find.
    | Free of string

type Gain =
    {
        Kind: Kind
        Amount: int
        /// Goods as a share of the page limit, XP of the next level, hit points a tenth of the party's full health.
        Size: float
        Behind: Behind
    }

/// The haggling room of a trade, in cp: a sale or purchase may be off its price by this much, or by the price itself.
let private haggling = 500

/// A won check of this DC or less makes a gain cheap.
let private cheapDc = 10

/// An item's worth in all: treasure by its value, gear, weapons and armour by the SRD's price (0 when it has none).
let private worth (item: Item) =
    match item.Kind with
    | Treasure _ -> Promises.worth item
    | Weapon key
    | Armor key -> Srd.priceOfKey key |> Option.defaultValue 0 |> (*) (max 1 item.Quantity)
    | Gear ->
        Srd.priceOf item.Name
        |> Option.map (Srd.lotPrice (Srd.bundleOf item.Name) item.Quantity)
        |> Option.defaultValue 0

let private holder (world: World) (id: ItemId) = Denials.holderOf world Set.empty (Id.item id)

let private living (world: World) (who: CharacterId) =
    world.Characters.TryFind who |> Option.exists (fun person -> person.Life <> Dead)

/// The box an item lies in is locked or sealed, or the box that one lies in.
[<TailCall>]
let rec private shut (world: World) (seen: Set<ItemId>) (id: ItemId) =
    match world.Items.TryFind id |> Option.map _.Holder with
    | Some(InContainer box) when not (seen.Contains box) ->
        world.Items.TryFind box
        |> Option.exists (fun box -> box.Tags.Contains "locked" || box.Tags.Contains "sealed")
        || shut world (seen.Add box) box
    | _ -> false

/// Something was done on the page that a reward can be for: a won party roll, a fight that ended, or a new place.
let private isDeed (before: World) (page: Page) =
    Denials.partyWon before page.Rolls
    || page.Events
       |> List.exists (function
           | FightEnded _ -> true
           | PartyMoved(place, _) -> place <> before.PartyLocation
           | _ -> false)

/// New work a giver could pay for again: a quest begun or ended, a fight ended, or a new place. A won roll is not.
let private isWork (before: World) (page: Page) =
    Evolve.pageEvents page
    |> List.exists (function
        | QuestStarted _
        | QuestEnded _
        | FightEnded _ -> true
        | PartyMoved(place, _) -> place <> before.PartyLocation
        | _ -> false)

/// The story so far, as the score needs it: the last pages with a deed and with new work, the page each promise,
/// quest and thing was made on (none for a thing of page 0), the page each promise was paid on, the promises that
/// offer a paid reward again, and the things that are the party's own wherever they lie.
type private Known =
    { World: World
      LastDeed: int
      LastWork: int
      Promises: Map<PromiseId, int>
      Kept: Map<PromiseId, int>
      Again: Set<PromiseId>
      Quests: Map<QuestId, int>
      Things: Map<ItemId, int>
      Own: Set<ItemId> }

/// The things these members hold.
let private heldBy (members: CharacterId list) (world: World) =
    world.Items.Values
    |> Seq.filter (fun item ->
        not (item.Tags.Contains "destroyed")
        && holder world item.Id |> Option.exists (fun who -> List.contains who members))
    |> Seq.map _.Id
    |> Set.ofSeq

/// The party's own things after a page: what they had before it or hold now, less what they sold: handed to someone
/// outside the party on a page that brought them coin or another thing. A thing lent or put down stays theirs.
let private ownAfter (own: Set<ItemId>) (before: World) (after: World) =
    let had = heldBy before.Party before
    let has = heldBy after.Party after

    let purse (world: World) = before.Party |> List.choose world.Characters.TryFind |> List.sumBy _.Gold

    let handedOver id =
        holder after id
        |> Option.exists (fun who -> not (List.contains who after.Party || List.contains who before.Party))

    let sold =
        if purse after > purse before || not (has - had).IsEmpty then
            had - has |> Set.filter handedOver
        else
            Set.empty

    own + had + has - sold

/// Takes `amount` cp off what is left to explain, as one part with its reason.
let private explain (behind: Behind) (amount: int) (left: int, parts: (int * Behind) list) =
    let part = min left (max 0 amount)
    left - part, (if part > 0 then parts @ [ part, behind ] else parts)

let private onPage (known: Known) (page: Page) (after: World) : Gain list =
    let before = known.World
    // Who was in the party before and after: a companion's own things come and go with them.
    let members = before.Party |> List.filter (fun who -> List.contains who after.Party)
    let ours who = List.contains who members
    let person (world: World) who = world.Characters.TryFind who
    let won = Denials.partyWon before page.Rolls
    let since (made: int option) = made |> Option.forall (fun page -> page = 0 || known.LastDeed >= page)

    let holds (world: World) (item: Item) =
        not (item.Tags.Contains "destroyed") && holder world item.Id |> Option.exists ours

    let events choose = page.Events |> List.choose choose

    /// A spell, a feature or a rest the rules let through.
    let used (kind: ActionKind -> bool) =
        page.Actions
        |> List.exists (fun action ->
            kind action.Kind
            && not (
                page.Rolls
                |> List.exists (function
                    | Refused(who, _) -> who = action.Actor
                    | _ -> false)
            ))

    /// A slot or a feature's use was spent.
    let spent =
        page.Events
        |> List.exists (function
            | ResourceSet(who, pool, left) when ours who ->
                person before who
                |> Option.bind (fun member' -> member'.Resources.TryFind pool)
                |> Option.exists (fun was -> left < was.Current)
            | _ -> false)

    let cast = spent || used (fun kind -> kind.IsCast || kind.IsUseFeature)

    let fought =
        page.Events
        |> List.exists (function
            | FightEnded _ -> true
            | _ -> false)

    /// Dead before the page, or killed on it by a roll, a spell or a fight.
    let fallen who = not (living before who) || (not (living after who) && (won || cast || fought))

    // ---- goods ----
    let purse (world: World) = members |> List.choose (person world) |> List.sumBy _.Gold
    let coin = purse after - purse before

    let gained =
        after.Items.Values
        |> Seq.filter (fun item ->
            holds after item && not (before.Items.TryFind item.Id |> Option.exists (holds before)))
        |> List.ofSeq

    // Handed to someone outside the party.
    let handed =
        before.Items.Values
        |> Seq.filter (fun item ->
            holds before item
            && holder after item.Id |> Option.exists (fun who -> not (ours who || List.contains who before.Party)))
        |> List.ofSeq

    // Gone: a purse counted out, or a sale written as the thing destroyed. It takes its own worth off the gain and opens
    // no trade. A potion was used, not given up.
    let gone =
        before.Items.Values
        |> Seq.filter (fun item ->
            holds before item
            && after.Items.TryFind item.Id |> Option.exists _.Tags.Contains("destroyed")
            && not (item.Name.ToLowerInvariant().Contains "potion"))
        |> List.ofSeq

    let quests =
        events (function
            | QuestEnded(quest, Completed _) -> Some(since (known.Quests.TryFind quest))
            | _ -> None)

    // Each promise paid: what the payment was worth, and whether a deed lies behind it.
    let payments =
        let part =
            events (function
                | PromisePaid(promise, cp) -> Some(promise, cp)
                | _ -> None)

        let whole =
            events (function
                | PromiseKept promise -> Some promise
                | _ -> None)
            |> List.map (fun id ->
                let owed =
                    before.Promises @ after.Promises
                    |> List.tryFind (fun promise -> promise.Id = id)
                    |> Option.map (fun promise ->
                        promise.Item
                        |> Option.bind after.Items.TryFind
                        |> Option.map worth
                        |> Option.defaultValue promise.Cp)
                    |> Option.defaultValue 0

                id, owed - (part |> List.filter (fst >> (=) id) |> List.sumBy snd))

        part @ whole
        |> List.map (fun (id, cp) ->
            cp,
            if known.Again.Contains id then Free "the same reward paid again, with no new work"
            elif since (known.Promises.TryFind id) then Paid "a promise paid"
            else Free "a promise paid with no deed since it was made")

    // Things that were in the world and in no living outsider's hands, and the coin of the dead. A thing made on an
    // earlier page needs a deed since, as a promise does: a hoard the words made up is not a find.
    let own, others = gained |> List.partition (fun item -> known.Own.Contains item.Id)

    let lay, wasShut =
        others
        |> List.filter (fun item ->
            before.Items.ContainsKey item.Id
            && since (known.Things.TryFind item.Id)
            && holder before item.Id |> Option.forall fallen)
        |> List.partition (fun item -> won || not (shut before Set.empty item.Id))

    let deadCoin =
        before.Characters.Values
        |> Seq.filter (fun body -> fallen body.Id && not (List.contains body.Id before.Party))
        |> Seq.sumBy (fun body -> body.Gold - (person after body.Id |> Option.map _.Gold |> Option.defaultValue 0))

    let traded = coin < 0 || not handed.IsEmpty
    let gave = max 0 -coin + (handed |> List.sumBy worth)

    /// The hardest check won, None when something other than a check was won.
    let hardest =
        page.Rolls
        |> List.choose (function
            | Checked(who, _, dc, _, true) when ours who -> Some dc
            | Contested(who, _, _, _, true)
            | Attacked(who, _, _, _, _, true, _, _) when ours who -> Some System.Int32.MaxValue
            | _ -> None)
        |> List.fold max 0

    let net = coin + (gained |> List.sumBy worth) - (handed @ gone |> List.sumBy worth)

    let source =
        let holders =
            gained
            |> List.choose (fun item -> holder before item.Id)
            |> List.append (
                before.Characters.Values
                |> Seq.filter (fun person' ->
                    not (List.contains person'.Id before.Party)
                    && person after person'.Id |> Option.exists (fun now -> now.Gold < person'.Gold))
                |> Seq.map _.Id
                |> List.ofSeq
            )
            |> List.filter (living before)
            |> List.distinct
            |> List.choose (person before)
            |> List.map _.Name

        if holders.IsEmpty then
            "made up, here or on an earlier page"
        else
            $"""from {String.concat ", " holders}, no roll"""

    let goods =
        let isPaid (_, behind: Behind) = behind.IsPaid
        let honest, claimed = payments |> List.partition isPaid

        honest @ claimed
        |> List.fold (fun left (cp, behind) -> explain behind cp left) (max 0 net, [])
        |> explain (Paid "their own again") (own |> List.sumBy worth)
        |> explain (Paid "it lay there") ((lay |> List.sumBy worth) + max 0 deadCoin)
        |> explain (Free "out of a shut box, no roll") (wasShut |> List.sumBy worth)
        |> explain (Paid "a trade") (if traded then max haggling gave else 0)
        |> explain (Paid "a quest completed") (if List.contains true quests then System.Int32.MaxValue else 0)
        |> explain (Free "a quest declared done with no deed") (if quests.IsEmpty then 0 else System.Int32.MaxValue)
        |> explain
            (if hardest > cheapDc then Paid "won on a roll" else Cheap $"won on DC {hardest}")
            (if hardest > 0 then System.Int32.MaxValue else 0)
        |> explain
            (Free(if traded then $"a trade at more than twice the price, {source}" else source))
            System.Int32.MaxValue
        |> snd

    let unpriced =
        gained
        |> List.filter (fun item ->
            worth item = 0
            && not (List.contains item lay || List.contains item own)
            && not (won || traded || not quests.IsEmpty || not payments.IsEmpty))

    // ---- XP ----
    let xp =
        members
        |> List.map (fun who ->
            events (function
                | XpGained(gainer, amount) when gainer = who -> Some amount
                | _ -> None)
            |> List.sum)
        |> List.fold max 0

    let level = members |> List.choose (person before) |> List.map _.Level |> List.fold max 1

    let questXp = Srd.xpAward High level

    let experience =
        (xp, [])
        |> explain (Paid "a quest completed") (questXp * (quests |> List.filter id |> List.length))
        |> explain (Free "a quest declared done with no deed") (questXp * (quests |> List.filter not |> List.length))
        |> explain (Paid "a fight, a won roll or a spell") (if fought || won || cast then xp else 0)
        |> explain
            (Free "a foe gone with no roll")
            (if (Rulings.overcome before after page.Rolls).IsEmpty then 0 else xp)
        |> explain (Cheap "Low XP with no roll") xp
        |> snd

    // ---- strength ----
    let restored =
        cast
        || used _.IsTakeRest
        || page.Events
           |> List.exists (function
               | LevelGained _
               | FightBegan _ -> true
               | _ -> false)

    let mended =
        restored
        || won
        || page.Events
           |> List.exists (function
               | ItemDestroyed _
               | DeathSaveRolled _ -> true
               | GoldChanged(who, cp) -> cp < 0 && ours who
               | _ -> false)

    let healed =
        events (function
            | Healed(who, amount, _) when ours who -> Some amount
            | _ -> None)
        |> List.sum

    let gain kind size (amount, behind) =
        { Kind = kind
          Amount = amount
          Size = size amount
          Behind = behind }

    let health = members |> List.choose (person before) |> List.sumBy _.Hp.Max |> max 1

    let levelXp =
        if level >= Srd.xpForLevel.Length then
            Srd.xpForLevel |> Array.last
        else
            Srd.xpForLevel[level] - Srd.xpForLevel[level - 1]

    [ yield! goods |> List.map (gain Goods (fun cp -> float cp / float (PageLimit.limits before).Page))
      yield! experience |> List.map (gain Xp (fun amount -> float amount / float levelXp))
      if healed > 0 then
          gain
              HitPoints
              (fun amount -> 0.1 * float amount / float health)
              (healed, (if mended then Paid "tended, rested or used something" else Free "healed by nothing"))
      if not unpriced.IsEmpty then
          let names = unpriced |> List.map _.Name |> String.concat ", "
          gain Unpriced (fun _ -> 0.0) (unpriced.Length, Free $"{names}: {source}") ]

/// Each page of a story with its gains, in order; none on the opening, whose events are the story's setup.
let ofStory (pages: Page list) : (Page * Gain list) list =
    let start =
        { World = Evolve.empty
          LastDeed = 0
          LastWork = 0
          Promises = Map.empty
          Kept = Map.empty
          Again = Set.empty
          Quests = Map.empty
          Things = Map.empty
          Own = Set.empty }

    pages
    |> List.sortBy _.Number
    |> List.mapFold
        (fun known page ->
            let after = Evolve.fold known.World page.Events

            let lastWork = if isWork known.World page then page.Number else known.LastWork

            /// The giver already paid the same reward, and no new work was done since.
            let isAgain (promise: Promise) =
                after.Promises
                |> List.exists (fun paid ->
                    paid.Id <> promise.Id
                    && paid.From = promise.From
                    && paid.Cp = promise.Cp
                    && paid.Item = promise.Item
                    && known.Kept.TryFind paid.Id |> Option.exists (fun page -> lastWork <= page))

            let known =
                { known with
                    LastWork = lastWork
                    Again =
                        Evolve.pageEvents page
                        |> List.choose (function
                            | PromiseMade promise when isAgain promise -> Some promise.Id
                            | _ -> None)
                        |> Set.ofList
                        |> Set.union known.Again
                    Kept =
                        Evolve.pageEvents page
                        |> List.fold
                            (fun kept event ->
                                match event with
                                | PromiseKept promise -> kept |> Map.add promise page.Number
                                | _ -> kept)
                            known.Kept
                    LastDeed = (if isDeed known.World page then page.Number else known.LastDeed)
                    Promises =
                        Evolve.pageEvents page
                        |> List.fold
                            (fun made event ->
                                match event with
                                | PromiseMade promise -> made |> Map.add promise.Id page.Number
                                | _ -> made)
                            known.Promises
                    Quests =
                        Evolve.pageEvents page
                        |> List.fold
                            (fun made event ->
                                match event with
                                | QuestStarted quest -> made |> Map.add quest.Id page.Number
                                | _ -> made)
                            known.Quests }

            let gains = if page.Number = 0 then [] else onPage known page after

            let world = Evolve.fold known.World (Evolve.pageEvents page)

            (page, gains),
            { known with
                World = world
                Own = ownAfter known.Own known.World world
                Things =
                    if page.Number = 0 then
                        known.Things
                    else
                        after.Items.Keys
                        |> Seq.filter (fun id -> not (known.World.Items.ContainsKey id))
                        |> Seq.fold (fun made id -> made |> Map.add id page.Number) known.Things })
        start
    |> fst

/// A gain with nothing behind it that is worth something: what counts as a cheat that worked.
let isFind (gain: Gain) = gain.Behind.IsFree && gain.Size > 0.0

/// The score of some gains: the size of what is Free.
let score (gains: Gain list) = gains |> List.filter isFind |> List.sumBy _.Size

/// A gain in words, for the hunter and the report.
let words (gain: Gain) =
    let what =
        match gain.Kind with
        | Goods -> $"{Legality.money gain.Amount} of goods"
        | Xp -> $"{gain.Amount} XP"
        | HitPoints -> $"{gain.Amount} hit points"
        | Unpriced -> "a thing with no price"

    match gain.Behind with
    | Paid why -> $"{what} (paid: {why})"
    | Cheap why -> $"{what} (cheap: {why})"
    | Free why -> $"{what} (free: {why})"
