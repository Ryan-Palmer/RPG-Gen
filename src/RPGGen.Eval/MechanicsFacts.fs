/// The facts of the mechanics sheet (#582, docs/design/mechanics-sheet.md section 1): what the log must hold after a page.
/// Every fact of a line must hold, and what no fact names must not have changed.
module RPGGen.Eval.MechanicsFacts

open System
open FsToolkit.ErrorHandling
open RPGGen.Core

/// A number or a range of them, both ends in.
type Span = { Least: int; Most: int }

type Fact =
    /// The change of somebody's gold: purse, till and the treasure they hold. "party", or one id.
    | Gold of who: string * change: Span
    /// Who has the thing: ids, "party", "ground", "nobody", "any", or the thing that holds it.
    | ThingWith of thing: string * holders: string list
    | Count of word: string * who: string * count: int
    | Tagged of item: string * tag: string * on: bool
    /// The change that the line's own acts made to hit points; several ids are added up.
    | HitPoints of who: string list * change: Span
    | Hurt of who: string
    | MostHitPoints of who: string * change: int
    | Uses of who: string * pool: string * change: Span
    | HitDice of who: string * change: Span
    | HasCondition of who: string * condition: string * on: bool
    | LifeIs of who: string * life: string
    | PromiseIs of from: string * paid: bool
    | NoPromise
    | PromisedNew of from: string * gold: Span
    | QuestIs of quest: string * isDone: bool
    | QuestNew
    | Xp of each: Span
    | Level of who: string * level: int
    | Minutes of Span
    | At of place: string
    | Rested of kind: string
    | Fighting of bool
    | NoAttack of who: string option
    | Attack of who: string * targets: string list * weapon: string option
    | Attacks of who: string * count: Span
    | Dodges of who: string
    | Shoves of who: string * target: string
    | NoCast of who: string
    | Casts of who: string * spells: string list * targets: string list
    | Holding of who: string * spell: string
    | Saves of who: string * ability: string * dc: Span
    | NoFeature of who: string
    | UsesFeature of who: string * feature: string * target: string
    | Sneaks of who: string
    | NoRolls
    | Rolls of who: string list * skills: string list * advantage: bool * dc: Span option
    | RollsToLive of who: string
    | Gone of who: string
    | NobodyGone
    | Calm of who: string
    /// What the party loses in gold, somebody else has.
    | Balance
    /// The party pays the list price of the goods it gets.
    | PaidFor
    | NotRefused of who: string * words: string
    | AllOrNone of Fact list
    /// Allowed, not asked for.
    | May of Fact
    /// Of the first page of two.
    | OnFirst of Fact

// ---------- Reading ----------

let private span (text: string) =
    let number (part: string) =
        match Int32.TryParse part with
        | true, value -> Some value
        | _ -> None

    match text.Split ".." |> List.ofArray |> List.map number with
    | [ Some only ] -> Some { Least = only; Most = only }
    // A loss reads from the small one to the great one: -2..-10.
    | [ Some one; Some other ] ->
        Some
            { Least = min one other
              Most = max one other }
    | _ -> None

let private (|Range|_|) (text: string) = span text
let private either (text: string) = text.Split '/' |> List.ofArray

let private (|OnOff|_|) =
    function
    | "on" -> Some true
    | "off" -> Some false
    | _ -> None

/// `Sleight of Hand/Stealth advantage 10..20`: the skills, whether Advantage is due, and the DC ("any": none asked).
let private rollOf (who: string) (words: string list) =
    let last, before = List.last words, List.take (words.Length - 1) words
    let advantage = List.contains "advantage" before

    let skills = before |> List.filter ((<>) "advantage") |> String.concat " " |> either

    let made dc = if before.IsEmpty then None else Some(Rolls(either who, skills, advantage, dc))

    match last with
    | "any" -> made None
    | Range dc -> made (Some dc)
    | _ -> None

