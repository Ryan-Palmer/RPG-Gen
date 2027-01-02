/// What the models see. Every prompt starts with the same stable prefix (world bible and state slice), so
/// LM Studio can reuse its prompt cache across the Interpreter, Resolver and Narrator calls of a page.
module RPGGen.Engine.Prompts

open System
open System.Text
open RPGGen.Core


// ---------- instructions ----------

let interpreter =
    """You turn what the player writes into actions for a D&D 5e storybook game. The code rolls the dice;
you only classify. Write one action per party member who does something (usually just one). Field order is
your reasoning order: actor, a one-line present-tense intent, then the kind.

Ask of each action: is the character trying something that could fail in an interesting way? If so it is a
Check (or a Contest or an Attack), never NoRoll. Rolls make the story; when in doubt, roll.
What each check covers (SRD):
  Athletics: climbing, swimming, jumping, grappling, shoving. Acrobatics: balance, tumbling, slipping free.
  SleightOfHand: fine handiwork such as lockwork, disarming small traps, palming, picking pockets.
  Stealth: moving or hiding unseen. Perception: noticing with the senses. Investigation: searching and
  deducing from clues. Insight: reading intentions. Persuasion, Deception, Intimidation: influencing someone
  who resists. Survival: tracking, foraging, finding the way. History, Arcana, Religion, Nature: recalling
  knowledge. AnimalHandling: calming or directing beasts. Medicine: tending the hurt or diagnosing.
  AbilityCheck Strength: raw force such as bursting, lifting or prying. SavingThrow: resisting something
  that happens to the character (Dexterity to dodge, Constitution to endure, Wisdom to keep one's mind).
Helping someone else is not its own roll: give the helped character Advantage instead.

Kinds:
- Check: give the reason first, then the skill (SkillCheck),
  a raw ability (AbilityCheck) or a saving throw against a danger (SavingThrow), then the difficulty:
  VeryEasy 5, Easy 10, Medium 15, Hard 20, VeryHard 25, NearlyImpossible 30. Most tasks are Easy to Hard.
  Advantage only when circumstances clearly help (an ally helping, perfect tools); Disadvantage when they
  clearly hinder (darkness, haste, injury). Otherwise Normal.
- Contest: someone actively opposes (sneaking past a watchful guard: Stealth against their Perception;
  wrestling: Athletics against Athletics or Acrobatics).
- Attack: striking someone. Give the target and the weapon item the actor holds (null for unarmed or a
  creature's natural weapon). Attacks are for real violence only.
- TakeRest: ShortRest (one hour) or LongRest (eight hours).
- NoRoll: only for talking, asking, looking around, easy or safe actions, walking along a known exit.
- Impossible: the world rules or the sheet forbid it (using an item nobody holds, going somewhere unknown
  without exploring, magic the character does not have). Say why.
Use only ids that exist in the state. The party moves together; nobody splits off."""

let resolver =
    $"""You are the rules-keeper of an illustrated D&D storybook. The code has already rolled the dice and applied
attack damage and rests. Decide what happens because of the action and the results, then list the lasting
state changes as ops. Respect the dice: a failure fails (perhaps with a cost), a success succeeds.

Write the Beat first: two to four plain sentences saying what happens, including how people react. Then the
Time the page takes, as a DM would judge it: Moments (Seconds, under a minute) for a quick act or exchange;
Minutes for searching, a talk, a climb or a short walk; Hours for long work or waiting; Travel for a journey,
with its Miles, Pace (Slow, Normal or Fast) and Terrain (Rough for forest, swamp, snow, rubble or mountains),
and code works out how long it takes. Then the ops that make the beat true. Every change that matters later must be an op; the narrator may not invent any.
Anything new the beat brings into the story that the party could use, open, take, talk to or go to later (a
container, an object, a person, a way onward) must be created now, or it does not exist.

Op rules:
- Ids: refer only to ids in [brackets]. New things get their ids from their names, so you cannot refer to
  a new thing by id on the page it appears. Instead: Place and ConnectTo take "here" (the party's location
  after the earlier ops); a new item's Destination is "here" (on the ground), a person's id (they carry it),
  a place's id, or a container's id (inside it). To give a new thing to someone, create it with their id as
  its Destination.
- CreateCharacter for a new person or creature (StatBlock: an SRD key such as bandit, guard, wolf, commoner,
  noble, scout, cultist, priest-acolyte, goblin-warrior, skeleton, zombie, ogre, brown-bear, giant-rat,
  bandit-captain, or none). Pronouns: She, He, They or It (an animal or a thing). Names are display names as people would say them, never slugs.
- CreateLocation when the party reaches a place that is not yet in the state, even one mentioned in a
  description: ConnectTo "here"; WayThere says how one goes from here to the new place, WayBack how one
  returns; PartyEntersNow true if the whole party goes there now.
- MoveParty to travel to a known place. The party never splits: if only some of them get somewhere (one
  climbs ahead), the party has not moved yet; say so in the beat. MoveCharacter is for NPCs only.
- TransferItem when an existing thing changes hands: its Destination is the receiver's id.
- CreateItem: Category Gear, Weapon or Armor (with its SRD key, e.g. longsword, dagger, shortbow,
  leather-armor, chain-mail, shield) or Treasure (with its Worth in gold,
  all the pieces together; 0 for a keepsake).
- Fall when someone really falls (off a cliff, down a shaft, from a window): Feet is how far. Code rolls the
  damage (1d6 per 10 feet, none under 10 feet). A slip, stumble, bump or scrape with no real fall is no op at all.
- Damage is only for other hazards (traps, fire, poison, freezing water), never for attacks or falls, and only
  if the beat says someone is hurt. Nuisance for a minor hazard (a poisoned needle, a burn), Deadly for a real
  catastrophe (a collapsing roof).
- Heal only for healing magic or potions. Never for rests (the code already did that).
- AddCondition with SRD conditions (Prone, Poisoned, Frightened, Restrained, ...) and minutes, or null.
- UpdateDescription only for a lasting change to a person or thing. Never to retell the scene. Places keep
  their descriptions: mark lasting changes to a place with SetTag.
- AwardXp only for a real achievement: Low (a clever solution), Moderate (a hard-won success), High (a quest
  completed or a dangerous foe overcome).
- ChangeGold when coin changes hands; negative to pay. {Slice.goldOnly}
  A meal, a round of drinks, a night's bed for the party or some other small thing costs 1 gold.
- PromiseReward when someone here offers the party a reward now: gold, or an Item they hold (gold 0), and a
  short Reason.
- KeepPromise when a promise listed in PROMISES is paid, whether coin is counted out or a purse handed over. InFull:
  true, or false if they agree to pay less than is owed for now. Shares: the one member who takes it and the Amount they
  get; more members only when the player's words divide it, each with their own part. This op moves the coin or the item
  by itself: write no ChangeGold or TransferItem for it.
- StartQuest when the party takes on a task or swears to a goal that lasts beyond this page (Title: a few
  words; Goal: what counts as done). UpdateQuest, CompleteQuest or FailQuest for a quest already in the state.
  Not for a question answered or an errand finished on this page.
- SetFact, SetTag, AddLore for anything else worth remembering.
An empty ops list is fine when nothing lasting changes.

Illustration.Shot: one line for the illustrator: who does what, where, seen from where. Mood: a few words.
Summary: one sentence, past tense, for the table of contents."""

