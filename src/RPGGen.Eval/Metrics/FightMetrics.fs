/// Fight metrics (#105; docs/evals.md "Fights"): the marks read off round pages and the fight a story plays.
module RPGGen.Eval.FightMetrics

open System
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

/// Fight metrics (#105; docs/evals.md "Fights"), from the page records' combat fields (#95). Descriptive until the
/// noise runs on evals/scenarios/combat are done. A count that is an option is read from a page's Timings key that
/// ticket 5a writes: None means no page recorded it (not zero).
type FightMetrics =
    { RoundPages: int
      FightsStarted: int // FightBegan events
      FightEnds: FightEnd list // one per FightEnded event
      RoundsPerFight: int list // round pages per fight begun, finished or not
      UnfinishedFights: int // a fight still running when the story ends
      PartyTurns: int // party combatants on round pages (each has a turn every round)
      Defaulted: int // of them, members whose order came from code (Page.Defaulted)
      FoeTurns: int // foe combatants on round pages
      FoeFallbacks: int option // "foefallbacks": foe orders code changed (bad line, bad target, missing)
      HarmDropped: int option // "harmdropped": Resolver Damage dropped on round pages
      XpDropped: int option // "xpdropped": Resolver AwardXp dropped where code awards fight XP
      FoeAttackAsHazard: int // non-round pages: accepted weapon-type Damage ops while a Hostile NPC is present
      PcDowns: int
      PcDeaths: int
      PartyFell: int
      DownedRoundPages: int // round pages with a party member down all round (#115)
      DownedActing: int // of them, pages whose narration writes such a member acting (Metrics.downedActing)
      DownedActingBeat: int // of them, pages whose Resolver beat does
      ProneOnStanding: int // round pages' Prone on a combatant still standing who lost no contest (#117)
      UnarmedTurnPages: int // round pages with a combatant standing at the start whose dice have no attack (#210)
      AttackWithoutDice: int // of them, pages whose narration writes such a combatant attacking (Metrics.attackWithoutDice)
      AttackWithoutDiceBeat: int // of them, pages whose Resolver beat does
      ProneDropped: int option } // "pronedropped": Resolver Prone ops code dropped on round pages

// ---------- Fights (#105; docs/evals.md "Fights") ----------

/// The fight in force on a page: the one at its start, or (on the page that starts one) the one after it.
let private combatOn (before: World) (after: World) = before.Combat |> Option.orElse after.Combat

let private weaponTypes = set [ Piercing; Slashing; Bludgeoning ]

/// On a page that is not a round page: accepted Damage ops of a weapon type (a Fall is its own op, so not counted)
/// while a Hostile NPC who is not dead is at the party's place before or after the page. A foe's attack written
/// as a hazard; it should fall once fights start (StartFight, ticket 6).
let foeAttacksAsHazards (before: World) (after: World) (page: Page) =
    let hostilePresent (world: World) =
        world.Characters.Values
        |> Seq.exists (fun character ->
            character.Kind = NonPlayer
            && character.Attitude = Hostile
            && character.Life <> Dead
            && character.Location = world.PartyLocation)

    if page.Number = 0 || page.Round.IsSome || not (hostilePresent before || hostilePresent after) then
        0
    else
        let rejected = page.Rejected |> List.map _.Op

        page.Requested
        |> List.filter (fun op -> not (List.contains op rejected))
        |> List.filter (function
            | Damage(_, _, _, damageType) -> weaponTypes.Contains damageType
            | _ -> false)
        |> List.length

/// The party members down for the whole of a round page (#115): not Alive before it and not Alive after it.
let private downAllRound (before: World) (after: World) (combat: Combat) =
    let down (world: World) id = world.Characters.TryFind id |> Option.exists (fun character -> character.Life <> Alive)

    combat.Order
    |> List.filter (fun combatant -> combatant.Side = PartySide)
    |> List.map _.Id
    |> List.filter (fun id -> down before id && down after id)