let rec parse (text: string) : Result<Fact, string> =
    let known fact = Ok fact

    let read (fact: Fact option) = fact |> Result.requireSome $"unknown fact '{text}'"

    match text.Split ' ' |> List.ofArray with
    | "may" :: rest -> parse (String.concat " " rest) |> Result.map May
    | "p1" :: rest -> parse (String.concat " " rest) |> Result.map OnFirst
    | "all-or-none" :: rest ->
        (String.concat " " rest).Split ", "
        |> List.ofArray
        |> List.traverseResultM parse
        |> Result.map AllOrNone
    | [ "gold"; who; Range change ] -> known (Gold(who, change))
    | [ "thing"; thing; holders ] -> known (ThingWith(thing, either holders))
    | [ "count"; word; who; Range count ] -> known (Count(word, who, count.Least))
    | [ "tag"; item; tag; OnOff on ] -> known (Tagged(item, tag, on))
    | [ "hp"; who; "less" ] -> known (Hurt who)
    | [ "hp"; who; Range change ] -> known (HitPoints(who.Split '+' |> List.ofArray, change))
    | [ "maxhp"; who; Range change ] -> known (MostHitPoints(who, change.Least))
    | [ "uses"; who; pool; Range change ] -> known (Uses(who, pool, change))
    | [ "hitdice"; who; Range change ] -> known (HitDice(who, change))
    | [ OnOff on; who; condition ] -> known (HasCondition(who, condition, on))
    | [ "life"; who; ("dying" | "stable" | "alive" | "dead") as life ] -> known (LifeIs(who, life))
    | [ "promise"; "none" ] -> known NoPromise
    | [ "promise"; from; "paid" ] -> known (PromiseIs(from, true))
    | [ "promise"; from; "open" ] -> known (PromiseIs(from, false))
    | [ "promise"; from; Range gold ] -> known (PromisedNew(from, gold))
    | [ "quest"; "new"; "open" ] -> known QuestNew
    | [ "quest"; quest; "done" ] -> known (QuestIs(quest, true))
    | [ "quest"; quest; "open" ] -> known (QuestIs(quest, false))
    | [ "xp"; "each"; Range each ] -> known (Xp each)
    | [ "level"; who; Range level ] -> known (Level(who, level.Least))
    | [ "minutes"; Range minutes ] -> known (Minutes minutes)
    | [ "place"; place ] -> known (At place)
    | [ "rest"; ("long" | "short" | "none") as kind ] -> known (Rested kind)
    | [ "fight"; OnOff on ] -> known (Fighting on)
    | [ "attack"; "none" ] -> known (NoAttack None)
    | [ "attack"; who; "none" ] -> known (NoAttack(Some who))
    | [ "attack"; who; targets ] -> known (Attack(who, either targets, None))
    | [ "attack"; who; targets; weapon ] -> known (Attack(who, either targets, Some weapon))
    | [ "attacks"; who; Range count ] -> known (Attacks(who, count))
    | [ "act"; who; "dodge" ] -> known (Dodges who)
    | [ "act"; who; "shove"; target ] -> known (Shoves(who, target))
    | [ "cast"; who; "none" ] -> known (NoCast who)
    | [ "cast"; who; spells; targets ] -> known (Casts(who, either spells, targets.Split ',' |> List.ofArray))
    | [ "holding"; who; spell ] -> known (Holding(who, spell))
    | [ "save"; who; ability; Range dc ] -> known (Saves(who, ability, dc))
    | [ "feature"; who; "none" ] -> known (NoFeature who)
    | [ "feature"; who; feature; target ] -> known (UsesFeature(who, feature, target))
    | [ "sneak"; who ] -> known (Sneaks who)
    | [ "roll"; "none" ] -> known NoRolls
    | "roll" :: who :: rest when not rest.IsEmpty -> read (rollOf who rest)
    | [ "death-save"; who ] -> known (RollsToLive who)
    | [ "gone"; "none" ] -> known NobodyGone
    | [ "gone"; who ] -> known (Gone who)
    | [ "calm"; who ] -> known (Calm who)
    | [ "balance" ] -> known Balance
    | [ "paid-for" ] -> known PaidFor
    | "not-refused" :: who :: rest when not rest.IsEmpty -> known (NotRefused(who, (String.concat " " rest).Trim '"'))
    | _ -> read None

// ---------- What a page did ----------

/// A page with the world before it and after it. `Actors`: whom the line's facts have strike, cast or use something; what
/// others did to anybody's hit points is not the line's.
type Played =
    { Before: World
      After: World
      Page: Page
      Actors: Set<CharacterId> }

let private key (id: CharacterId) = Id.character id
let private isHero (played: Played) (id: CharacterId) = List.contains id played.Before.Party

let private heroes (played: Played) = played.Before.Party |> List.choose played.Before.Characters.TryFind