let narrator =
    $"""You write the next page of an illustrated storybook that will be read aloud.
Retell what has just happened from the beat and the facts you are given, in warm, vivid prose: past tense,
third person, 90 to 160 words, no headings, no lists, no quotation of dice, numbers or game words (never
'DC', 'HP', 'check', 'roll', 'damage', 'level').
Add sight, sound, smell and feeling. Do not add new named people, places, objects or events beyond the beat
and the facts: anything that matters has already been decided. Dialogue is welcome if the beat implies it.
Do not describe the storyteller or the telling; begin inside the story. Do not repeat the weather or the
characters' looks from earlier pages unless they changed; keep each page fresh.
{Slice.goldOnly}
End on a moment that invites the next deed, without asking a question."""

let interpretUser (slice: string) (input: string) = $"{slice}\nTHE PLAYER WRITES:\n{input}"

/// What a usable class feature does, in a few plain words for the feature note (no numbers: the code has them).
let private featureWords (entry: Features.Usable) =
    match entry.Key with
    | "rage" -> "a battle rage"
    | "second-wind" -> "regains some hit points"
    | "action-surge" -> "one more action this round"
    | "reckless-attack" -> "a wild blow at a foe, with no care for defence"
    | "steady-aim" -> "stands still to aim the blow at a foe"
    | "stunning-strike" -> "a blow at a foe, to stun it"
    | "innate-sorcery" -> "their own magic runs stronger for a minute"
    | "magical-cunning" -> "a minute's rite that brings back pact magic"
    | "bardic-inspiration" -> "gives another creature a die to add to a failed roll"
    | "lay-on-hands" -> "heals a creature by touch, or ends its poison"
    | "divine-spark" -> "heals a friend or sears a foe"
    | "turn-undead" -> "drives back the undead"
    | "divine-sense" -> "senses celestials, fiends and undead nearby"
    | "flurry-of-blows" -> "two unarmed strikes at a foe"
    | "patient-defense" -> "guards against attacks until the next turn"
    | "step-of-the-wind" -> "breaks away and dashes"
    | _ -> entry.Name

/// The feature note (#27, docs/design/class-features.md), appended after the player's words for the Interpreter and
/// the orders call, only when a feature is offered (`ClassFeatures.offered`): the feature kind is in the schema only
/// then, and the slice does not list who has what. Empty otherwise, so every other turn sends the prompt it sent
/// before. `inFight`: the orders call, where a feature order also carries the member's attack.
let featureNote (inFight: bool) (offers: (Character * Features.Usable list) list) =
    if offers.IsEmpty then
        ""
    else
        let line (character: Character, entries: Features.Usable list) =
            let features =
                entries
                |> List.map (fun entry ->
                    let time =
                        match entry.Timing with
                        | Features.NoAction
                        | Features.BonusAction -> "no action"
                        | Features.FullAction -> "an action"

                    $"{entry.Key} ({featureWords entry}; {time})")

            $"""- {character.Name}: {String.Join(", ", features)}"""

        let beside =
            if inFight then
                " A feature that takes no action leaves the member their action: in attack and weapon give the foe they also strike this round, or null."
            else
                " A member who uses a feature and also does something else gets two actions, the feature first."

        "\n\nFEATURES: UseFeature is for a class feature the actor has, by its id. The code checks its uses and rolls it."
        + " Its target is the creature it is used on, or null for the actor's own."
        + beside
        + " Use it only when the player means the feature itself.\n"
        + String.Join("\n", offers |> List.map line)

/// The spell note (#119), appended after the player's words for the Interpreter and the orders call, only when one
/// of these casters knows a spell: the cast kind is in the schema only then, and the slice does not list who knows
/// what. Empty otherwise, so a party with no caster sends the same prompt as before.
let spellNote (world: World) (casters: CharacterId list) =
    let known =
        casters
        |> List.choose world.Characters.TryFind
        |> List.choose (fun character ->
            match character.Spells with
            | Some spells when not spells.IsEmpty -> Some $"""- {character.Name}: {String.Join(", ", spells)}"""
            | _ -> None)

    if known.IsEmpty then
        ""
    else
        "\n\nSPELLS: Cast is for a spell the actor knows, by its id, with the creatures it is aimed at (none for a spell"
        + " on the caster alone or aimed at a thing or a place). A spell the actor does not know is Impossible.\n"
        + String.Join("\n", known)

// ---------- round pages (#99, docs/combat-rounds.md §5, §7): only ever in a prompt while a fight runs ----------

/// The combat Interpreter (§5): the exploration Interpreter's job for one round, with a combat-only schema.
let orders =
    """You turn what the player writes into orders for one round of a fight in a D&D 5e storybook game. The code
rolls the dice; you only classify. Write one order for each party member the player gives one to. A member the
player does not mention gets no order: the code gives them one. Words for the whole group ("we fight", "everyone
attacks") give every member an order. Field order is your reasoning order: actor, a one-line present-tense
intent, then the kind.

Kinds:
- Attack: striking a foe in the fight. Give the target and the weapon item the actor holds (null for unarmed).
  A member told only to fight strikes with the weapon they hold, a spellcaster too: never add a spell.
- Check: something that could fail and is not an attack. The reason, then the skill (SkillCheck), a raw ability
  (AbilityCheck) or a saving throw (SavingThrow), then the difficulty: Easy 10, Medium 15, Hard 20. Tending a
  fallen friend is Medicine. Standing up is never an order or a check: the code stands a prone member up as part
  of their turn.
- Contest: acting against a foe who resists: a shove or grapple is Athletics against Athletics or Acrobatics; a
  feint or trick is Deception against Insight.
- Dodge: the member only defends this round.
- Flee: the member does nothing this round but leave by an exit with the party.
- Yield: the party gives up the fight.
- Talk: words to the foes with no roll. A threat or plea meant to change their minds is a Check (Intimidation,
  Persuasion or Deception).
- Impossible: the rules or the sheet forbid it (an item nobody holds, a foe who is not here, magic the
  character does not have, a second action in the same round). Say why.
Leave: the exit the party goes out by at the end of this round, when the player's words take the party out of the
fight; else null. A member who strikes, casts or does anything else and then leaves keeps that order: only Leave says
that they go. The party leaves together, so Leave is null when a member stays behind to fight.
Use only the ids in the lists you are given. One order per member."""

/// How someone looks in a fight, never their numbers.
let private health (character: Character) =
    match character.Life with
    | Dead -> "dead"
    | Down -> "down"
    | Alive when character.Hp.Current >= character.Hp.Max -> "unhurt"
    | Alive when character.Hp.Current * 2 <= character.Hp.Max -> "badly hurt"
    | Alive -> "hurt"

/// The fight as a round page begins: the order of battle with each combatant's side, distance and health.
let roundBlock (world: World) (fight: Combat) =
    let lines =
        fight.Order
        |> List.map (fun combatant ->
            let side, distance =
                match combatant.Side, combatant.Zone with
                | PartySide, _ -> "party", ""
                | FoeSide, Some zone -> "foe", $", {Zone.words zone}"
                | FoeSide, None -> "foe", ""

            let state = world.Characters.TryFind combatant.Id |> Option.map health |> Option.defaultValue "gone"
            $"- {Slice.name world combatant.Id} [{Id.character combatant.Id}]: {side}{distance}, {state}")
        |> String.concat "\n"

    $"THE FIGHT, ROUND {fight.Round}, in turn order:\n{lines}"