/// Verbs of acting in a fight, present and past.
let private actingVerbs =
    [ "swings"
      "swung"
      "strikes"
      "struck"
      "slashes"
      "slashed"
      "stabs"
      "stabbed"
      "lunges"
      "lunged"
      "attacks"
      "attacked"
      "rises"
      "rose"
      "stands"
      "stood"
      "springs"
      "sprang"
      "leaps"
      "leapt"
      "charges"
      "charged"
      "shouts"
      "shouted"
      "dodges"
      "dodged"
      "runs"
      "ran"
      "raises"
      "raised"
      "draws"
      "drew"
      "thrusts"
      "parries"
      "parried"
      "fires"
      "fired"
      "looses"
      "loosed"
      "hurls"
      "hurled"
      "throws"
      "threw"
      "casts"
      "scrambles"
      "scrambled"
      "blocks"
      "blocked"
      "ducks"
      "ducked"
      "grabs"
      "grabbed"
      "drives"
      "drove"
      "slams"
      "slammed"
      "bashes"
      "bashed"
      "shoves"
      "shoved"
      "kicks"
      "kicked"
      "fights"
      "fought"
      "aims"
      "aimed"
      "sidesteps"
      "sidestepped"
      "roars"
      "roared"
      "yells"
      "yelled"
      "bellows"
      "bellowed"
      "lashes"
      "lashed"
      "hacks"
      "hacked"
      "rushes"
      "rushed"
      "darts"
      "darted"
      "surges"
      "surged"
      "cleaves"
      "swipes"
      "swiped"
      "jabs"
      "jabbed"
      "steps"
      "stepped"
      "advances"
      "advanced"
      "retreats"
      "retreated"
      "pleads"
      "pleaded"
      "begs"
      "begged"
      "calls"
      "called"
      "reaches"
      "reached"
      "crawls"
      "crawled"
      "moves"
      "moved"
      "flies"
      "flew"
      "whistles"
      "whistled"
      "speaks"
      "spoke"
      "says"
      "said" ]

/// Parts of a downed body that move on their own ("Mira's chest rises"): never an act.
let private bodyWords =
    [ "chest"
      "breath"
      "breathing"
      "breaths"
      "eyes"
      "eyelids"
      "head"
      "pulse"
      "body"
      "form"
      "blood"
      "lips"
      "heart" ]

/// The party members of `members` that a text writes as acting (#115): a name (in full, or its first or last word)
/// then, at most one word apart (an adverb, "still", "then", "again", "now") or as the owner of one thing ("Mira's
/// blade slashes", not a part of the body), a verb of acting or speaking; or "Mira's voice". Words tuned by hand on
/// the downed pages of `20261209-194100-5a-combat-a` and `-233528-5a3-combat-a`. A heuristic: information, read by hand before it is trusted.
let downedActing (world: World) (members: CharacterId list) (text: string) =
    let verbs = String.Join("|", actingVerbs)
    let body = String.Join("|", bodyWords)

    let acting (name: string) =
        Regex.IsMatch(
            text,
            $@"\b{Regex.Escape name}\b(?:['’]s\s+voice\b|(?:['’]s\s+(?!(?:{body})\b)[a-z]+)?\s+(?:[a-z]+ly\s+|still\s+|then\s+|again\s+|now\s+)?(?:{verbs})\b)",
            RegexOptions.IgnoreCase
        )

    members
    |> List.filter (fun id ->
        world.Characters.TryFind id
        |> Option.exists (fun character ->
            let parts = character.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            [ character.Name; Array.head parts; Array.last parts ] |> List.distinct |> List.exists acting))

/// On a round page (#117): Prone added to a combatant who is Alive at the page's end and lost no contest on it (a
/// won shove may knock its loser down) and was hit by no creature whose attack does it (#346: a wolf's bite); no other
/// hit does. Prone that comes with falling Down is not counted, nor is a
/// member who went Down on this page and rose on a natural 20 (she is Alive at the end but keeps Prone by the rules).
let proneOnStanding (after: World) (combat: Combat) (page: Page) =
    let knocksProne attacker line =
        after.Characters.TryFind attacker
        |> Option.exists (fun foe -> foe.StatBlock |> Srd.hasTrait (Srd.KnocksProne line))

    let knockedDown =
        page.Rolls
        |> List.choose (function
            | Contested(_, _, opponent, _, true) -> Some opponent
            | Attacked(attacker, target, line, _, _, true, _, _) when knocksProne attacker line -> Some target
            | _ -> None)
        |> Set.ofList

    let wentDown =
        page.Events
        |> List.choose (function
            | LifeChanged(who, Down) -> Some who
            | _ -> None)
        |> Set.ofList

    let inFight id = combat.Order |> List.exists (fun combatant -> combatant.Id = id)

    page.Events
    |> List.filter (function
        | ConditionAdded(who, Prone, _) ->
            inFight who
            && not (knockedDown.Contains who)
            && not (wentDown.Contains who)
            && after.Characters.TryFind who |> Option.exists (fun character -> character.Life = Alive)
        | _ -> false)
    |> List.length

/// The turns of a round page with no attack in the dice (`ToldBlows.unarmedTurns`).
let unarmedTurns (before: World) (page: Page) (combat: Combat) =
    ToldBlows.unarmedTurns before page.Rolls page.Actions combat

/// Who a round page's text writes as attacking without dice (`ToldBlows.withoutDice`, #210).
let attackWithoutDice (before: World) (combat: Combat) (page: Page) (text: string) =
    ToldBlows.withoutDice before combat page.Rolls page.Actions text