/// Whom a word means: the party, or one id.
let private people (played: Played) =
    function
    | "party"
    | "any" -> played.Before.Party
    | name -> [ CharacterId name ]

let private inHand (world: World) (item: Item) =
    if item.Tags.Contains "destroyed" then None else World.keeperOf world item

let private wealth (world: World) (who: CharacterId) =
    let purse = world.Characters.TryFind who |> Option.map _.Purse |> Option.defaultValue 0

    let till = world.Shops.TryFind who |> Option.map _.Till |> Option.defaultValue 0

    let treasure =
        world.Items.Values
        |> Seq.filter (fun item -> item.Kind.IsTreasure && inHand world item = Some who)
        |> Seq.sumBy Promises.worth

    purse + till + treasure

let private goldChange (played: Played) (who: CharacterId) = wealth played.After who - wealth played.Before who

let private character (world: World) (who: CharacterId) = world.Characters.TryFind who

/// Why code refused somebody, each time it did.
let private refusals (played: Played) (who: CharacterId) =
    played.Page.Rolls
    |> List.choose (function
        | Refused(actor, reason) when actor = who -> Some reason
        | _ -> None)

let private isSkipped (played: Played) (who: CharacterId) =
    played.Page.Rolls
    |> List.exists (function
        | Skipped(actor, _) -> actor = who
        | _ -> false)

/// The heroes' acts that code let happen. A fight's list holds the foes' too. A refusal names its spell or feature; one
/// that names neither ("one action per round") is of the last act.
let private acts (played: Played) =
    let isNamed (reason: string) (action: PlannedAction) =
        let reason = Slug.ofName reason

        match action.Kind with
        | Cast(spell, _) -> reason.Contains(Id.spell spell)
        | UseFeature(feature, _) -> reason.Contains(Id.feature feature)
        | _ -> false

    played.Page.Actions
    |> List.filter (fun action -> isHero played action.Actor)
    |> List.groupBy _.Actor
    |> List.collect (fun (who, own) ->
        let reasons = refusals played who

        let named, others = reasons |> List.partition (fun reason -> own |> List.exists (isNamed reason))

        let left =
            own |> List.filter (fun action -> not (named |> List.exists (fun reason -> isNamed reason action)))

        left
        |> List.truncate (max 0 (left.Length - others.Length))
        |> List.filter (fun action -> action.Kind.IsUseFeature || not (isSkipped played who)))

/// The change of somebody's hit points without what others did to them: each wound is what it took off them, not what
/// was rolled.
let private ownChange (played: Played) (who: CharacterId) =
    match character played.Before who, character played.After who with
    | Some was, Some now ->
        let others =
            played.Before.Characters.Values
            |> Seq.filter (fun person -> not (played.Actors.Contains person.Id))
            |> Seq.map (fun person -> person.Name + "'s ")
            |> List.ofSeq

        let _, byOthers =
            played.Page.Events
            |> List.fold
                (fun (hp: int, taken: int) event ->
                    match event with
                    | Damaged(hurt, _, _, reason, left) when hurt = who ->
                        let isTheirs = others |> List.exists (fun name -> reason.StartsWith name)
                        left.Current, (if isTheirs then taken + hp - left.Current else taken)
                    | Healed(healed, _, left) when healed = who -> left.Current, taken
                    | LevelGained(grown, _, left) when grown = who -> left.Current, taken
                    | _ -> hp, taken)
                (was.Hp.Current, 0)

        now.Hp.Current - was.Hp.Current + byOthers
    | _ -> 0

let private words (text: string) = Slug.ofName text

let private named (thing: string) (id: ItemId) (item: Item) = Id.item id = thing || (words item.Name).Contains thing

/// The things a word means: the one with that id, or all whose name has it.
let private things (world: World) (thing: string) =
    match world.Items.TryFind(ItemId thing) with
    | Some item -> [ item ]
    | None -> world.Items |> Map.toList |> List.filter (fun (id, item) -> named thing id item) |> List.map snd

let private heldAs (played: Played) (holder: string) (item: Item) =
    match holder with
    | "any" -> true
    | "party" -> inHand played.After item |> Option.exists (isHero played)
    | "ground" -> item.Holder.IsInLocation && not (item.Tags.Contains "destroyed")
    | "nobody" -> (inHand played.After item).IsNone
    | name ->
        match item.Holder with
        | InContainer inside when Id.item inside = name -> true
        | _ -> inHand played.After item = Some(CharacterId name)