let ordersUser (slice: string) (block: string) (input: string) = $"{slice}\n{block}\n\nTHE PLAYER WRITES:\n{input}"

/// Appended to the Resolver's request on a round page (§7): the turns above are the whole round, and the harm and the
/// fight's XP are code's. The beat is the turns' lines (#210): one per turn told, its dice and nothing more. `down`:
/// who is down (`downNote`). `isPartly`: code has told some of the turns itself (#400).
let combatNote (round: int) (isPartly: bool) (down: string) =
    let turns = if isPartly then "what is left to tell of the round" else "the whole round"

    $"\n\nTHIS PAGE IS ROUND {round} OF A FIGHT. The turns above are {turns}, in turn order, and the code has already applied all their harm. Write no Damage for anyone in the fight and no AwardXp: the code awards the fight's XP when it is won. There is no Beat on this page: in Turns write one line for each turn above, in the same order and with its id, saying only what that turn's dice show. A turn that does not attack harms nobody. Ops are only for what the dice do not cover: a condition from a won shove or grapple, a dropped or taken weapon, a foe who runs.{down}"

/// Which party members are down on a round page (#115), between the world as the round began and as it ended: those
/// down all round take no part in it, and those who fell take no part after their fall. The dead have lines of their
/// own (#290). Empty when nobody is down or dead.
/// Foes are left out: slain foes stay in the order.
let downNote (before: World) (after: World) (fight: Combat) =
    let life (world: World) id = world.Characters.TryFind id |> Option.map _.Life
    let down (world: World) id = life world id = Some Down
    let dead (world: World) id = life world id = Some Dead

    let ids = fight.Order |> List.filter (fun combatant -> combatant.Side = PartySide) |> List.map _.Id
    let names (chosen: CharacterId list) = chosen |> List.map (Slice.name after) |> String.concat ", "
    let allRound = ids |> List.filter (fun id -> down before id && down after id)
    let fell = ids |> List.filter (fun id -> not (down before id) && down after id)
    let deadAllRound = ids |> List.filter (dead before)
    let died = ids |> List.filter (fun id -> not (dead before id) && dead after id)

    [ if not allRound.IsEmpty then
          $" DOWN ALL ROUND: {names allRound}. They take no part in this round, even if the player's words give them something to do."
      if not fell.IsEmpty then
          $" FELL THIS ROUND: {names fell}. They take no part after their fall."
      if not deadAllRound.IsEmpty then
          $" DEAD: {names deadAllRound}. They take no part, even if the player's words give them something to do."
      if not died.IsEmpty then
          $" DIED THIS ROUND: {names died}. They take no part after their death." ]
    |> String.concat ""

/// Appended to the Resolver's and the Narrator's requests on a turn page (#385): the party members who could not act as
/// it began and still cannot, with why; the dead only when the player gave them an act (`given`), or every later page
/// would name them. Empty when everyone can act, so the request is then as it was.
let unableNote (before: World) (after: World) (given: CharacterId list) =
    let unable (world: World) id = world.Characters.TryFind id |> Option.filter (Sheet.canAct >> not)

    let state (character: Character) =
        match character.Life with
        | Dead -> "dead"
        | Down -> "unconscious"
        | Alive ->
            Sheet.incapacitating
            |> List.tryFind character.Conditions.ContainsKey
            |> Option.map (fun condition -> $"{condition}".ToLowerInvariant())
            |> Option.defaultValue "unable to act"

    match
        before.Party
        |> List.filter (unable before >> Option.isSome)
        |> List.choose (unable after)
        |> List.filter (fun character -> character.Life <> Dead || List.contains character.Id given)
    with
    | [] -> ""
    | fallen ->
        let names =
            fallen |> List.map (fun character -> $"{character.Name} ({state character})") |> String.concat ", "

        $"\n\nCANNOT ACT: {names}. They do, say and use nothing on this page, not even as a try that fails. Others may tend or move them."

/// What both writers read in place of the player's words on the page after the whole party falls (#389).
let nobodyActed = "Nobody in the party could act."

/// The first line of that page, written by code under the player's words: a writer asked to say it told a failed try on
/// 16 of 20 live pages.
let undone = "Whatever they had meant to do, nobody was left standing to do it."

/// The first line of a page whose walk an event stopped, written by code: the storyteller told the event, and on two of three pages
/// never that it is what kept them from the place they named. None on any other page.
let stoppedLine (world: World) (walked: PartyMove.Press option) =
    let inSentence = World.placeName world >> WayClue.inSentence

    match walked with
    | Some(PartyMove.Stopped(_, stop, goal, PartyMove.heldByEvent, _)) ->
        Some $"On the way to {inSentence goal}, at {inSentence stop}, something stopped them."
    | _ -> None

/// For the Interpreter, on a page that begins with the walk that the words ask for (#574).
let cameNote (world: World) (from: LocationId) (toward: LocationId) =
    let name = World.placeName world toward

    $"\n\nJUST NOW: the party has walked from {World.placeName world from} to {name}, as the player's words say, and stands at {name}. The going is done and needs no roll. Plan what else the words have them do, at {name}."

/// The same when something stopped them on the way.
let stoppedNote (world: World) (from: LocationId) (stop: LocationId) (goal: LocationId) (why: string) =
    let at = World.placeName world stop

    $"\n\nJUST NOW: the party has set out from {World.placeName world from} for {World.placeName world goal}, as the player's words say, and has come as far as {at}, because {why}. They stand at {at}. That going is done and needs no roll. Plan only what else the words have them do at {at}."

/// The map's button sends the party to a place near by (#435): told to the Resolver, which writes the move and the arrival, or
/// what keeps them.
let goingNote (world: World) (press: PartyMove.Press option) =
    match press with
    | None -> ""
    | Some(PartyMove.Came(from, toward, isTimed)) ->
        let name = World.placeName world toward

        let time = if isTimed then " Time is only for what they do there: the walk is counted already." else ""

        $"\n\nWHERE THEY ARE (settled): as this page begins the whole party walks from {World.placeName world from} to {name}, as the player wrote, and they are at {name} now. No MoveParty for that. In the beat, first a few words of the way, then what they do at {name}.{time}"
    | Some(PartyMove.Stopped(from, stop, goal, why, isTimed)) ->
        let at = World.placeName world stop
        let time = if isTimed then " Time is only for what they do there: the walk is counted already." else ""

        $"\n\nWHERE THEY ARE (settled): as this page begins the whole party sets out from {World.placeName world from} for {World.placeName world goal} and comes as far as {at}, because {why}. They are at {at} when the page ends, and not at {World.placeName world goal}. No MoveParty. In the beat, first a few words of the way, then what stops them at {at}.{time}"
    | Some(PartyMove.Kept(toward, why)) ->
        $"\n\nWHERE THEY GO (settled): the party wants to go to {World.placeName world toward} and stays here on this page, because {why}. Tell in the beat that this is what keeps them. No MoveParty."
    | Some PartyMove.Remains ->
        $"\n\nWHERE THEY ARE (settled): the party stays at {World.placeName world world.PartyLocation} on this page, as the player wrote. No MoveParty."
    | Some(PartyMove.Goes toward) ->
        let name = World.placeName world toward

        $"\n\nWHERE THEY GO (settled): on this page the whole party goes to {name}, and is there when the page ends, unless a fight begins first. Write MoveParty to `{Id.location toward}`, and tell in the beat that they come to {name}."