/// A count a later ticket writes into a page's Timings (the "falldropped" pattern); None if no page has the key.
let private recorded (key: string) (pages: Page list) =
    let counts = pages |> List.choose (fun page -> page.Timings.TryFind key)
    if counts.IsEmpty then None else Some(counts |> List.sumBy int)

let fightOf (pages: Page list) (worlds: World list) =
    let indexed = [ for index in 1 .. pages.Length - 1 -> index, pages[index] ]
    let roundPages = indexed |> List.filter (fun (_, page) -> page.Round.IsSome)
    let events = pages |> List.collect _.Events

    // A fight that begins and ends on one page is in neither world: take it from the page's FightBegan (#139).
    let fightAt index =
        combatOn worlds[index - 1] worlds[index]
        |> Option.orElse (
            pages[index].Events
            |> List.tryPick (function
                | FightBegan combat -> Some combat
                | _ -> None)
        )

    let sides side =
        roundPages
        |> List.sumBy (fun (index, _) ->
            fightAt index
            |> Option.map (fun combat ->
                combat.Order |> List.filter (fun combatant -> combatant.Side = side) |> List.length)
            |> Option.defaultValue 0)

    let starts =
        events
        |> List.choose (function
            | FightBegan combat -> Some combat.StartedOnPage
            | _ -> None)

    let roundsByFight =
        roundPages
        |> List.choose (fun (index, _) -> fightAt index |> Option.map _.StartedOnPage)
        |> List.countBy id
        |> Map.ofList

    let party =
        worlds |> List.tryLast |> Option.map (fun world -> set world.Party) |> Option.defaultValue Set.empty

    let lifeChanges life =
        events
        |> List.filter (function
            | LifeChanged(who, changed) -> changed = life && party.Contains who
            | _ -> false)
        |> List.length

    let ends =
        events
        |> List.choose (function
            | FightEnded ending -> Some ending
            | _ -> None)

    // Round pages with a party member down all round, and who.
    let downedPages =
        roundPages
        |> List.choose (fun (index, page) ->
            fightAt index
            |> Option.map (downAllRound worlds[index - 1] worlds[index])
            |> Option.filter (List.isEmpty >> not)
            |> Option.map (fun members -> index, page, members))

    // Round pages where someone standing at the round's start made no attack (#210), and the page's fight.
    let unarmedPages =
        roundPages
        |> List.choose (fun (index, page) ->
            fightAt index
            |> Option.filter (unarmedTurns worlds[index - 1] page >> List.isEmpty >> not)
            |> Option.map (fun combat -> index, page, combat))

    { RoundPages = roundPages.Length
      FightsStarted = starts.Length
      FightEnds = ends
      RoundsPerFight = starts |> List.map (fun start -> roundsByFight.TryFind start |> Option.defaultValue 0)
      UnfinishedFights = worlds |> List.tryLast |> Option.filter _.Combat.IsSome |> Option.count
      PartyTurns = sides PartySide
      Defaulted =
        roundPages
        |> List.sumBy (fun (_, page) -> page.Defaulted |> Option.map List.length |> Option.defaultValue 0)
      FoeTurns = sides FoeSide
      FoeFallbacks = recorded "foefallbacks" (List.map snd roundPages)
      HarmDropped = recorded "harmdropped" (List.map snd roundPages)
      XpDropped = recorded "xpdropped" (List.map snd indexed)
      FoeAttackAsHazard =
        indexed
        |> List.sumBy (fun (index, page) -> foeAttacksAsHazards worlds[index - 1] worlds[index] page)
      PcDowns = lifeChanges Down
      PcDeaths = lifeChanges Dead
      PartyFell = ends |> List.filter ((=) FightEnd.PartyFell) |> List.length
      DownedRoundPages = downedPages.Length
      DownedActing =
        downedPages
        |> List.filter (fun (index, page, members) -> not (downedActing worlds[index] members page.Narration).IsEmpty)
        |> List.length
      DownedActingBeat =
        downedPages
        |> List.filter (fun (index, page, members) -> not (downedActing worlds[index] members page.Beat).IsEmpty)
        |> List.length
      ProneOnStanding =
        roundPages
        |> List.sumBy (fun (index, page) ->
            fightAt index
            |> Option.map (fun combat -> proneOnStanding worlds[index] combat page)
            |> Option.defaultValue 0)
      UnarmedTurnPages = unarmedPages.Length
      AttackWithoutDice =
        unarmedPages
        |> List.filter (fun (index, page, combat) ->
            not (attackWithoutDice worlds[index - 1] combat page page.Narration).IsEmpty)
        |> List.length
      AttackWithoutDiceBeat =
        unarmedPages
        |> List.filter (fun (index, page, combat) ->
            not (attackWithoutDice worlds[index - 1] combat page page.Beat).IsEmpty)
        |> List.length
      ProneDropped = recorded "pronedropped" (List.map snd roundPages) }