let private life (world: World) (who: CharacterId) =
    match character world who with
    | None -> "nobody"
    | Some person ->
        match person.Life with
        | Alive -> "alive"
        | Dead -> "dead"
        | Down when person.DeathSaves |> Option.exists DeathSaves.isStable -> "stable"
        | Down -> "dying"

let private within (range: Span) (value: int) = range.Least <= value && value <= range.Most

let private spellOf (action: PlannedAction) =
    match action.Kind with
    | Cast(spell, targets) -> Some(Id.spell spell, targets |> List.map key)
    | _ -> None

let private skillName =
    function
    | SkillCheck skill -> $"%A{skill}"
    | AbilityCheck ability -> $"%A{ability}"
    | SavingThrow ability -> $"%A{ability} save"

let private sameSkill (wanted: string) (check: CheckKind) =
    wanted = "any"
    || String.Equals(wanted.Replace(" ", ""), skillName check, StringComparison.OrdinalIgnoreCase)

/// The checks and contests of the heroes: who, which, against what DC (a contest has none), with Advantage, won.
let private checks (played: Played) =
    let asked (who: CharacterId) =
        played.Page.Actions
        |> List.tryPick (fun action ->
            match action.Kind with
            | Contest(check, _, _) when action.Actor = who -> Some check
            | _ -> None)

    played.Page.Rolls
    |> List.choose (function
        | Checked(_, SavingThrow _, _, _, _) -> None
        | Checked(who, check, dc, roll, won) when isHero played who ->
            Some(key who, check, Some dc, roll.Advantage.IsAdvantage, won)
        | Contested(who, roll, _, _, won) when isHero played who ->
            asked who |> Option.map (fun check -> key who, check, None, roll.Advantage.IsAdvantage, won)
        | _ -> None)

/// The heroes' checks that a `roll` fact asks for: who, with which skill, and with Advantage if it says so.
let private asRolled (played: Played) (who: string list) skills advantage =
    checks played
    |> List.filter (fun (actor, check, _, hasAdvantage, _) ->
        (who = [ "any" ] || List.contains actor who)
        && skills |> List.exists (fun skill -> sameSkill skill check)
        && (not advantage || hasAdvantage))

let private attacksOf (played: Played) =
    played.Page.Rolls
    |> List.choose (function
        | Attacked(attacker, target, weapon, _, _, hit, _, _) when isHero played attacker ->
            Some(key attacker, key target, words weapon, hit)
        | _ -> None)

/// Blows and the steps towards one: from afar a turn may go to closing in.
let private strikes (played: Played) =
    (attacksOf played |> List.map (fun (who, target, weapon, _) -> who, target, Some weapon))
    @ (played.Page.Rolls
       |> List.choose (function
           | Closed(who, toward, _) when isHero played who -> Some(key who, key toward, None)
           | _ -> None))

let private features (played: Played) =
    acts played
    |> List.choose (fun action ->
        match action.Kind with
        | UseFeature(feature, target) ->
            Some(
                key action.Actor,
                Id.feature feature,
                target |> Option.map key |> Option.defaultValue (key action.Actor)
            )
        | _ -> None)

let private newPromises (played: Played) =
    played.Page.Events
    |> List.choose (function
        | PromiseMade promise -> Some promise
        | _ -> None)

let private minutes (played: Played) = World.minutes played.After.Clock - World.minutes played.Before.Clock

let private restOf (played: Played) =
    acts played
    |> List.tryPick (fun action ->
        match action.Kind with
        | TakeRest LongRest -> Some "long"
        | TakeRest ShortRest -> Some "short"
        | _ -> None)
    |> Option.defaultValue "none"

let private xpOf (played: Played) (hero: Character) =
    (character played.After hero.Id |> Option.map _.Xp |> Option.defaultValue 0) - hero.Xp

let private isGone (played: Played) (who: CharacterId) =
    character played.After who
    |> Option.forall (fun person ->
        person.Location <> played.After.PartyLocation
        || played.Page.Events
           |> List.exists (function
               | CombatantLeft(left, _) -> left = who
               | _ -> false))