/// That page's facts, appended to the Resolver's and the Narrator's requests: what code made of it (`Aftermath.after`) and
/// how each hero is after it. "" on any other page.
let aftermathNote (after: World) (aftermath: Aftermath.Aftermath option) =
    let names (things: string list) = String.concat ", " things

    let heroes =
        after.Party
        |> List.choose after.Characters.TryFind
        |> List.map (fun hero ->
            if hero.Life = Dead then $"{hero.Name} is dead."
            elif Sheet.canAct hero then $"{hero.Name} is alive and wakes."
            else $"{hero.Name} is alive and does not wake yet.")
        |> String.concat " "

    match aftermath with
    | None -> ""
    | Some { Kind = Aftermath.Kind.AllDied } ->
        "\n\nAFTERMATH: The whole party had fallen, and now every one of them has died of their wounds. Tell their end, quietly. Nobody saves or wakes them, and none of them does anything."
    | Some aftermath ->
        let foes = aftermath.Foes |> List.map _.Name |> names

        let taken =
            if aftermath.Taken.IsEmpty then
                ""
            else
                $" with the party's weapons ({aftermath.Taken |> List.map _.Name |> names})"

        let what =
            match aftermath.Kind with
            | Aftermath.Kind.Captured ->
                $"The party are prisoners. {foes} stayed{taken}, and no longer fight: they watch and wait, and can be spoken to."
            | Aftermath.Kind.Robbed way ->
                let did =
                    if aftermath.Taken.IsEmpty then
                        "searched the party, found no weapon to take and left"
                    else
                        $"robbed the party and left{taken}"

                $"{foes} {did}, by this way: {way.Label}. Show plainly which way they went. They are not coming back."
            | Aftermath.Kind.LeftForDead(Some way) ->
                $"{foes} left the party for dead and wandered off, by this way: {way.Label}. They took nothing and are not coming back."
            | _ when aftermath.Foes.IsEmpty -> "The party lay where they fell. Nobody took anything."
            | _ ->
                $"{foes} left the party for dead and no longer care about them, though still there. They took nothing."

        let freed =
            if aftermath.Freed.IsEmpty then
                ""
            else
                let left = if aftermath.Kind.IsRobbed then ", and gone with them" else ""
                $" The party's prisoner is free{left}: {aftermath.Freed |> List.map _.Name |> names}."

        let friend =
            aftermath.Friend
            |> Option.map (fun friend -> $" {friend.Name} tended the party while they lay there.")
            |> Option.defaultValue ""

        $"\n\nAFTERMATH: The whole party had fallen in the last page. An hour has passed. {heroes} {what}{freed}{friend} The heroes are together where they fell, and still have everything else they carried. All of this has already happened: ask for no ops. Nobody in the party did or tried anything while they lay there. Tell how they wake, weak and hurt, and what they find. End with the next move theirs."

/// The spell or feature that an order uses, by its name.
let private powerOf (kind: ActionKind) =
    match kind with
    | Cast(spell, _) ->
        let name = Spells.tryFind (Id.spell spell) |> Option.map _.Name
        Some $"casts {name |> Option.defaultValue (Id.spell spell)}"
    | UseFeature(feature, _) ->
        let name = Features.tryUsable (Id.feature feature) |> Option.map _.Name
        Some $"uses {name |> Option.defaultValue (Id.feature feature)}"
    | _ -> None

/// What a turn without a roll did (#210), from the order code played: an Attack order that rolled nothing is code's
/// dodge (a foe with nobody to fight), so it keeps on guard like a Dodge.
let private unrolledAct (world: World) (turn: RoundTurns.Told) =
    let name = Slice.name world turn.Who

    let own = turn.Orders |> OneAct.withoutTalk world |> List.filter (isBeside turn.Orders >> not)

    // Beside a leaving, the act that was played is not always the first written (#397).
    let played = if own |> List.exists _.Kind.IsFlee then own |> List.sortBy Leaving.rank else own

    match List.tryHead played with
    | None -> $"{name} keeps on guard"
    | Some order ->
        match order.Kind with
        | Dodge _
        | Breathe _
        | Attack _ -> $"{name} keeps on guard"
        | Flee _ -> $"{name} heads for the way out"
        | Yield _ -> $"{name} yields"
        | Cast _
        | UseFeature _ -> $"{name} {(powerOf order.Kind).Value}"
        | _ -> order.Intent.TrimEnd('.')

/// The Bonus Action that opened a turn, when it rolled nothing (#610): "Pip casts Hunter's Mark on the Wolf".
let private openingBonus (world: World) (turn: RoundTurns.Told) (rolls: RollResult list) =
    let bonus =
        turn.Orders
        |> List.tryFind (fun order ->
            isBeside turn.Orders order
            && not (isFree order.Kind || isWithBlow order.Kind)
            && usableOf order.Kind |> Option.forall (fun entry -> entry.Aim <> Features.Foe))

    match rolls, bonus with
    | Unrolled who :: _, Some order when who = turn.Who ->
        let on =
            match order.Kind with
            | Cast(_, targets) -> targets
            | UseFeature(_, target) -> Option.toList target
            | _ -> []
            |> function
                | []
                | [ _ ] as targets when List.forall ((=) who) targets -> ""
                | targets -> $" on {targets |> List.map (Slice.name world) |> Names.joinAnd}"

        powerOf order.Kind |> Option.map (fun power -> $"{Slice.name world who} {power}{on}")
    | _ -> None

/// The words of the turn-taker's check order, for its check's result.
let private checkWords (world: World) (turn: RoundTurns.Told) =
    turn.Orders
    |> List.tryFind (fun order -> order.Kind.IsCheck)
    |> Option.map _.Intent.TrimEnd('.')
    |> Option.defaultValue (Slice.name world turn.Who)

/// Whether a refusal comes beside another act of the same turn (an extra order after the turn's action).
let private besideAct (turn: RoundTurns.Told) =
    turn.Rolls
    |> List.exists (function
        | Refused _ -> false
        | _ -> true)

/// One dice result of a turn as an act (#210 round 2): what was done, from the order code played, never what failed
/// to happen. `forNarrator`: plain words with no numbers; otherwise the outcomes the Resolver needs. `turn`: None for
/// the dice after every turn.
let private act (world: World) (forNarrator: bool) (turn: RoundTurns.Told option) (result: RollResult) =
    let name = Slice.name world
    let taker = turn |> Option.map _.Who

    match result with
    | Attacked(attacker, target, weapon, _, _, hit, critical, damage) ->
        let opening = $"{name attacker} attacks {name target} with {weapon}"

        // The fall is told in the turn that caused it (#346).
        let knocked =
            if
                hit
                && world.Characters.TryFind attacker
                   |> Option.exists (fun foe -> foe.StatBlock |> Srd.hasTrait (Srd.KnocksProne weapon))
            then
                $", and {name target} is on the ground"
            else
                ""

        Some(
            match forNarrator, hit, critical with
            | true, _, true -> $"{name attacker} lands a fierce hit on {name target} with {weapon}{knocked}"
            | true, true, _ -> $"{name attacker} hits {name target} with {weapon}{knocked}"
            | true, false, _ -> $"{opening} and misses"
            | false, _, true -> $"{opening}: critical hit, {damage} damage{knocked}"
            | false, true, _ -> $"{opening}: hit, {damage} damage{knocked}"
            | false, false, _ -> $"{opening}: miss"
        )
    | Checked(who, SavingThrow _, _, _, resisted) when taker.IsSome && taker <> Some who ->
        let caster = taker |> Option.map name |> Option.defaultValue ""

        let breath =
            turn
            |> Option.bind (fun told ->
                told.Orders
                |> List.tryPick (fun order ->
                    match order.Kind with
                    | Breathe breath -> Some breath
                    | _ -> None))

        Some(
            match breath with
            // The result is the act (#407): half of a breath still hurts, so nobody "resists" it.
            | Some breath ->
                let share = if resisted then "half the force" else "the full force"
                $"{name who} takes {share} of {caster}'s {breath}"
            | None when resisted -> $"{name who} resists {caster}'s spell"
            | None -> $"{name who} does not resist {caster}'s spell"
        )
    // A foe's own save on its turn is against the ward of Sanctuary (`Round.pastWard`).
    | Checked(who, SavingThrow Wisdom, _, _, held) when taker = Some who && not (List.contains who world.Party) ->
        Some(
            if held then
                $"{name who} strikes through the ward of Sanctuary"
            else
                $"{name who} is turned aside by the ward of Sanctuary"
        )
    | Checked(who, SavingThrow ability, _, _, held) ->
        Some(
            match forNarrator, held with
            | true, true -> $"{name who} holds firm"
            | true, false -> $"{name who} falters"
            | false, _ -> $"""{name who}: {ability} saving throw: {(if held then "success" else "failure")}"""
        )
    | Checked(_, kind, _, _, ok) ->
        let words = turn |> Option.map (checkWords world) |> Option.defaultValue ""

        let what =
            match kind with
            | SkillCheck skill -> $"{skill} check"
            | AbilityCheck ability -> $"{ability} check"
            | SavingThrow ability -> $"{ability} saving throw"

        Some(
            match forNarrator, ok with
            | true, true -> $"{words}, and succeeds"
            | true, false -> $"{words}, and fails"
            | false, _ -> $"""{words}: {what}: {(if ok then "success" else "failure")}"""
        )
    | Contested(actor, _, opponent, _, actorWins) ->
        if forNarrator then
            Some
                $"{name actor} and {name opponent} struggle, and {name (if actorWins then actor else opponent)} prevails"
        else
            Some(Slice.rollLine world result)
    | Helped _
    | Unrolled _ -> turn |> Option.map (unrolledAct world)
    | Refused(who, why) ->
        match turn with
        | Some told when besideAct told && Leaving.tellsWhoStayed why -> Some why
        // Forbidden, and all they do is leave: the player asked for it, so the page says why it did not happen.
        | Some told when
            besideAct told
            && told.Orders |> List.exists _.Kind.IsFlee
            && not (told.Orders |> List.exists Leaving.takesAction)
            ->
            Some $"{name who} does nothing else ({why})"
        | Some told when besideAct told ->
            if forNarrator then None else Some $"(a second order is not carried out: {why})"
        | _ -> Some $"{name who} does nothing this turn ({why})"
    | Skipped(who, why) -> Some $"{name who} loses the turn ({why})"
    | DeathSave(who, _, tally) ->
        if DeathSaves.isDead tally then
            Some(
                if forNarrator then
                    $"{name who} dies"
                else
                    $"{name who} dies (death saving throw: {tally.Failures} failures)"
            )
        elif forNarrator then
            None
        else
            Some $"{name who} is dying (death saving throw: {tally.Successes} successes, {tally.Failures} failures)"
    | Closed(who, toward, _) -> Some $"{name who} spends the turn closing on {name toward}"
    | Initiative _ -> None

/// What these dice of a turn did, in order, then for the Narrator what the hero had no time for (#517): the Resolver reads
/// that a second order is not carried out.
let private actsOf (world: World) (forNarrator: bool) (turn: RoundTurns.Told) (rolls: RollResult list) =
    let acts =
        match openingBonus world turn rolls with
        | Some opened -> opened :: (List.tail rolls |> List.choose (act world forNarrator (Some turn)))
        | None -> rolls |> List.choose (act world forNarrator (Some turn))

    acts @ (if forNarrator then TryLines.undoneLines world turn else [])

/// A turn's acts in order, ending "<name> does not attack" when its dice struck nothing. Code's own line (#400) stands in
/// place of the acts.
let private turnActs (world: World) (forNarrator: bool) (turn: RoundTurns.Told) =
    let acts =
        match turn.Said with
        | Some line -> [ line.TrimEnd('.') ]
        | None -> actsOf world forNarrator turn turn.Rolls

    if RoundTurns.struck turn then acts else acts @ [ $"{Slice.name world turn.Who} does not attack" ]

/// The party's leaving in words (#397): who got away, who was carried, and whether any foe struck as they went.
let private leavingAct (world: World) (leaving: RoundTurns.Leaving) =
    let names ids = ids |> List.map (Slice.name world) |> Names.joinAnd
    let verb (ids: CharacterId list) = if ids.Length = 1 then "gets" else "get"

    let carried = if leaving.Carried.IsEmpty then "" else $", carrying {names leaving.Carried}"

    let struck =
        match leaving.Strikers |> List.distinct with
        | [] -> "no foe strikes at them as they go"
        | [ one ] -> $"only {names [ one ]} struck at them as they went"
        | foes -> $"{names foes} struck at them as they went"

    $"{names leaving.Away} {verb leaving.Away} away from the fight{carried}; {struck}"

/// What came after every turn, in order: its dice, then the party's leaving.
let private endActs (world: World) (forNarrator: bool) (round: RoundTurns.Round) =
    (round.End |> List.choose (act world forNarrator None))
    @ (round.Leaving |> Option.map (leavingAct world) |> Option.toList)

/// One turn's act in the Resolver's request on a round page (#210): its id, then what it did (`act`).
let turnAct (world: World) (turn: RoundTurns.Told) =
    $"""- {Id.turn turn.Id}: {String.Join("; ", turnActs world false turn)}"""

/// Code's plain line for a turn that the Resolver left without one (#400): its acts as the Narrator is told them.
let plainTurn (world: World) (round: RoundTurns.Round) (id: TurnId) =
    let acts =
        match round.Turns |> List.tryFind (fun turn -> turn.Id = id) with
        | None -> endActs world true round
        | Some turn ->
            match actsOf world true turn turn.Rolls with
            | [] when world.Characters[turn.Who].Life = Down -> [ $"{Slice.name world turn.Who} lies unconscious" ]
            | [] when
                turn.Rolls
                |> List.exists (function
                    | DeathSave(_, d20, _) -> d20.Kept = 20
                    | _ -> false)
                ->
                [ $"{Slice.name world turn.Who} is awake again" ]
            | [] when turn.Rolls |> List.exists _.IsDeathSave -> [ $"{Slice.name world turn.Who} lies unconscious" ]
            | acts -> acts

    String.Join(". ", acts)

/// Whether code can tell a try's turn: one with an act without dice beside it is the Resolver's.
let tellsTurn (turn: RoundTurns.Told) = turn.Rolls |> List.forall (fun roll -> not (roll.IsUnrolled || roll.IsHelped))