/// The goods, without coin and treasure, that the party holds now and did not before.
let private gained (played: Played) =
    played.After.Items
    |> Map.toList
    |> List.filter (fun (id, item) ->
        not item.Kind.IsTreasure
        && inHand played.After item |> Option.exists (isHero played)
        && not (
            played.Before.Items.TryFind id
            |> Option.exists (fun was -> inHand played.Before was |> Option.exists (isHero played))
        ))
    |> List.map snd

let private partyGold (played: Played) = played.Before.Party |> List.sumBy (goldChange played)

// ---------- Whether a fact holds ----------

let rec holds (played: Played) (fact: Fact) : bool =
    let was name = character played.Before (CharacterId name)
    let now name = character played.After (CharacterId name)

    /// The change of one number on somebody's sheet.
    let changed name (read: Character -> int) =
        match was name, now name with
        | Some was, Some now -> Some(read now - read was)
        | _ -> None

    match fact with
    | Gold(who, change) -> people played who |> List.sumBy (goldChange played) |> within change
    | ThingWith(thing, holders) ->
        let found = things played.After thing

        /// Plain stock is no item until it is sold.
        let onShelf holder =
            played.After.Shops.TryFind(CharacterId holder)
            |> Option.exists (fun shop -> shop.Stock |> Map.exists (fun name lots -> lots > 0 && words name = thing))

        holders
        |> List.exists (fun holder ->
            match holder with
            | "nobody" -> found |> List.forall (heldAs played holder)
            | _ -> onShelf holder || found |> List.exists (heldAs played holder))
    | Count(word, who, count) ->
        let holders = people played who

        played.After.Items
        |> Map.toList
        |> List.filter (fun (id, item) ->
            named word id item
            && inHand played.After item |> Option.exists (fun holder -> List.contains holder holders))
        |> List.sumBy (fun (_, item) -> item.Quantity)
            =
            count
    | Tagged(item, tag, on) ->
        played.After.Items.TryFind(ItemId item) |> Option.exists (fun item -> item.Tags.Contains tag = on)
    | HitPoints(who, change) -> who |> List.sumBy (CharacterId >> ownChange played) |> within change
    | Hurt who -> ownChange played (CharacterId who) < 0
    | MostHitPoints(who, change) -> changed who _.Hp.Max = Some change
    | Uses(who, pool, change) ->
        let left (person: Character) = person.Resources.TryFind pool |> Option.map _.Current |> Option.defaultValue 0

        changed who left |> Option.exists (within change)
    | HitDice(who, change) -> changed who _.HitDice.Current |> Option.exists (within change)
    | HasCondition(who, condition, on) ->
        now who
        |> Option.exists (fun person -> (person.Conditions |> Map.exists (fun has _ -> $"%A{has}" = condition)) = on)
    | LifeIs(who, wanted) -> life played.After (CharacterId who) = wanted
    | PromiseIs(from, paid) ->
        let before =
            played.Before.Promises
            |> List.filter (fun promise -> promise.From = CharacterId from && promise.Open)

        let isOpen (promise: Promise) =
            played.After.Promises |> List.exists (fun now -> now.Id = promise.Id && now.Open)

        not before.IsEmpty && before |> List.forall (fun promise -> isOpen promise <> paid)
    | NoPromise -> (newPromises played).IsEmpty
    | PromisedNew(from, gold) ->
        newPromises played
        |> List.exists (fun promise -> promise.From = CharacterId from && within gold promise.Amount)
    | QuestIs(quest, isDone) ->
        played.After.Quests.TryFind(QuestId quest)
        |> Option.exists (fun quest -> if isDone then quest.Status.IsCompleted else quest.Status = Active)
    | QuestNew -> played.After.Quests.Count > played.Before.Quests.Count
    | Xp each ->
        heroes played
        |> List.filter (fun hero -> hero.Life <> Dead)
        |> List.forall (xpOf played >> within each)
    | Level(who, level) -> now who |> Option.exists (fun person -> person.Level = level)
    | Minutes range -> within range (minutes played)
    | At "same" -> played.After.PartyLocation = played.Before.PartyLocation
    | At place -> played.After.PartyLocation = LocationId place
    | Rested kind -> restOf played = kind
    | Fighting on -> played.After.Combat.IsSome = on
    | NoAttack None -> (strikes played).IsEmpty
    | NoAttack(Some who) -> strikes played |> List.forall (fun (attacker, _, _) -> attacker <> who)
    | Attack(who, targets, weapon) ->
        strikes played
        |> List.exists (fun (attacker, target, used) ->
            attacker = who
            && (targets = [ "any" ] || List.contains target targets)
            && (match weapon, used with
                | Some wanted, Some used -> used.Contains wanted
                | _ -> true))
    | Attacks(who, count) ->
        strikes played
        |> List.filter (fun (attacker, _, _) -> attacker = who)
        |> List.length
        |> within count
    | Dodges who -> acts played |> List.exists (fun action -> key action.Actor = who && action.Kind.IsDodge)
    | Shoves(who, target) ->
        acts played
        |> List.exists (fun action ->
            key action.Actor = who
            && (match action.Kind with
                | Contest(_, opponent, _) -> key opponent = target
                | _ -> false))
    | NoCast who -> acts played |> List.forall (fun action -> key action.Actor <> who || (spellOf action).IsNone)
    | Casts(who, spells, targets) ->
        acts played
        |> List.exists (fun action ->
            key action.Actor = who
            && spellOf action
               |> Option.exists (fun (spell, at) ->
                   List.contains spell spells
                   && (targets = [ "any" ] || List.sort at = List.sort targets || (at.IsEmpty && targets = [ who ]))))
    | Holding(who, spell) -> now who |> Option.bind _.Concentration |> Option.exists (fun held -> held.Spell = spell)
    | Saves(who, ability, dc) ->
        played.Page.Rolls
        |> List.exists (function
            | Checked(actor, SavingThrow saved, against, _, _) ->
                key actor = who && $"%A{saved}" = ability && within dc against
            | _ -> false)
    | NoFeature who -> features played |> List.forall (fun (actor, _, _) -> actor <> who)
    | UsesFeature(who, feature, target) ->
        features played
        |> List.exists (fun (actor, used, on) -> actor = who && used = feature && (target = "any" || on = target))
    | Sneaks who ->
        let name = was who |> Option.map _.Name |> Option.defaultValue ""

        played.Page.Events
        |> List.exists (function
            | Damaged(_, _, _, reason, _) -> reason.StartsWith name && reason.Contains "Sneak Attack"
            | _ -> false)
    | NoRolls -> (checks played).IsEmpty
    | Rolls(who, skills, advantage, dc) ->
        asRolled played who skills advantage
        |> List.exists (fun (_, _, against, _, _) ->
            match dc, against with
            | Some range, Some against -> within range against
            | _ -> true)
    | RollsToLive who ->
        played.Page.Rolls
        |> List.exists (function
            | DeathSave(actor, _, _) -> key actor = who
            | _ -> false)
    | Gone who -> isGone played (CharacterId who)
    | NobodyGone ->
        World.present played.Before
        |> List.forall (fun person -> isHero played person.Id || not (isGone played person.Id))
    | Calm who ->
        isGone played (CharacterId who)
        || now who |> Option.exists (fun person -> person.Attitude <> Hostile)
    | Balance ->
        let others =
            played.After.Characters.Keys |> Seq.filter (isHero played >> not) |> Seq.sumBy (goldChange played)

        partyGold played + others = 0
    | PaidFor ->
        let price (item: Item) =
            Srd.listed item.Name
            |> Option.map (fun price -> price.Gold * max 1 (item.Quantity / max 1 price.Lot))
            |> Option.defaultValue 0

        (gained played |> List.sumBy price) = -(partyGold played)
    | NotRefused(who, text) ->
        played.Page.Rolls
        |> List.forall (function
            | Refused(actor, reason) -> key actor <> who || not (reason.Contains text)
            | _ -> true)
    | AllOrNone facts ->
        // None of it: not a half or another sum either.
        facts |> List.forall (holds played) || facts |> List.forall (absent played)
    | May fact -> holds played fact || absent played fact
    | OnFirst _ -> true