/// Code's own line for a hero's try (`TryLines`), with whatever else the turn's dice did.
let tryLine (world: World) (turn: RoundTurns.Told) (made: TryLines.Try) (result: string) =
    let isTry =
        function
        | Checked(_, SavingThrow _, _, _, _) -> false
        | Checked(who, _, _, _, _)
        | Contested(who, _, _, _, _) -> who = turn.Who
        | _ -> false

    turn.Rolls
    |> List.filter (isTry >> not)
    |> actsOf world true turn
    |> TryLines.line world (TryLines.withoutRefused world turn made) result

/// The round's dice in the Resolver's request (#210), in place of the dice lines: the initiative rolls (round 1), then
/// one act per turn (`turnAct`), then the dice after every turn as the round's end. The turns that code told itself (#400)
/// are not in the list, or the answer spends a line on them: they stand before it, for the summary and the picture.
let roundTurns (world: World) (round: RoundTurns.Round) =
    let initiative =
        if round.Initiative.IsEmpty then "" else $"INITIATIVE:\n{Slice.rolls world round.Initiative}\n\n"

    let ending =
        if round.End.IsEmpty && round.Leaving.IsNone then
            []
        else
            [ $"""- {Id.turn RoundTurns.endId}: after every turn: {String.Join("; ", endActs world false round)}""" ]

    match round.Turns |> List.choose _.Said with
    | [] ->
        let acts = (round.Turns |> List.map (turnAct world)) @ ending |> String.concat "\n"
        $"{initiative}TURNS, in turn order:\n{acts}"
    | said ->
        let left =
            match (round.Turns |> List.filter _.Said.IsNone |> List.map (turnAct world)) @ ending with
            | [] -> [ $"- {Id.turn RoundTurns.endId}: nothing more happens" ]
            | left -> left

        let told, left = String.concat " " said, String.concat "\n" left
        $"{initiative}ALREADY TOLD, for the Summary and the picture; write no line for this: {told}\n\nTURNS left to tell, in turn order:\n{left}"

/// The round's dice as plain facts for the Narrator (#210), misses included, in turn order, with no numbers: each
/// turn's acts (`turnActs`), then the dice after every turn.
let roundDice (world: World) (round: RoundTurns.Round) =
    (round.Turns |> List.collect (turnActs world true)) @ endActs world true round

/// Appended to the narrator's request on a round page (§7): the round's dice in words (`roundDice`, #210) and who is
/// down (`downNote`).
let roundNote (round: int) (dice: string list) (down: string) =
    let lines = dice |> List.map (fun fact -> "\n- " + fact) |> String.concat ""
    $"\n\nThis page is round {round} of the fight. What each turn's dice did, in turn order:{lines}\nTell the turns in this order; a turn that does not attack harms nobody.{down}"

let objectsUser (world: World) (input: string) (actions: PlannedAction list) =
    let actors =
        actions
        |> List.map (fun action -> $"- {Id.character action.Actor} ({Slice.name world action.Actor}): {action.Intent}")
        |> fun lines -> String.Join("\n", lines)

    $"THE PLAYER WRITES:\n{input}\nACTORS:\n{actors}"

/// The attack question (#180, docs/design/attack-questions.md): whom a party member's attack is aimed at and what it is
/// made with, each answered from an enum (`AttackChoice`). It sees the player's words, the attack's intent, who is here
/// and the attacker's weapons, never the state slice.
let attacker =
    """You help run a D&D 5e storybook game. A character attacks. Answer two questions, each from its list.
Target: the id of the person or creature the attack is aimed at, when they are listed. Answer NOBODY when the attack is
aimed at something that is not listed: an animal or a thing that is only scenery, the dark, the air.
Weapon: the id of the attacker's own weapon that the attack uses. Answer IMPROVISED for an object that is not a weapon,
held or picked up. Answer UNARMED for fists, feet or the attacker's body."""

let attackUser (world: World) (input: string) (action: PlannedAction) =
    let actor = world.Characters[action.Actor]

    let people =
        AttackChoice.offeredTargets world actor
        |> List.map (fun other ->
            let companion =
                if other.Kind = PlayerCharacter || List.contains other.Id world.Party then " (a companion)" else ""

            $"- {Id.character other.Id}: {other.Name}{companion}")

    let weapons =
        AttackChoice.offeredWeapons world actor
        |> List.map (fun item -> $"- {Id.item item.Id}: {item.Name}")

    let listed lines = if List.isEmpty lines then "(none)" else String.Join("\n", lines)

    $"THE PLAYER WRITES:\n{input}\n\nTHE ATTACK:\n{actor.Name}: {action.Intent}\n\nPEOPLE AND CREATURES HERE:\n{listed people}\n\n{actor.Name.ToUpperInvariant()}'S WEAPONS:\n{listed weapons}\n\nWhom is the attack aimed at, and what is it made with?"

/// The cast question (#333, docs/design/plain-casts.md): asked when the player's words hold the name of a spell the
/// acting member knows and the Interpreter wrote no cast. Asked twice, the second time with the answers and the people
/// in the other order (`flipped`).
let caster =
    """You help run a D&D 5e storybook game. The player's words hold the name of a spell. Say whether one act is a character
casting that spell now, and on what.
People: with OnPeople, the id of each person or creature the spell is cast on, the caster too when it is on themself. With any
other answer, NOBODY."""

let casterUser (world: World) (input: string) (action: PlannedAction) (spell: Spells.SpellData) (flipped: bool) =
    let actor = world.Characters[action.Actor]
    let turned lines = if flipped then List.rev lines else lines

    let people =
        actor :: AttackChoice.offeredTargets world actor
        |> List.map (fun person -> $"- {Id.character person.Id}: {person.Name}")
        |> turned

    let answers =
        let casts = $"the act tells of {actor.Name} casting {spell.Name} here and now, however it is worded,"

        [ $"- OnPeople: {casts} on somebody listed above"
          $"- OnThing: {casts} on a thing or a place, or on nothing in particular"
          $"- OnAbsent: {casts} on a person or creature who is not listed above"
          $"- OtherDeed: the words may tell of the cast too, but this act is another deed, done before, after or beside it"
          $"- OnlyNamed: {actor.Name} does not cast it here and now: {spell.Name} is read, taught, remembered, planned, threatened, refused, cast by or asked of another, or an ordinary word" ]
        |> turned

    String.Join(
        "\n",
        [ yield $"THE PLAYER WRITES:\n{input}\n"
          yield $"THE ACT:\n{actor.Name}: {action.Intent}\n"
          yield "PEOPLE AND CREATURES HERE:"
          yield! people
          yield $"\nIs this act {actor.Name} casting {spell.Name} now?"
          yield! answers ]
    )

/// The power question (#588, `PlainPowers`): asked about an act that could be a spell or a class feature told by its look.
/// Asked twice, the second time with the answers and the people in the other order (`flipped`).
let powers =
    """You help run a D&D 5e storybook game. Players often tell of a spell or a power by its look and not by its name. Say
whether one act of a character is one of the powers listed, used now, and on whom.
Power: the id of the power, or NONE.
People: the id of each person or creature it is used on, the character too when it is on themself. NOBODY when it is used on a
thing or a place, and with NONE."""

/// What a class feature of `PlainPowers` looks like.
let private featureLook (entry: Features.Usable) =
    match entry.Key with
    | "bardic-inspiration" -> "music, a song, a verse or stirring words that put heart into another, however short"
    | "lay-on-hands" -> "a healing touch, by holy power"
    | _ -> entry.Name

let powersUser
    (world: World)
    (input: string)
    (action: PlannedAction)
    (offered: PlainPowers.Power list)
    (flipped: bool)
    =
    let actor = world.Characters[action.Actor]
    let turned lines = if flipped then List.rev lines else lines

    let people =
        actor :: AttackChoice.offeredTargets world actor
        |> List.map (fun person -> $"- {Id.character person.Id}: {person.Name}")
        |> turned

    let answers =
        [ for power in offered do
              match power with
              | PlainPowers.Spell spell ->
                  let told = if spell.Effect.IsNarrated then Spells.told.TryFind spell.Key else None
                  $"- {spell.Key}: the spell {spell.Name}. {told |> Option.defaultValue (Ask.effectText spell.Effect)}"
              | PlainPowers.Feature entry -> $"- {entry.Key}: {entry.Name}, {featureLook entry}"
          $"- {PlainPowers.NoPower}: {actor.Name} uses a weapon, bare hands, a skill or a thing they carry, or only speaks, warns or gives an order; or the act may be any of these; or it is magic that is not in this list; or somebody else does it; or it is not done now" ]
        |> turned

    String.Join(
        "\n",
        [ yield $"THE PLAYER WRITES:\n{input}\n"
          yield $"THE ACT:\n{actor.Name}: {action.Intent}\n"
          yield "PEOPLE AND CREATURES HERE:"
          yield! people
          yield $"\nWhich of these does {actor.Name} do, by the player's words?"
          yield! answers ]
    )

/// The target question (#135, Ryan 11 Dec; docs/design/sticky-dcs.md): after the Interpreter, for each skill or
/// ability check, which of everything here (things, ways, this place, people and creatures) the check is made against,
/// or none. Its answer is an id from a generated enum (`Shared.TargetReply`), so it cannot name anything that is not
/// here. Code then keeps a thing's, way's or place's stored DC, or stores the Interpreter's; a person's or creature's
/// DC is never stored.
let targeter =
    """You help run a D&D 5e storybook game. A character is making an ability check. Say what the check is made
against: one of the things, ways, places, people or creatures listed, by its id, or none.
A check is against something when the action works on it directly: picking or forcing a lock, lifting or breaking a
thing, climbing or crossing a way, searching or studying a thing or a place, persuading, deceiving or calming a person
or a creature, sneaking past or hiding from one, tracking one.
Answer none when the action works on the weather, on what the character knows or remembers, on the character's own
body or mind, or on something that is not listed.
When in doubt, answer none."""

let targetUser (world: World) (input: string) (action: PlannedAction) (offered: Obstacles.Candidate list) =
    let check =
        match action.Kind with
        | Check(reason, SkillCheck skill, _, _, _) -> $"{skill} check: {reason}"
        | Check(reason, AbilityCheck ability, _, _, _) -> $"{ability} check: {reason}"
        | _ -> ""

    let things =
        offered
        |> List.map (fun candidate -> $"- {Id.obstacle candidate.Id}: {candidate.Label}")
        |> fun lines -> String.Join("\n", lines)

    $"THE PLAYER WRITES:\n{input}\n\nTHE CHECK:\n{Slice.name world action.Actor}: {action.Intent} ({check})\n\nHERE:\n{things}\n\nIs this check made against one of these? Answer with its id, or {Obstacles.noTarget}."

let private appliedBlock (mechanicsFacts: string list) =
    if mechanicsFacts.IsEmpty then
        ""
    else
        "\nALREADY APPLIED BY THE CODE:\n"
        + String.Join("\n", mechanicsFacts |> List.map (fun fact -> "- " + fact))

let resolveUser
    (slice: string)
    (input: string)
    (actions: PlannedAction list)
    (rollText: string)
    (mechanicsFacts: string list)
    =
    let acts =
        actions |> List.map (fun action -> $"- {action.Intent}") |> fun lines -> String.Join("\n", lines)

    $"{slice}\nTHE PLAYER WROTE:\n{input}\n\nACTIONS:\n{acts}\n\nDICE:\n{rollText}{appliedBlock mechanicsFacts}"

/// The Resolver's request on a round page (#210): the turns (`roundTurns`) carry each order and its dice, in place of
/// the actions and the dice lines.
let resolveRoundUser (slice: string) (input: string) (turns: string) (mechanicsFacts: string list) =
    $"{slice}\nTHE PLAYER WROTE:\n{input}\n\n{turns}{appliedBlock mechanicsFacts}"

/// The quest note (8 Dec), appended after the Resolver's request only while a quest is active (Holly: a short
/// per-request note naming the drift is the lever that works). In the baselines the Resolver met a quest's goal and
/// wrote UpdateQuest saying so, and almost never CompleteQuest (main 0/6, confirmation 1/24).
let questNote (world: World) =
    let active = world.Quests.Values |> Seq.filter (fun quest -> quest.Status = Active) |> Seq.toList

    if active.IsEmpty then
        ""
    else
        let lines =
            active
            |> List.map (fun quest -> $"- {quest.Title} [{Id.quest quest.Id}]: done when: {quest.Goal}")
            |> String.concat "\n"

        $"\n\nACTIVE QUESTS:\n{lines}\nIf this page meets a quest's goal, end the quest with CompleteQuest, not UpdateQuest. UpdateQuest is only for progress that falls short of the goal."

/// Who of a known world may be met here (#516), for the Resolver, so that it makes up nobody in their place. "" in every
/// other story, and wherever the party is not somewhere safe.
let residentsNote (page: int) (said: string) (world: World) =
    // Without this line a page tells of "a weary apprentice" where a wainwright was asked for (#640).
    let asked (shown: Resident list) =
        match Residents.asked said world shown with
        | Some one ->
            $"\n- The player's words ask for what {one.Name} is ({one.Trade}). If the party looks for one or talks to one on this page, they find {one.Name}: create them, and use nobody without a name instead."
        | None -> ""

    match Residents.near page said world with
    | [] -> ""
    | residents ->
        let lines =
            residents
            |> List.map (fun resident ->
                let people = resident.People |> Option.map (fun people -> $", {people}") |> Option.defaultValue ""
                let place = resident.At |> Option.defaultValue "no fixed place"
                $"- {resident.Name}{Slice.bracket resident.Pronouns}{people}: {resident.Trade}. Found at: {place}.")
            |> String.concat "\n"

        $"\n\nPEOPLE OF THIS LAND WHO ARE NOT IN THE STORY YET:\n{lines}\n- If this page needs somebody new and one of these fits, use that one with CreateCharacter, by the exact name, and make up nobody in their place. Bring in none of them only because they are listed, and somebody found at another place only where it is plain why they are here.\n- The party has not met them: the page gives a name only where somebody would say it. Where the state says otherwise of one of them, the state holds.{asked residents}"

/// The care note (#250, docs/design/paid-care.md), appended after the Resolver's request only when someone here could tend
/// a hurt member (`Care.healers`), the pages whose schema has `TendWound`. The prompt's own "Heal only for healing magic
/// or potions" stands.
let careNote (world: World) =
    match Care.healers world with
    | [] -> ""
    | healers ->
        let names =
            healers
            |> List.map (fun person -> $"{person.Name} [{Id.character person.Id}]")
            |> String.concat ", "

        $"\n\nPAID CARE: if the party pays {names} to tend a member's wound on this page, write one TendWound: the healer, the patient, the member who pays, and the price in gold (1 for a small hurt). It takes the coin and heals a little, so write no ChangeGold, Heal or AddCondition for it."