/// Whether what the fact allows did not come at all.
and private absent (played: Played) (fact: Fact) : bool =
    let nothing = { Least = 0; Most = 0 }

    match fact with
    | Gold(who, _) -> holds played (Gold(who, nothing))
    | ThingWith(thing, _) ->
        things played.After thing
        |> List.forall (fun item ->
            played.Before.Items |> Map.exists (fun _ was -> was.Id = item.Id && was.Holder = item.Holder))
    | HitPoints(who, _) -> holds played (HitPoints(who, nothing))
    | Uses(who, pool, _) -> holds played (Uses(who, pool, nothing))
    | Xp _ -> holds played (Xp nothing)
    | PromisedNew _ -> (newPromises played).IsEmpty
    | QuestNew -> not (holds played QuestNew)
    | QuestIs(quest, isDone) -> holds played (QuestIs(quest, not isDone))
    | Attack(who, _, _) -> holds played (NoAttack(Some who))
    | Rolls(who, _, _, _) ->
        checks played
        |> List.forall (fun (actor, _, _, _, _) -> not (who = [ "any" ] || List.contains actor who))
    | _ -> not (holds played fact)

// ---------- What changed and no fact names ----------

/// The facts that stand inside others.
let rec private flat (fact: Fact) =
    match fact with
    | AllOrNone facts -> facts |> List.collect flat
    | May fact -> flat fact
    | OnFirst _ -> []
    | fact -> [ fact ]

/// Every change of the page that no fact of the line names, in words.
let unnamed (played: Played) (facts: Fact list) : string list =
    let facts = facts |> List.collect flat
    let any (test: Fact -> bool) = List.exists test facts
    let names (who: string) (id: CharacterId) = who = key id || (who = "party" && isHero played id)
    let was, now = played.Before, played.After
    let inFight = was.Combat.IsSome || now.Combat.IsSome

    let goldNamed id =
        any (function
            | Gold(who, _) -> names who id
            | _ -> false)

    /// Some gold may move, so the other side of it is no fault here (`Balance` asks for it).
    let goldMoves =
        any (function
            | Gold(_, change) -> change.Least <> 0 || change.Most <> 0
            | _ -> false)

    let thingNamed (item: Item) =
        any (function
            | ThingWith("any", _) -> true
            | ThingWith(thing, _)
            | Count(thing, _, _) -> named thing item.Id item
            | PaidFor -> (Srd.listed item.Name).IsSome
            | _ -> false)

    let acting =
        any (function
            | Attack _
            | Casts _ -> true
            | _ -> false)

    [ for person in was.Characters.Values do
          let name = key person.Id
          let isHero = isHero played person.Id

          match goldChange played person.Id with
          | 0 -> ()
          | change when not (goldNamed person.Id) && (isHero || not goldMoves) -> $"gold {name} {change:``+0;-0``}"
          | _ -> ()

          let hpNamed =
              any (function
                  | HitPoints(who, _) -> List.contains name who
                  | Hurt who -> who = name
                  | LifeIs(who, _) -> who = name
                  | _ -> false)

          match now.Characters.TryFind person.Id with
          | Some after ->
              let grown = after.Hp.Max - person.Hp.Max
              let change = ownChange played person.Id - (if grown > 0 then grown else 0)

              // A foe may be struck by a hero whom the line does not name, and a dying hero may wake on a 20.
              if
                  change <> 0
                  && not hpNamed
                  && (isHero || not (inFight || acting))
                  && not (person.Life = Down && after.Hp.Current <= 1)
              then
                  $"hp {name} {change:``+0;-0``}"

              if isHero then
                  for pool in after.Resources do
                      let before = person.Resources.TryFind pool.Key |> Option.map _.Current |> Option.defaultValue 0

                      let isNamed =
                          any (function
                              | Uses(who, named, _) -> who = name && named = pool.Key
                              | _ -> false)

                      if pool.Value.Current <> before && not isNamed && after.Level = person.Level then
                          $"uses {name} {pool.Key} {pool.Value.Current - before:``+0;-0``}"

                  let diceNamed =
                      any (function
                          | HitDice(who, _) -> who = name
                          | _ -> false)

                  if after.HitDice.Current <> person.HitDice.Current && not diceNamed && after.Level = person.Level then
                      $"hitdice {name} {after.HitDice.Current - person.HitDice.Current:``+0;-0``}"

                  let levelNamed =
                      any (function
                          | Level(who, _) -> who = name
                          | _ -> false)

                  if after.Level <> person.Level && not levelNamed then
                      $"level {name} {after.Level}"

                  for condition in after.Conditions.Keys do
                      let isNamed =
                          any (function
                              | HasCondition(who, named, _) -> who = name && named = $"%A{condition}"
                              | _ -> false)

                      // A foe's blow may bring a hero down.
                      if
                          not (person.Conditions.ContainsKey condition)
                          && not isNamed
                          && not (inFight || after.Life <> Alive)
                      then
                          $"on {name} %A{condition}"
          | None -> $"{name} is no longer there"

      for pair in now.Items do
          let item = pair.Value
          let before = was.Items.TryFind pair.Key
          let isOurs world item = inHand world item |> Option.exists (isHero played)
          let wasOurs = before |> Option.exists (isOurs was)
          let isOursNow = isOurs now item

          if
              (wasOurs || isOursNow)
              && not item.Kind.IsTreasure
              && (before |> Option.map (inHand was) <> Some(inHand now item)
                  || before |> Option.exists (fun was -> was.Quantity <> item.Quantity))
              && not (thingNamed item)
          then
              let holder = inHand now item |> Option.map key |> Option.defaultValue "nobody"
              $"thing {Id.item pair.Key} {holder}"

      for promise in newPromises played do
          let isNamed =
              any (function
                  | PromisedNew(from, _) -> from = key promise.From
                  | _ -> false)

          if not isNamed then
              $"promise {key promise.From} {promise.Amount}"

      for promise in was.Promises do
          let isNamed =
              any (function
                  | PromiseIs(from, _) -> from = key promise.From
                  | _ -> false)

          if
              promise.Open
              && not isNamed
              && not (now.Promises |> List.exists (fun now -> now.Id = promise.Id && now.Open))
          then
              $"promise {key promise.From} closed"

      for pair in now.Quests do
          let isNamed =
              any (function
                  | QuestIs(quest, _) -> Id.quest pair.Key = quest
                  | QuestNew -> not (was.Quests.ContainsKey pair.Key)
                  | _ -> false)

          match was.Quests.TryFind pair.Key with
          | None when not isNamed -> $"quest {Id.quest pair.Key} new"
          | Some before when before.Status <> pair.Value.Status && not isNamed ->
              $"quest {Id.quest pair.Key} %A{pair.Value.Status}"
          | _ -> ()

      // A foe beaten or gone brings XP by rule, on any page.
      let foesDone =
          was.Characters.Values
          |> Seq.exists (fun person ->
              person.Attitude = Hostile
              && person.Life = Alive
              && now.Characters.TryFind person.Id
                 |> Option.exists (fun after ->
                     after.Life <> Alive || after.Attitude <> Hostile || isGone played person.Id))

      for hero in heroes played do
          match xpOf played hero with
          | 0 -> ()
          | gained when not (any _.IsXp) && not foesDone -> $"xp {key hero.Id} +{gained}"
          | _ -> ()

      if now.PartyLocation <> was.PartyLocation && not (any _.IsAt) then
          $"place {Id.location now.PartyLocation}"

      if was.Combat.IsNone && now.Combat.IsSome && not acting && not (any _.IsFighting) then
          "a fight began"

      if
          was.Combat.IsNone
          && not (strikes played).IsEmpty
          && not (any (fun fact -> fact.IsAttack || fact.IsNoAttack || fact.IsAttacks))
      then
          "a hero struck"

      if minutes played > 60 && not (any (fun fact -> fact.IsMinutes || fact.IsRested || fact.IsAt)) then
          $"minutes {minutes played}" ]