/// After the reply note when the dice won somebody over (#444).
let private wonNote (won: Character list) =
    if won.IsEmpty then
        ""
    else
        let people =
            won
            |> List.map (fun person -> $"- {person.Name} [{Id.character person.Id}]: {person.Concept}")
            |> String.concat "\n"

        $"\n\nWON OVER ON THIS PAGE:\n{people}\nThe player won the roll, so for them the rule above does not hold: if the player's words go for what this line says they hide, they tell it now, the thing itself and all of it, plainly, in their own words, in Says and in the Beat, not a hint and not a part. If the words are about something else, they still keep it to themselves."

/// The reply note (#379, docs/design/people-answer.md), at the end of the Resolver's request when somebody here can
/// answer: the pages whose schema has `Reply`. `company`: each with their aim in the arc, which nothing else tells it.
/// `won`: whom the party won over on this page (#444), the one exception to the rule that nobody tells what they hide.
let replyNote (won: Character list) (company: (Character * string option) list) =
    if company.IsEmpty then
        ""
    else
        let people =
            company
            |> List.map (fun (person, aim) ->
                let wants = aim |> Option.map (fun aim -> $" (wants: {aim})") |> Option.defaultValue ""
                $"- {person.Name} [{Id.character person.Id}]{wants}")
            |> String.concat "\n"

        $"\n\nWHO CAN ANSWER:\n{people}\nReply, after the Beat: Who is the one of these people the player's words speak to, never a bystander, even when the Beat tells their answer already; or {Replies.nobody} when the player's words speak to none of them. Says is what that person answers aloud: one or two short sentences in their own voice, only the spoken words. Give the party something: a thing they know, want, ask for or refuse, with the reason. It agrees with the Beat, the dice and the ops: after a failed roll they do not give what was sought. They know only what they have seen and what their life would teach them. What they hide, and what the DM NOTES hold back, they never say or hint at, however hard they are pressed; they turn it aside with something else that is true to them. Says is empty when Who is {Replies.nobody}."
        + wonNote (won |> List.filter (fun person -> company |> List.exists (fun (other, _) -> other.Id = person.Id)))

let repairUser (original: string) (rejections: Rejection list) =
    let lines =
        rejections
        |> List.map (fun rejection -> $"""- {Json.serialize rejection.Op}: {String.Join("; ", rejection.Errors)}""")
        |> fun parts -> String.Join("\n", parts)

    $"{original}\n\nYOUR PREVIOUS ANSWER HAD OPS THE RULES REJECTED:\n{lines}\nWrite the whole answer again with those ops fixed or left out. Keep everything else that was right."

/// Holly's worn-phrase note (docs/holly-lessons.md): phrases the narrator has leaned on across recent pages,
/// to be named in a note after the request. Four-word phrases found on two or more of the last pages, and
/// three-word sentence openings used twice or more. At most 12.
let wornPhrases (recent: string list) =
    let recent = recent |> List.rev |> List.truncate 8

    let fourGrams =
        recent
        |> List.collect (fun text -> Pacing.phrases text |> Array.distinct |> Array.toList)
        |> List.countBy id
        |> List.filter (fun (_, count) -> count >= 2)
        |> List.sortByDescending snd
        |> List.map fst

    let openings =
        recent
        |> List.collect (fun text ->
            Text.RegularExpressions.Regex.Split(text, @"(?<=[.!?])\s+")
            |> Array.map Pacing.words
            |> Array.filter (fun sentence -> sentence.Length >= 3)
            |> Array.map (fun sentence -> String.concat " " sentence[..2])
            |> Array.toList)
        |> List.countBy id
        |> List.filter (fun (_, count) -> count >= 2)
        |> List.map fst

    (openings @ fourGrams) |> List.distinct |> List.truncate 12

/// The looks of the spells cast on this page (#670), below the Narrator's facts; empty when none was cast. `actions` and
/// `rolls`: the page's.
let looksNote (actions: PlannedAction list) (rolls: RollResult list) =
    match CastsSeen.note (CastsSeen.onPage actions rolls) with
    | "" -> ""
    | note -> "\n\n" + note

let narrateUser (slice: string) (input: string) (beat: string) (facts: string list) (worn: string list) =
    let factLines = String.Join("\n", facts |> List.map (fun fact -> "- " + fact))

    let note =
        if worn.IsEmpty then
            ""
        else
            let list = String.Join("; ", worn |> List.map (fun phrase -> $"\"{phrase}\""))
            $"\n\nWorn phrases from recent pages: {list}. Don't say them again, nor the same thing in other words."

    $"{slice}\nTHE PLAYER WROTE:\n{input}\n\nWHAT HAPPENS (the beat):\n{beat}\n\nFACTS:\n{factLines}\n\nTell it.{note}"

/// The heroes' own lines (#658): what the player has them say in quotation marks is on the page in the player's wording.
/// Empty for a turn without any.
let spokenNote (world: World) (lines: string list) =
    if lines.IsEmpty then
        ""
    else
        let listed = lines |> List.map (fun says -> $"- “{says}”") |> String.concat "\n"
        let party = world.Party |> List.map (Slice.name world) |> String.concat ", "

        $"\n\nSAID ALOUD ON THIS PAGE, as the player wrote it:\n{listed}\nPut every line that the player has one of the party ({party}) say on the page in quotation marks, in the player's wording and in this order, and make plain who says it. What the player writes for anybody outside the party is not said by them: leave those words out. The page may be longer by these lines."

/// The line's note at the end of the Narrator's request (#379): only on a page with a reply. `spoken`: the player has the
/// party say something too.
let lineNote (spoken: bool) (line: Replies.Line option) =
    match line with
    | None -> ""
    | Some line ->
        let others =
            if spoken then
                $"They are the answer to the party's lines: first the page has the party speak, and only then {line.Speaker.Name}. Nobody else is quoted."
            else
                "Nobody else is quoted: tell what the party says without quotation marks."

        $"\n\n{line.Speaker.Name}'s words are already written. Put them on the page exactly, in quotation marks, and make plain whose words they are. {others} The page is no longer for it."

/// The last note of the Narrator's request on the book's last page (#569, docs/design/last-page.md): its standing orders end every
/// page on a moment that invites the next deed.
let lastPageNote =
    "\n\nTHIS IS THE LAST PAGE OF THE BOOK. For this page the rule to end on a moment that invites the next deed does not hold: there is no next deed. The page may run to 200 words. In its first half tell what happens; a sound, a shadow or a sign in the beat that nobody settles is left out. In its second half the story comes to rest: tell how it ended for the party, as the beat's first sentence has it, in your own words, and look back in a sentence or two on the road that brought them here, from the story so far. Nothing new stirs, and nobody waits for anything. The last two sentences are about the people, not about the place, a sound or a secret: how they are now, with each other, as they rest or turn for home. The last sentence closes the book."

let openingUser (slice: string) =
    $"{slice}\nThis is the first page. Open the story: set the scene at the party's location and introduce each member of the party by name and look, then leave them on the edge of adventure."