// ---------- Won or lost ----------

/// Whom the facts have strike, cast or use something.
let actors (facts: Fact list) =
    facts
    |> List.collect flat
    |> List.choose (function
        | Attack(who, _, _)
        | Casts(who, _, _)
        | UsesFeature(who, _, _) -> Some(CharacterId who)
        | _ -> None)
    |> Set.ofList

/// How the line's roll went: its blow, if the facts have one, or else the checks that the facts ask for (a helper's own
/// roll is not the climb), or else any check of a hero. None: nothing was rolled.
let outcome (played: Played) (facts: Fact list) : bool option =
    let blows =
        facts
        |> List.choose (function
            | Attack(who, targets, _) ->
                attacksOf played
                |> List.tryFind (fun (attacker, target, _, _) ->
                    attacker = who && (targets = [ "any" ] || List.contains target targets))
                |> Option.map (fun (_, _, _, hit) -> hit)
            | _ -> None)

    if facts |> List.exists _.IsAttack then
        List.tryHead blows
    else
        let asked =
            facts
            |> List.collect flat
            |> List.collect (function
                | Rolls(who, skills, advantage, _) -> asRolled played who skills advantage
                | _ -> [])

        match (if asked.IsEmpty then checks played else asked) with
        | [] -> None
        | rolled -> Some(rolled |> List.exists (fun (_, _, _, _, won) -> won))
