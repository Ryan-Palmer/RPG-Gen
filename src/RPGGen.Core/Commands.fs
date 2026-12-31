/// Slash commands in the quill (#89, part A). For a well-defined act the player can say exactly what to do:
/// `/attack wolf with shortsword` parses, against the world, into the same `PlannedAction list` the Interpreter
/// would write, so the turn skips the Interpreter and its side questions (no misread, no false roll). A command that
/// does not fit the world is refused with a reason ("there is no way north from here"), and no page is written.
/// Everything here is the players' view: hidden exits and destroyed items are never offered or accepted.
module RPGGen.Core.Commands

open System
open System.Text.RegularExpressions
open FsToolkit.ErrorHandling

// ---------- Matching words to things ----------

/// What a phrase matched among the candidates.
type Match<'a> =
    | Found of 'a
    | NotFound
    | Ambiguous of names: string list

/// A thing the player may name, with every way of naming it (id, name, exit label...) and the name shown.
type Candidate<'a> =
    { Value: 'a
      Shown: string
      Names: string list }

let private articles = [ "the "; "a "; "an " ]

/// Lower case, trimmed, single spaces, without a leading article.
let private normal (text: string) =
    let lowered =
        Text.straighten(text.Trim().ToLowerInvariant()).Split(' ', StringSplitOptions.RemoveEmptyEntries)
        |> String.concat " "

    articles
    |> List.tryFind lowered.StartsWith
    |> Option.map (fun article -> lowered.Substring article.Length)
    |> Option.defaultValue lowered

/// Words of a name, ids split on hyphens too ("old-tam" -> old, tam).
let private wordsOf (name: string) =
    (normal name).Split([| ' '; '-' |], StringSplitOptions.RemoveEmptyEntries) |> Array.toList

/// The candidate a phrase names: an exact id first (`Names.Head`), then an exact name, then a unique prefix of a
/// whole name, then whole words of a name ("tam" -> Old Tam, not Tamsin; which of the two beside Tam's Widow), then a
/// unique prefix of words in a name. Case does not matter. Names can repeat
/// (two wolves, "wolf" and "wolf-2"): those are told apart by id.
let find (phrase: string) (candidates: Candidate<'a> list) : Match<'a> =
    let said = normal phrase
    let saidWords = wordsOf said

    // Each word said starts a word of the name, in order and next to each other.
    let wordsFit (fits: string -> string -> bool) (name: string) =
        not saidWords.IsEmpty
        && wordsOf name
           |> List.windowed saidWords.Length
           |> List.exists (fun window -> List.forall2 fits window saidWords)

    let isWord (word: string) (said: string) = word = said || word = said + "'s"

    let tiers: (Candidate<'a> -> bool) list =
        [ fun candidate -> candidate.Names |> List.tryHead |> Option.exists (fun id -> normal id = said)
          fun candidate -> candidate.Names |> List.exists (fun name -> normal name = said)
          fun candidate -> candidate.Names |> List.exists (wordsFit isWord)
          fun candidate -> candidate.Names |> List.exists (fun name -> (normal name).StartsWith said)
          fun candidate -> candidate.Names |> List.exists (wordsFit _.StartsWith) ]

    // Same-named candidates are shown with their ids.
    let shown (several: Candidate<'a> list) =
        several
        |> List.map (fun candidate ->
            if
                several |> List.filter (fun other -> normal other.Shown = normal candidate.Shown) |> List.length > 1
            then
                $"{candidate.Shown} ({List.head candidate.Names})"
            else
                candidate.Shown)

    if said = "" then
        NotFound
    else
        tiers
        |> Seq.map (fun tier -> candidates |> List.filter tier)
        |> Seq.tryFind (List.isEmpty >> not)
        |> function
            | Some [ only ] -> Found only.Value
            | Some several -> Ambiguous(shown several)
            | None -> NotFound

/// The words said, without their article: "there is no goblin here".
let private bare (phrase: string) =
    let trimmed = phrase.Trim()

    articles
    |> List.tryFind (fun article -> trimmed.StartsWith(article, StringComparison.OrdinalIgnoreCase))
    |> Option.map (fun article -> trimmed.Substring article.Length)
    |> Option.defaultValue trimmed

/// "a rope", "an oil flask", "gloves", "the bell" (a phrase with its own article is kept as said).
let private withArticle (phrase: string) =
    let trimmed = phrase.Trim()
    let lowered = trimmed.ToLowerInvariant()

    if articles |> List.exists lowered.StartsWith then trimmed
    elif lowered.EndsWith 's' && not (lowered.EndsWith "ss") then trimmed
    elif lowered.Length > 0 && "aeiou".Contains lowered[0] then $"an {trimmed}"
    else $"a {trimmed}"

/// A match as a result, with the reason for a miss.
let private required (missing: string) (phrase: string) (found: Match<'a>) =
    match found with
    | Found value -> Ok value
    | NotFound -> Error missing
    | Ambiguous names ->
        let choices = Names.joinWith "or" names
        Error $"\"{phrase.Trim()}\" could be {choices}; say which"

/// What the player can always do instead of a command.
let private ownWords = "write it in your own words"

/// A few names for a refusal, which says what there is.
let private few (word: string) (names: string list) =
    let names = List.distinct names

    if names.Length > 8 then
        $"""{names |> List.truncate 8 |> String.concat ", "} {word} more"""
    else
        Names.joinWith word names

/// Words for the hero who acts.
let private selfWords = [ "me"; "myself"; "herself"; "himself"; "themself"; "themselves"; "self" ]

// ---------- What the players can see ----------

let private name (world: World) (id: CharacterId) =
    world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

/// "SleightOfHand" -> "Sleight of Hand".
let skillName (skill: Skill) = Text.spaced (string skill)

let private characterCandidate (character: Character) =
    { Value = character.Id
      Shown = character.Name
      Names = [ Id.character character.Id; character.Name ] }

let private itemCandidate (item: Item) =
    { Value = item.Id
      Shown = item.Name
      Names = [ Id.item item.Id; item.Name ] }

/// The exits the players can see from where the party is (never a hidden one).
let exits (world: World) =
    world.Locations.TryFind world.PartyLocation
    |> Option.map (fun location -> location.Exits |> List.filter (fun exit -> not (exit.Tags.Contains "hidden")))
    |> Option.defaultValue []

let private isShut (exit: Exit) = exit.Tags.Contains "locked"

/// The ways the party can flee by.
let private openWays (world: World) = exits world |> List.filter (isShut >> not)

let private exitCandidate (world: World) (exit: Exit) =
    let destination = world.Locations.TryFind exit.To |> Option.map _.Name

    { Value = exit
      Shown = exit.Label
      Names = [ Id.location exit.To; exit.Label ] @ Option.toList destination }

/// Everyone at the party's location but the actor, except anyone hidden (#156).
let private others (world: World) (actor: CharacterId) =
    World.present world
    |> List.filter (fun character -> character.Id <> actor && not (character.Tags.Contains "hidden"))

/// What the actor holds (live items only), weapons first.
let private held (world: World) (actor: CharacterId) =
    World.itemsHeldBy actor world
    |> List.filter Lookup.toHand
    |> List.sortBy (fun item -> if item.Kind.IsWeapon then 0 else 1)

let private lyingHere (world: World) = World.itemsAt world.PartyLocation world |> List.filter Lookup.inSight

/// The party member who acts when a command names nobody: the first hero, in sheet order, who can act, or else an animal.
let defaultActor (world: World) =
    let able = world.Party |> List.choose world.Characters.TryFind |> List.filter Sheet.canAct

    able |> List.tryFind (World.isAnimal >> not) |> Option.orElse (List.tryHead able) |> Option.map _.Id

// ---------- The commands ----------

type Verb =
    { Verb: string
      Usage: string
      Help: string }

let verbs =
    [ { Verb = "rest"
        Usage = "/rest short|long"
        Help = "the party rests (short: an hour, long: the night)" }
      { Verb = "go"
        Usage = "/go <exit>"
        Help = "the party leaves by an exit" }
      { Verb = "attack"
        Usage = "/attack <target> [with <weapon>]"
        Help = "attack someone here" }
      { Verb = "spare"
        Usage = "/spare <target> [with <weapon>]"
        Help = "attack in melee, and knock them out if the blow would kill" }
      { Verb = "use"
        Usage = "/use <item> [on <target>]"
        Help = "use something held or lying here" }
      { Verb = "give"
        Usage = "/give <item> to <character>"
        Help = "hand something to someone here" }
      { Verb = "check"
        Usage = "/check <skill> [for <character>]"
        Help = "try something that needs a skill" }
      { Verb = "say"
        Usage = "/say <character> \"...\""
        Help = "speak to someone here" }
      { Verb = "recruit"
        Usage = "/recruit <character> [with <skill or food>] [by <party member>]"
        Help = "ask someone here to join the party" } ]

/// The commands that only make sense in a fight (#104): refused outside one, offered only during one.
let fightVerbs =
    [ { Verb = "dodge"
        Usage = "/dodge"
        Help = "take the Dodge action: attacks against you have Disadvantage until your next turn" }
      { Verb = "flee"
        Usage = "/flee <exit>"
        Help = "the whole party breaks off and leaves by an exit" }
      { Verb = "yield"
        Usage = "/yield [words]"
        Help = "the whole party gives up the fight" } ]

/// Offered only while robbers ask for gold (#531).
let private payVerb =
    { Verb = "pay"
      Usage = "/pay"
      Help = "the party gives the robbers the gold they ask for, and they leave" }

/// An attack with a class feature: offered only in a fight, to a hero who has it (#600, #610). The feature, the command, and
/// the words for what the hero does.
let private powerBlows =
    [ for key, verb, help, said in
          [ "action-surge",
            "surge",
            "attack again in the same turn, once until the next rest",
            "surges and strikes again"
            "stunning-strike", "stun", "a blow that may stun, for a Focus Point", "strikes to stun"
            "reckless-attack",
            "reckless",
            "attack with Advantage; attacks on you have it too until your next turn",
            "strikes recklessly"
            "steady-aim", "aim", "stand still and attack with Advantage", "takes steady aim" ] do
          let entry = (Features.tryUsable key).Value

          entry,
          { Verb = verb
            Usage = $"/{verb} <target> [with <weapon>]"
            Help = $"{entry.Name}: {help}" },
          said ]

let private hasPower (character: Character) (entry: Features.Usable) =
    Features.canUse character.Class character.Level entry

/// The powers that need no target and no blow: `/power second wind` (#610).
let private powerVerb =
    { Verb = "power"
      Usage = "/power <name>"
      Help = "use a class feature of your own" }

/// The powers that need no target and no blow (#610).
let private isForPower (entry: Features.Usable) = entry.Aim = Features.Self && entry.Feature <> Features.ActionSurge

let private powerUse (character: Character) (entry: Features.Usable) : PlannedAction =
    { Actor = character.Id
      Intent = $"{character.Name} uses {entry.Name}"
      Kind = UseFeature(FeatureId entry.Key, None) }

/// The powers of these heroes that the words name: "Rage!", "patient defence".
let private powersNamed (heroes: Character list) (said: string) =
    Features.usable
    |> List.filter (fun entry -> heroes |> List.exists (fun hero -> hasPower hero entry))
    |> List.map (fun entry ->
        { Value = entry
          Shown = entry.Name
          Names = [ entry.Key; entry.Name ] })
    |> find (said.TrimEnd('.', '!', '?', ',', ' ').ToLowerInvariant().Replace("defence", "defense"))

let private ownPowers (world: World) (character: Character) =
    let isUndead (one: Character) = Srd.isUndead one.StatBlock && one.Life = Alive && not (one.Tags.Contains "hidden")

    Features.usable
    |> List.filter (fun entry ->
        isForPower entry
        && hasPower character entry
        // Never one that would only be refused, or be spent on nobody.
        && Mechanics.isUsable world (powerUse character entry)
        && (entry.Key <> "turn-undead" || World.present world |> List.exists isUndead))

/// What to type to use this feature of a hero, for the Party page; "" when no command does.
let typedFor (character: Character) (feature: Features.Feature) =
    let blows =
        [ for entry, verb, _ in powerBlows do
              if entry.Feature = feature && hasPower character entry then
                  $"/{verb.Verb}" ]

    let own =
        [ for entry in Features.usable do
              if entry.Feature = feature && entry.Aim = Features.Self && hasPower character entry then
                  $"/{powerVerb.Verb} {entry.Name.ToLowerInvariant()}" ]

    match blows, own with
    | [], [] -> ""
    | [], own when feature = Features.MonksFocus -> $"""In a fight, type {String.concat " or " own}."""
    | [], own -> $"""Type {String.concat " or " own}."""
    | blows, _ -> $"""In a fight, type {String.concat " or " blows} and a foe's name."""

/// Whether this hero has what the command uses.
let private canGive (world: World) (character: Character) (verb: Verb) =
    match powerBlows |> List.tryFind (fun (_, power, _) -> power.Verb = verb.Verb) with
    | Some(entry, _, _) -> hasPower character entry
    | None -> verb.Verb <> powerVerb.Verb || not (ownPowers world character).IsEmpty

/// Commands that make no sense while a fight is on: the round has no time for them (leaving is `/flee`).
let private notInFight = [ "rest"; "go"; "recruit" ]

let private hasAnyPower (character: Character) =
    Features.usable |> List.exists (fun entry -> isForPower entry && hasPower character entry)

/// The commands on offer: the fight's in a fight (without those that wait for peace), the others outside one.
let verbsFor (world: World) =
    let powers =
        if World.heroes world |> List.exists (fun hero -> canGive world hero powerVerb) then
            [ powerVerb ]
        else
            []

    if world.Combat.IsSome then
        (if (Ransom.stands world).IsSome then [ payVerb ] else [])
        @ fightVerbs
        @ [ for _, verb, _ in powerBlows do
                if World.heroes world |> List.exists (fun hero -> canGive world hero verb) then
                    verb ]
        @ powers
        @ (verbs |> List.filter (fun verb -> not (List.contains verb.Verb notInFight)))
    else
        verbs @ powers

/// The player's words are a command (they start with a slash).
let isCommand (input: string) = input.TrimStart().StartsWith '/'

/// The phrase split at each place a keyword stands alone ("old rope to bram" at "to" -> "old rope", "bram"),
/// leftmost first. A name may hold the keyword itself, so callers try each split.
let private splits (keyword: string) (phrase: string) =
    let words = phrase.Split(' ', StringSplitOptions.RemoveEmptyEntries) |> Array.toList

    words
    |> List.indexed
    |> List.filter (fun (index, word) -> index > 0 && index < words.Length - 1 && word.ToLowerInvariant() = keyword)
    |> List.map (fun (index, _) ->
        String.concat " " (List.take index words), String.concat " " (List.skip (index + 1) words))

/// The first split that parses; with none, the first split's reason (or `whole` when there is no split).
let private firstSplit (keyword: string) (phrase: string) (parse: string * string -> Result<'a, string>) =
    match splits keyword phrase |> List.map parse with
    | [] -> None
    | results -> Some(results |> List.tryFind Result.isOk |> Option.defaultValue results.Head)

/// The first split that parses, else the whole phrase ("Man with the Hat"); when neither does, the split's reason.
let private splitOr
    keyword
    phrase
    (parse: string * string -> Result<'a, string>)
    (whole: string -> Result<'a, string>)
    =
    match firstSplit keyword phrase parse with
    | Some(Ok parsed) -> Ok parsed
    | Some(Error reason) -> whole phrase |> Result.mapError (fun _ -> reason)
    | None -> whole phrase

let private action (actor: CharacterId) intent kind =
    [ { Actor = actor
        Intent = intent
        Kind = kind } ]

/// Somebody here by the words that name them; `instead`: what a miss says the player can do.
let private presentOr (instead: string) (world: World) (actor: CharacterId) (phrase: string) =
    let isSelf =
        List.contains (normal phrase) selfWords
        || (find phrase (world.Characters.TryFind actor |> Option.toList |> List.map characterCandidate)).IsFound

    find phrase (others world actor |> List.map characterCandidate)
    |> required
        (if isSelf then
             $"{name world actor} is the one who acts; {instead}"
         else
             $"there is no {bare phrase} here; {instead}")
        phrase

let private present (world: World) (actor: CharacterId) (phrase: string) =
    let instead =
        match others world actor with
        | [] -> $"nobody else is here, so {ownWords}"
        | people -> $"""you can name {people |> List.map _.Name |> few "or"}"""

    presentOr instead world actor phrase

/// As `present`, but a dead namesake is in no living one's way. "Tam" stays Old Tam when he is dead, and is never Tamsin.
let private presentAlive (instead: string) (world: World) (actor: CharacterId) (phrase: string) =
    let everybody = others world actor
    let living = everybody |> List.filter _.Life.IsAlive

    let among =
        match find phrase (everybody |> List.map characterCandidate) with
        | Found who when world.Characters[who].Life = Dead ->
            living |> List.filter (fun other -> normal other.Name = normal world.Characters[who].Name)
        | Ambiguous _ -> living
        | _ -> []

    match find phrase (among |> List.map characterCandidate) with
    | NotFound -> presentOr instead world actor phrase
    | found -> found |> required $"there is no {bare phrase} here; {instead}" phrase

/// What the words name among `near`; only when that is nothing, what they name in the actor's bags.
let private findOrPacked (world: World) (actor: Character) (near: Item list) (toCandidate: Item -> Candidate<'a>) said =
    match find said (near |> List.map toCandidate) with
    | NotFound -> find said (Lookup.packed world actor.Id |> List.map toCandidate)
    | found -> found

/// Who else in the party has what the words name, or else what this hero has.
let private havingInstead (world: World) (actor: Character) (near: Item list) (said: string) =
    let ofMember (id: CharacterId) = held world id @ Lookup.packed world id

    let others =
        world.Party
        |> List.filter (fun id -> id <> actor.Id && not (find said (ofMember id |> List.map itemCandidate)).IsNotFound)
        |> List.map (name world)

    match others, near with
    | _ :: _, _ -> $"""{few "and" others} {(if others.Length = 1 then "has" else "have")} it, so {ownWords}"""
    | [], [] -> $"{actor.Name} has nothing to hand, so {ownWords}"
    | [], items -> $"""{actor.Name} has {items |> List.map _.Name |> few "and"}"""

/// Words for coin alone: "5 gold", "all our money". A silver dagger is a thing.
let private isCoin (said: string) =
    let coins = [ "gold"; "gp"; "coin"; "coins"; "silver"; "copper"; "sp"; "cp"; "money" ]
    let beside = [ "piece"; "pieces"; "some"; "all"; "my"; "our"; "of"; "the"; "a"; "few" ]
    let words = wordsOf said

    words |> List.exists (fun word -> List.contains word coins)
    && words
       |> List.forall (fun word -> List.contains word (coins @ beside) || word |> Seq.forall Char.IsDigit)

let private asHeld (world: World) (actor: Character) (near: Item list) (said: string) found =
    let missing =
        if isCoin said then
            $"no command moves coin; {ownWords}, as in: {actor.Name} gives them 5 gold"
        else
            $"{actor.Name} does not hold {withArticle said}; {havingInstead world actor near said}"

    found |> required missing said |> Result.map (fun id -> world.Items[id])

let private heldItem (world: World) (actor: Character) (said: string) =
    find said (held world actor.Id |> List.map itemCandidate)
    |> asHeld world actor (held world actor.Id) said

/// A member of the party, by the words that name them.
let private memberNamed (world: World) (said: string) =
    find said (world.Party |> List.choose world.Characters.TryFind |> List.map characterCandidate)
    |> required
        $"""{said.Trim()} is not in the party; the party is {world.Party |> List.map (name world) |> few "and"}"""
        said
    |> Result.map (fun id -> world.Characters[id])

/// `memberNamed`, or the one who acts: "/check stealth for me".
let private memberOrSelf (world: World) (actor: Character) (said: string) =
    if List.contains (normal said) selfWords then Ok actor else memberNamed world said

/// Why this hero cannot act on a command, and what the player can do.
let private unable (world: World) (who: Character) =
    let others =
        World.heroes world
        |> List.filter (fun hero -> hero.Id <> who.Id && Sheet.canAct hero)
        |> List.map _.Name

    let instead =
        match others with
        | _ :: _ when world.Combat.IsSome -> $"""{few "and" others} can, as in: {normal others.Head}: /dodge"""
        | _ :: _ -> $"""{few "and" others} can, as in: {normal others.Head}: /check stealth"""
        | [] -> "nor can anybody else in the party: write anything with no slash, and the story goes on"

    $"{who.Name} cannot act right now; {instead}"

let private able (world: World) (who: Character) = if Sheet.canAct who then Ok who else Error(unable world who)

let private rest (world: World) (argument: string) =
    let kind =
        match (normal argument).TrimEnd('.', '!') with
        | "short"
        | "short rest" -> Ok ShortRest
        | "long"
        | "long rest" -> Ok LongRest
        | _ -> Error "rest short or long: /rest short|long"

    kind
    |> Result.bind (fun kind ->
        // Who rests is code's choice, as when the rest check adds one (Mechanics.settleRest): the downed rest too.
        match Mechanics.settleRest world (Some kind) [] with
        | rest, true ->
            match Rest.restRefusal world kind with
            | Some reason -> Error $"{reason}; /rest short is allowed"
            | None -> Ok rest
        | _ -> Error "nobody in the party can rest")

/// The name of the place that an exit leads to.
let private placeOf (world: World) (exit: Exit) =
    world.Locations.TryFind exit.To |> Option.map _.Name |> Option.defaultValue (Id.location exit.To)

/// The places that these ways lead to, for a refusal: a way's own words name no place, and the reader's map does.
let private placesOf (world: World) (ways: Exit list) = ways |> List.map (placeOf world) |> few "or"

/// The exit a phrase names, and the name of the place it leads to. `world`: as the players know it, so a refusal names no
/// place that they have not heard of.
let private wayOut (world: World) (phrase: string) =
    // Nobody flees by a shut way; in peace the party may still try it.
    let ways =
        match world.Combat, openWays world, exits world with
        | Some _, [], _ -> "no open way out of here is known: fight on, or /yield"
        | Some _, ways, _ -> $"you can flee to {placesOf world ways}"
        | None, _, [] -> $"no way out of here is known, so {ownWords}"
        | None, _, ways -> $"you can go to {placesOf world ways}"

    let find said = find said (exits world |> List.map (exitCandidate world))

    // "to the cave" is the cave, unless a way is called so.
    match find phrase with
    | NotFound when (normal phrase).StartsWith "to " -> find ((normal phrase).Substring 3)
    | found -> found
    |> required $"no way from here is called \"{phrase.Trim()}\"; {ways}" phrase
    |> Result.map (fun exit -> exit, placeOf world exit)

let private go (world: World) (actor: Character) (phrase: string) =
    wayOut world phrase
    |> Result.map (fun (exit, destination) ->
        action
            actor.Id
            $"{actor.Name} leads the party to {destination}, {exit.Label}"
            (NoRoll "moving along a known way"))

/// Everyone is "in the fight" when there is none; in one, only its combatants.
let private inFight (world: World) (id: CharacterId) =
    world.Combat
    |> Option.forall (fun combat -> combat.Order |> List.exists (fun combatant -> combatant.Id = id))

let private attack (world: World) (actor: Character) (phrase: string) =
    // Foes still standing first (a dead wolf and a live one share a name); anyone else here only words the refusal.
    let foes =
        others world actor.Id
        |> List.filter (fun character ->
            character.Kind = NonPlayer && character.Life <> Dead && inFight world character.Id)
        |> List.map characterCandidate

    let instead =
        let enemies =
            others world actor.Id
            |> List.filter (fun one ->
                one.Kind = NonPlayer
                && one.Life <> Dead
                && inFight world one.Id
                && (world.Combat.IsSome || one.Attitude = Hostile)
                && not (Spare.isKnockedOut world one.Id))

        match enemies with
        | [] -> $"you see no enemy here, so {ownWords}"
        | enemies -> $"""you can attack {enemies |> List.map _.Name |> few "or"}, or {ownWords}"""

    let target (said: string) =
        // One who lies knocked out (#546) is meant only when nobody else fits.
        let upright = foes |> List.filter (fun foe -> not (Spare.isKnockedOut world foe.Value))

        let found =
            match find said upright with
            | NotFound -> find said foes
            | found -> found

        match found with
        | Found id -> Ok world.Characters[id]
        | Ambiguous _ as several -> required "" said several |> Result.map (fun id -> world.Characters[id])
        | NotFound ->
            presentOr instead world actor.Id said
            |> Result.bind (fun id ->
                let target = world.Characters[id]

                if target.Life = Dead then Error $"{target.Name} is already dead; {instead}"
                elif target.Kind = NonPlayer then Error $"{target.Name} is not in this fight; {instead}"
                else Error $"{actor.Name} will not attack {target.Name}, a companion; {instead}")

    let attackWith (target: Character) (weapon: Item option) =
        let intent =
            match weapon with
            | Some weapon -> $"{actor.Name} attacks {target.Name} with {weapon.Name}"
            | None -> $"{actor.Name} attacks {target.Name}"

        action actor.Id intent (Attack(target.Id, weapon |> Option.map _.Id))

    splitOr
        "with"
        phrase
        (fun (targetSaid, weaponSaid) ->
            // An animal's bite is no thing that it holds (#582).
            let isOwn =
                World.isAnimal actor
                && actor.Attacks
                   |> List.tryHead
                   |> Option.exists (fun line ->
                       List.contains
                           (Slug.ofName (bare weaponSaid))
                           [ Slug.ofName line.Name; Slug.ofName $"its {line.Name}" ])

            Result.map2
                attackWith
                (target targetSaid)
                (if isOwn then Ok None else heldItem world actor weaponSaid |> Result.map Some))
        (target
         >> Result.map (fun target ->
             // With no weapon named, the one in hand (#582): a bare fist only for a hero who holds none.
             attackWith target (AttackChoice.weaponInHand world actor)))

/// The candidate for the name shown, not the thing itself.
let private shownAs (candidate: Candidate<'a>) =
    { Value = candidate.Shown
      Shown = candidate.Shown
      Names = candidate.Names }

let private useItem (world: World) (actor: Character) (phrase: string) =
    let near = held world actor.Id @ lyingHere world

    let item (said: string) =
        let fromPack =
            held world actor.Id
            |> List.tryFind (fun pack -> Objects.packHolds (Packs.holds world pack) said)
            |> Option.map (fun pack -> $"the {bare said} from the {pack.Name}")

        match findOrPacked world actor near itemCandidate said, fromPack with
        | NotFound, Some fromPack -> Ok fromPack
        | found, _ ->
            found
            |> required
                $"{actor.Name} has no {bare said} to hand; {havingInstead world actor (held world actor.Id @ Lookup.packed world actor.Id) said}"
                said
            |> Result.map (fun id -> world.Items[id].Name)

    // People first, the actor among them (by name or a self word; #149): the actor's item ids start with the
    // actor's name ("mira-rope"), so "on mira" would otherwise match their items.
    let target (said: string) =
        let self = shownAs (characterCandidate actor)

        let people =
            { self with
                Names = self.Names @ selfWords }
            :: (others world actor.Id |> List.map (characterCandidate >> shownAs))

        match find said people with
        | NotFound -> findOrPacked world actor near (itemCandidate >> shownAs) said
        | found -> found
        |> required
            $"""there is no {bare said} here; you can name {people |> List.map _.Shown |> few "or"}, or a thing to hand"""
            said

    splitOr
        "on"
        phrase
        (fun (itemSaid, targetSaid) ->
            Result.map2
                (fun (used: string) target ->
                    action actor.Id $"{actor.Name} uses {used} on {target}" (NoRoll "using an item"))
                (item itemSaid)
                (target targetSaid))
        (item
         >> Result.map (fun used -> action actor.Id $"{actor.Name} uses {used}" (NoRoll "using an item")))

let private give (world: World) (actor: Character) (phrase: string) =
    // Only the living take things: not the dead, not the downed (#156).
    let receiver (id: CharacterId) =
        match world.Characters[id].Life with
        | Alive -> Ok id
        | Down -> Error $"{name world id} is down and can take nothing; /use <item> on {name world id} uses it on them"
        | Dead -> Error $"{name world id} is dead and can take nothing; to lay it beside them, {ownWords}"

    let instead =
        match others world actor.Id |> List.filter _.Life.IsAlive with
        | [] -> $"nobody here can take it, so {ownWords}"
        | people -> $"""you can name {people |> List.map _.Name |> few "or"}"""

    firstSplit "to" phrase (fun (itemSaid, whoSaid) ->
        Result.map2
            (fun (given: Item) receiver ->
                action
                    actor.Id
                    $"{actor.Name} gives {given.Name} to {name world receiver}"
                    (NoRoll "handing something over"))
            (findOrPacked world actor (held world actor.Id) itemCandidate itemSaid
             |> asHeld world actor (held world actor.Id @ Lookup.packed world actor.Id) itemSaid)
            (presentAlive instead world actor.Id whoSaid |> Result.bind receiver))
    |> Option.defaultValue (Error "say who gets it: /give <item> to <character>")

let private skillCandidates =
    Srd.allSkills
    |> List.map (fun skill ->
        { Value = skill
          Shown = skillName skill
          Names = [ string skill; skillName skill ] })

let private check (world: World) (actor: Character) (phrase: string) =
    let skill (said: string) =
        let isMore = splits "on" said |> List.exists (fun (first, _) -> (find first skillCandidates).IsFound)

        find said skillCandidates
        |> required
            (if isMore then
                 $"name the skill alone, as in: /check insight; to say on whom, {ownWords}"
             else
                 $"""there is no skill called {said.Trim()}; the skills are {skillCandidates |> List.map _.Shown |> Names.joinAnd}""")
            said

    let checkFor (skill: Skill) (who: Character) =
        // No model sets the difficulty here: a command asks for an ordinary try, Medium (DC 15).
        action
            who.Id
            $"{who.Name} makes a {skillName skill} check"
            (Check($"the player asked for a {skillName skill} check", SkillCheck skill, Medium, Normal, None))

    // "/check bram perception", "/check perception bram": the hero with no "for".
    let namedBeside (phrase: string) =
        let words = phrase.Split(' ', StringSplitOptions.RemoveEmptyEntries) |> Array.toList

        [ 1 .. words.Length - 1 ]
        |> List.collect (fun at ->
            let first = String.concat " " (List.take at words)
            let rest = String.concat " " (List.skip at words)
            [ first, rest; rest, first ])
        |> List.tryPick (fun (whoSaid, skillSaid) ->
            match memberOrSelf world actor whoSaid, skill skillSaid with
            | Ok who, Ok said -> Some(who, said)
            | _ -> None)

    splitOr
        "for"
        phrase
        (fun (skillSaid, whoSaid) ->
            Result.map2 checkFor (skill skillSaid) (memberOrSelf world actor whoSaid |> Result.bind (able world)))
        (fun phrase ->
            match skill phrase, namedBeside phrase with
            | Error _, Some(who, said) -> able world who |> Result.map (checkFor said)
            | said, _ -> Result.map2 (fun who skill -> checkFor skill who) (able world actor) said)

let private dodge (world: World) (actor: Character) (argument: string) =
    // Not a dodge by whoever acts when the words name another hero.
    match memberNamed world argument with
    | Ok other when argument <> "" && other.Id <> actor.Id ->
        Error $"for {other.Name} to dodge, write {(Id.character other.Id)}: /dodge"
    | _ when
        Text.RegularExpressions.Regex.IsMatch(
            argument,
            @"(?i)\b(?:and|then)\s+(?:I\s+)?(?:attack|strike|hit|stab|slash|swing|shoot|fire|kick|punch|charge|cast|use|give|grab|move|run|help|heal|hide)s?\b"
        )
        ->
        Error $"/dodge is all that {actor.Name} does this round; type it alone, or {ownWords}"
    | _ -> Ok(action actor.Id $"{actor.Name} dodges" (Dodge "the player ordered a dodge"))

let private flee (world: World) (actor: Character) (phrase: string) =
    wayOut world phrase
    |> Result.bind (fun (exit, destination) ->
        if isShut exit then
            match openWays world with
            | [] -> Error "that way is shut, and no other is known; fight on, or /yield"
            | ways -> Error $"that way is shut; you can flee to {placesOf world ways}"
        else
            Ok(exit, destination))
    |> Result.map (fun (exit, destination) ->
        action actor.Id $"the party flees to {destination}, {exit.Label}" (Flee exit.To))

let private yieldFight (actor: Character) (words: string) =
    let said = if words = "" then "we yield" else words
    action actor.Id $"the party yields: \"{said}\"" (Yield said)

let private quotes = [| '"'; '“'; '”' |]

let private say (world: World) (actor: Character) (phrase: string) =
    match phrase.IndexOfAny quotes with
    | -1 -> Error "put the words in quotes: /say <character> \"...\""
    | start ->
        // "bram, "wait"" and "bram: "wait"" name Bram.
        let listener = phrase.Substring(0, start).Trim().TrimEnd(',', ':')
        let spoken = phrase.Substring(start).Trim(quotes).Trim()

        // An act or a second listener after the words: `"stop" and lower my sword`, `"hi" and tam "yo"`.
        let isMore =
            phrase.Substring(phrase.LastIndexOfAny quotes) |> Seq.exists Char.IsLetter
            && phrase.IndexOfAny quotes <> phrase.LastIndexOfAny quotes
            || Text.RegularExpressions.Regex.IsMatch(phrase, @"[""”]\s+and\s+[^""“”]*[""“]")

        if isMore then
            Error $"end with the words in quotes: /say <character> \"...\"; for more than that, {ownWords}"
        elif listener.Trim() = "" then
            Error "say who to: /say <character> \"...\""
        elif spoken = "" then
            Error "say something: /say <character> \"...\""
        else
            present world actor.Id listener
            |> Result.map (fun listener ->
                action actor.Id $"{actor.Name} says to {name world listener}: \"{spoken}\"" (NoRoll "talking"))

/// The ways to ask someone to join, in the player's words: the skill, and whether it is with food (#319: an animal's way).
let private recruitWays =
    [ for skill in Recruit.skills @ [ AnimalHandling ] do
          skillName skill, (skill, false)
      "food", (AnimalHandling, true) ]

/// Who is asked to join the party, by whom and how (#224), or why nobody can be.
let private recruiting (world: World) (actor: Character) (phrase: string) =
    let ask (skill: Skill, food: bool) (by: Character) (said: string) =
        let instead =
            match others world by.Id |> List.filter (fun one -> (Recruit.problems world one).IsEmpty) with
            | [] -> $"nobody here can be asked to join now, so {ownWords}"
            | people -> $"""you can ask {people |> List.map _.Name |> few "or"}"""

        presentAlive instead world by.Id said
        |> Result.bind (fun who ->
            match Recruit.problems world world.Characters[who] with
            | problem :: _ when problem.Contains ';' -> Error problem
            | problem :: _ -> Error $"{problem}; {instead}"
            | [] when World.isAnimal by ->
                Error $"{by.Name} is an animal and cannot ask anyone; add who asks, as in: by <party member>"
            | [] ->
                Ok(
                    { Who = who
                      By = by.Id
                      Skill = skill
                      Food = food }
                    : Recruit.Ask
                ))

    let ways =
        recruitWays
        |> List.map (fun (shown, way) ->
            { Value = way
              Shown = shown
              Names = [ shown ] })

    let withSkill (by: Character) (phrase: string) =
        splitOr
            "with"
            phrase
            (fun (whoSaid, skillSaid) ->
                find skillSaid ways
                |> required
                    "ask with persuasion, deception or intimidation, or win an animal over with animal handling or food"
                    skillSaid
                |> Result.bind (fun way -> ask way by whoSaid))
            // "The woman with frantic eyes": her look, and no way to ask her.
            (ask (snd recruitWays.Head) by)

    splitOr
        "by"
        phrase
        (fun (said, bySaid) ->
            memberOrSelf world actor bySaid
            |> Result.bind (able world)
            |> Result.bind (fun by -> withSkill by said))
        (fun phrase -> able world actor |> Result.bind (fun actor -> withSkill actor phrase))

/// A command offered to one hero: it names them, since one that names nobody is the first hero's.
let private offered (world: World) (hero: Character) (command: string) =
    if (World.heroes world).Length > 1 then $"{Id.character hero.Id}: {command}" else command

/// `/power <name>`: a power of this hero's own, or whose it is, or why it cannot be used now.
let private power (world: World) (character: Character) (argument: string) =
    let heroes = World.heroes world

    let typed (hero: Character) (entry: Features.Usable) =
        $""", as in: {offered world hero $"/power {entry.Name.ToLowerInvariant()}"}"""

    let instead =
        let having =
            character :: (heroes |> List.filter (fun hero -> hero.Id <> character.Id && Sheet.canAct hero))

        match
            having
            |> List.map (fun hero -> hero, ownPowers world hero)
            |> List.filter (snd >> List.isEmpty >> not)
        with
        | [] -> ownWords
        | (hero, powers) :: others ->
            let shown = if hero.Id = character.Id then [ hero, powers ] else (hero, powers) :: others

            shown
            |> List.map (fun (hero, powers) -> $"""{hero.Name} can use {powers |> List.map _.Name |> few "or"}""")
            |> String.concat ", "
            |> fun told -> told + typed hero powers.Head

    let use' (entry: Features.Usable) =
        let order = powerUse character entry

        Mechanics.tried world order
        |> Result.mapError (fun reason -> $"{reason}; {instead}")
        |> Result.map (fun () -> [ order ])

    match powersNamed [ character ] argument, powersNamed heroes argument with
    | Found entry, _
    | NotFound, Found entry when not (isForPower entry) ->
        match powerBlows |> List.tryFind (fun (blow, _, _) -> blow = entry) with
        | Some(_, blow, _) -> Error $"{entry.Name} goes with a blow, so {ownWords}, or in a fight type {blow.Usage}"
        | None -> Error $"{entry.Name} needs somebody to use it on, so {ownWords}"
    | NotFound, Found entry ->
        let owners = heroes |> List.filter (fun hero -> hasPower hero entry)
        let has = if owners.Length = 1 then "has" else "have"

        let how =
            owners
            |> List.tryFind (fun hero -> Sheet.canAct hero && Mechanics.isUsable world (powerUse hero entry))
            |> Option.map (fun hero -> typed hero entry)
            |> Option.defaultValue $", but not to use now, so {ownWords}"

        Error $"""{character.Name} has no {entry.Name}; {owners |> List.map _.Name |> few "and"} {has} it{how}"""
    | own, _ ->
        own
        |> required $"{character.Name} has no power called {argument}; {instead}" argument
        |> Result.bind use'

/// A command line's verb, in lower case, and what follows it.
let private verbAndArgument (input: string) =
    let text = input.Trim().TrimStart('/').Trim()

    match text.IndexOfAny [| ' '; '\t'; '\n'; '\r' |] with
    | -1 -> text.ToLowerInvariant(), ""
    | space -> text.Substring(0, space).ToLowerInvariant(), text.Substring(space + 1).Trim()

/// The commands about the book itself, which the page does (`bookVerbs` in web/src/quill.ts): they come here only with more words.
let private bookVerbs =
    [ "tear-out"; "party"; "quests"; "places"; "journal"; "gallery"; "bestiary"; "bind" ]

/// What the player can do instead of a command that there is not.
let private insteadOf (world: World) (verb: string) =
    match verb with
    | "trade"
    | "buy"
    | "sell"
    | "shop"
    | "barter" when world.Combat.IsSome ->
        Some "once the fight is over, a trader here can be asked with Trade under the page"
    | "sleep"
    | "camp" when world.Combat.IsSome -> Some "once the fight is over, the party sleeps with /rest long"
    | "ask" -> Some "a question to the DM goes alone, with no other order: /ask <question>"
    | "cast"
    | "spell"
    | "magic" -> Some $"to cast a spell, {ownWords}"
    | "trade"
    | "buy"
    | "sell"
    | "shop"
    | "barter" -> Some $"to trade, press Trade under the page when a trader is here, or {ownWords}"
    | "roll"
    | "dice" -> Some "the game rolls the dice; /check <skill> asks for a roll"
    | "sleep"
    | "camp" -> Some "the party sleeps with /rest long"
    | "hide"
    | "sneak" -> Some "a hero hides with /check stealth"
    | "undo"
    | "back" -> Some "/tear-out takes out the last page"
    | "inventory"
    | "sheet"
    | "stats" -> Some "/party opens the heroes' sheets"
    | "map" -> Some "/places opens the map"
    | _ -> None

/// The words that join a verb's arguments: one at the end of a command has nothing after it.
let private joining (verb: string) =
    match verb with
    | "use" -> [ "on" ]
    | "check" -> [ "for" ]
    | "recruit" -> [ "with"; "by" ]
    | "say"
    | "give"
    | "go"
    | "flee"
    | "yield"
    | "power" -> []
    | _ -> [ "with" ]

/// A second order runs on with no semicolon: "/attack wolf, bram: /dodge".
let private runsOn (argument: string) =
    let outside = Cues.outsideQuotes argument
    Text.RegularExpressions.Regex.IsMatch(outside, @"[^\s:/;]+:\s*/")

/// Why somebody outside the party does nothing that the player's words have them do.
let onlyTheParty = "only the party acts on the player's word"

/// Parse a command for `actor` (a party member). `/check ... for <character>` acts for someone else; a rest is the
/// whole party's. Ok: the actions, as the Interpreter would give them; Error: why the command does not fit.
let parse (world: World) (actor: CharacterId) (input: string) : Result<PlannedAction list, string> =
    let verb, argument = verbAndArgument input
    let available = verbsFor world
    let known = available |> List.map (fun verb -> $"/{verb.Verb}") |> String.concat ", "
    let forBook = bookVerbs |> List.map (fun verb -> $"/{verb}") |> String.concat ", "

    let usage verb =
        payVerb :: (powerBlows |> List.map (fun (_, verb, _) -> verb)) @ powerVerb :: fightVerbs @ verbs
        |> List.tryFind (fun candidate -> candidate.Verb = verb)
        |> Option.map _.Usage
        |> Option.defaultValue ""

    let isDangling =
        match argument.Split(' ', StringSplitOptions.RemoveEmptyEntries) |> Array.tryLast with
        | Some last -> joining verb |> List.contains (last.ToLowerInvariant())
        | None -> false

    match world.Characters.TryFind actor with
    | None -> Error $"no character '{Id.character actor}'"
    | Some _ when not (world.Party |> List.contains actor) -> Error onlyTheParty
    | Some character ->
        match verb with
        | "" -> Error $"type a command after the slash: {known}"
        | "pay" when (Ransom.stands world).IsNone ->
            Error $"nobody asks the party for gold now, so /pay has no use; to pay somebody, {ownWords}"
        | "pay" when argument <> "" -> Error "/pay gives the robbers the whole sum they ask for; type it alone"
        | "pay" ->
            Ransom.paying world Ransom.anybody []
            |> Result.requireSome $"nobody can hand the gold over now; {ownWords}"
        | _ when fightVerbs |> List.exists (fun candidate -> candidate.Verb = verb) && world.Combat.IsNone ->
            let instead = if verb = "flee" then "/go <exit> leaves" else ownWords
            Error $"there is no fight, so /{verb} has no use now; {instead}"
        | _ when world.Combat.IsSome && List.contains verb notInFight ->
            Error(
                let leaving = if (openWays world).IsEmpty then "/yield" else "/flee <exit>"

                if verb = "go" then $"the party cannot walk off in a fight; use {leaving}"
                elif verb = "recruit" then "nobody joins the party during a fight; ask once it is over"
                else $"there is no time to rest in a fight; end it first, or use {leaving}"
            )
        | _ when List.contains verb bookVerbs -> Error $"/{verb} goes alone, with nothing before or after it"
        // A power that is spent is still a power: it is refused by its name.
        | _ when
            not (available |> List.exists (fun candidate -> candidate.Verb = verb))
            && not (verb = powerVerb.Verb && World.heroes world |> List.exists hasAnyPower)
            ->
            match insteadOf world verb, powerBlows |> List.tryFind (fun (_, power, _) -> power.Verb = verb) with
            | Some instead, _ -> Error $"there is no /{verb} command; {instead}"
            | None, Some(entry, _, _) when World.heroes world |> List.exists (fun hero -> hasPower hero entry) ->
                Error $"/{verb} is for a fight; {ownWords}"
            | None, Some(entry, _, _) ->
                Error $"nobody in the party has {entry.Name}, so /{verb} has no use; {ownWords}"
            | None, None when verb = powerVerb.Verb ->
                Error $"nobody in the party has a power for /power to use now; {ownWords}"
            | None, None ->
                Error
                    $"there is no /{verb} command; the commands are {known}, and /ask for a question to the DM; for the book, {forBook}; or {ownWords}, with no slash"
        | _ when verb <> "say" && verb <> "yield" && runsOn argument ->
            Error(
                if world.Combat.IsSome then
                    "put a semicolon between two orders, as in: /dodge; name: /dodge"
                else
                    $"outside a fight a command stands alone; for more than one act, {ownWords}"
            )
        | "rest" -> rest world argument
        | "yield"
        | "dodge" when not (Sheet.canAct character) -> Error(unable world character)
        | "yield" -> Ok(yieldFight character argument)
        | "dodge" -> dodge world character argument
        | _ when argument = "" || isDangling -> Error $"say more: {usage verb}"
        // /check may act for another party member, who is checked there.
        | "check" -> check world character argument
        // The roll waits for the person's own answer (Recruit.action, set by the engine).
        | "recruit" ->
            recruiting world character argument
            |> Result.map (fun ask ->
                [ if World.isAnimal world.Characters[ask.Who] then
                      Recruit.winning world ask
                  else
                      Recruit.action world ask (Some Recruit.Persuadable) ])
        | _ when not (Sheet.canAct character) -> Error(unable world character)
        | "say" when World.isAnimal character ->
            Error $"{character.Name} is an animal and cannot talk; for what it does instead, {ownWords}"
        | "go" -> go world character argument
        | "flee" -> flee world character argument
        | "attack" -> attack world character argument
        | "spare" -> attack world character argument |> Result.bind (List.traverseResultM (Spare.typed world))
        | "power" -> power world character argument
        | _ when powerBlows |> List.exists (fun (_, power, _) -> power.Verb = verb) ->
            let entry, _, said = powerBlows |> List.find (fun (_, power, _) -> power.Verb = verb)

            // Without the weapon named, when the hero who is offered the blow does not hold it.
            let typed (hero: Character) (verb: string) =
                argument :: (splits "with" argument |> List.map fst)
                |> List.tryFind (attack world hero >> Result.isOk)
                |> Option.map (fun said -> offered world hero $"/{verb} {said}")

            let instead =
                World.heroes world
                |> List.filter (fun hero -> Sheet.canAct hero && (Mechanics.featureReady hero entry).IsOk)
                |> List.tryPick (fun hero ->
                    typed hero verb |> Option.map (fun command -> $"{hero.Name} has it: {command}"))
                |> Option.orElse (
                    typed character "attack" |> Option.map (fun command -> $"{command} strikes without it")
                )
                |> Option.defaultValue ownWords

            Mechanics.featureReady character entry
            |> Result.mapError (fun reason -> $"{reason}; {instead}")
            |> Result.bind (fun () -> attack world character argument)
            |> Result.map (fun blow ->
                blow @ action character.Id $"{character.Name} {said}" (UseFeature(FeatureId entry.Key, None)))
        | "use" -> useItem world character argument
        | "give" -> give world character argument
        | _ -> say world character argument

/// A line's parts: split at each semicolon that is not inside quotes, so `/say bram "wait; listen"` stays one.
let private parts (line: string) =
    let step (parts: string list, quoted: bool) (letter: char) =
        if letter = ';' && not quoted then
            "" :: parts, quoted
        else
            parts.Head + string letter :: parts.Tail, quoted <> Array.contains letter quotes

    line
    |> Seq.fold step ([ "" ], false)
    |> fst
    |> List.rev
    |> List.map _.Trim()
    |> List.filter (fun part -> part <> "")

/// The name and the command of a part that begins with the member it is for: `mira: /dodge`.
let private addressed (part: string) =
    match part.Split(':', 2) with
    | [| who; command |] when who.Trim() <> "" && not (who.Contains '/') && isCommand command -> Some(who, command)
    | _ -> None

/// Whether a turn's input is the command that pays the robbers (#531).
let pays (input: string) =
    match parts (input.Trim()) with
    | [ part ] ->
        let command = addressed part |> Option.map snd |> Option.defaultValue part
        isCommand command && fst (verbAndArgument command) = "pay"
    | _ -> false

/// The hero who alone did something on the last page, for a command that names nobody.
let lastDoer (pages: Page list) : CharacterId option =
    pages
    |> List.tryLast
    |> Option.bind (fun page ->
        let party =
            page.Actions
            |> List.filter (fun action -> not action.Kind.IsDodge)
            |> List.map _.Actor
            |> List.distinct

        match party with
        | [ one ] -> Some one
        | _ -> None)

/// Who gives a command that names nobody: the default actor, or for a power that they lack the one hero who has it (#614).
let private giver (world: World) (defaultActor: CharacterId) (input: string) =
    let verb, argument = verbAndArgument input

    let isAsked (entry: Features.Usable) =
        powerBlows |> List.exists (fun (blow, power, _) -> blow = entry && power.Verb = verb)
        || (verb = powerVerb.Verb && powersNamed (World.heroes world) argument = Found entry)

    let able =
        World.heroes world
        |> List.filter (fun hero -> Features.usable |> List.exists (fun entry -> isAsked entry && hasPower hero entry))
        |> List.map _.Id

    match able with
    | [ one ] -> one
    | _ -> defaultActor

/// One order of a fight line: `mira: /dodge` is for Mira, `/dodge` for the default actor.
let private order (world: World) (defaultActor: CharacterId) (part: string) =
    let colon = part.IndexOf ':'
    let slash = part.IndexOf '/'

    if colon > 0 && (slash < 0 || colon < slash) then
        memberNamed world (part.Substring(0, colon))
        |> Result.bind (fun who -> parse world who.Id (part.Substring(colon + 1)))
    else
        parse world (giver world defaultActor part) part

/// `/flee` and `/yield` are written once and are the whole party's (§3.2: it leaves and gives up together), so every
/// member in the fight who can act gets the order (#304).
let private wholeParty (world: World) (order: PlannedAction) =
    let fighting =
        world.Combat |> Option.map (fun combat -> combat.Order |> List.map _.Id) |> Option.defaultValue []

    world.Party
    |> List.filter (fun id -> List.contains id fighting && world.Characters.TryFind id |> Option.exists Sheet.canAct)
    |> List.map (fun id -> { order with Actor = id })

/// A fight line (#104): several orders, one per party member, joined by semicolons: `/attack wolf; mira: /dodge`.
/// A refused part refuses the whole line. `/flee` and `/yield` are the whole party's, so they stand alone.
let private fightLine (world: World) (defaultActor: CharacterId) (input: string) =
    result {
        let isOrder (part: string) = isCommand part || (addressed part).IsSome

        // "/yield we give up; do not hurt us": the semicolon is in the words.
        let parts =
            match parts (input.Trim()) with
            | first :: (_ :: _ as others) when
                isCommand first && fst (verbAndArgument first) = "yield" && not (List.exists isOrder others)
                ->
                [ input.Trim() ]
            | parts -> parts

        let isPaying (part: string) = pays (part.Substring(part.IndexOf ':' + 1))

        do!
            (parts.Length <= 1 || not (List.exists isPaying parts))
            |> Result.requireTrue "/pay is the whole party's order; give it alone"

        // "una: /power rage; /attack wolf": a power beside the action leaves the next order hers.
        let next (given: PlannedAction list) (part: string) =
            let actor =
                match List.tryLast given with
                | Some last when given |> List.forall (fun one -> one.Actor <> last.Actor || isBonusFeature one.Kind) ->
                    last.Actor
                | _ -> defaultActor

            order world actor part |> Result.map (List.append given)

        let! actions =
            (Ok [], parts) ||> List.fold (fun given part -> given |> Result.bind (fun given -> next given part))

        return!
            match actions |> List.tryFind (fun action -> action.Kind.IsFlee || action.Kind.IsYield), actions with
            | Some _, _ :: _ :: _ -> Error "fleeing or yielding is the whole party's order; give it alone"
            | Some order, _ -> Ok(wholeParty world order)
            | None, _ ->
                match
                    actions
                    |> List.filter (fun action -> not (isBonusFeature action.Kind))
                    |> List.countBy _.Actor
                    |> List.tryFind (fun (_, count) -> count > 1)
                with
                | Some(character, _) -> Error $"{name world character} has two orders; one for each member"
                | None -> Ok actions
    }

/// The words are a command, for whoever acts or for a hero they name first (`bram: /check stealth`, #582).
let isOrder (world: World) (input: string) =
    isCommand input || (addressed input |> Option.exists (fst >> memberNamed world >> Result.isOk))

/// A turn's input as actions, when it is a command: None for free text (the Interpreter reads it); Some Error when
/// the command does not fit the world or nobody can act. The actor is `defaultActor` (part B may let the quill pick).
let ofInput (world: World) (input: string) : Result<PlannedAction list, string> option =
    if not (isOrder world input) then
        None
    else
        let run (actor: CharacterId) =
            if world.Combat.IsSome then
                fightLine world actor input
            else
                match parts input with
                | _ :: others when others |> List.exists (fun part -> isCommand part || (addressed part).IsSome) ->
                    Error $"outside a fight a command stands alone; for more than one act, {ownWords}"
                | [ only ] -> order world actor only
                | _ -> order world actor input

        match defaultActor world, world.Party with
        | _ when World.partyDead world ->
            Some(Error "the whole party is dead; tear out the last page, or tell it another way from an earlier one")
        | Some actor, _ -> Some(run actor)
        // Nobody can act, but a rest needs nobody to act (Mechanics.settleRest picks who); the rest is refused.
        | None, first :: _ -> Some(run first)
        | None, [] -> Some(Error "there is no party")

/// `ofInput`, in which a thing that is used with nobody named is that of the hero who acted last, if they have it: "/use oil" takes
/// their own oil and not the first hero's.
let ofInputAfter (last: CharacterId option) (world: World) (input: string) : Result<PlannedAction list, string> option =
    let own =
        last
        |> Option.filter (fun who ->
            isCommand input
            && fst (verbAndArgument input) = "use"
            && world.Combat.IsNone
            && List.contains who world.Party
            && Sheet.canAct world.Characters[who])
        |> Option.bind (fun who ->
            match parse world who input with
            | Ok actions -> Some(Ok actions)
            | Error _ -> None)

    own |> Option.orElseWith (fun () -> ofInput world input)

/// Where a `/go` turn leads, when it is one and fits: the place and its name.
let goesTo (world: World) (input: string) : (LocationId * string) option =
    let command = addressed input |> Option.map snd |> Option.defaultValue input

    match verbAndArgument command, ofInput world input with
    | ("go", phrase), Some(Ok _) when isCommand command ->
        wayOut world phrase |> Result.toOption |> Option.map (fun (exit, name) -> exit.To, name)
    | _ -> None

/// The ask of a `/recruit` turn (#224), when it is one and fits.
let recruit (world: World) (input: string) : Recruit.Ask option =
    let command, actor =
        match addressed input with
        | Some(who, command) -> command, memberNamed world who |> Result.toOption
        | None -> input, defaultActor world |> Option.map (fun id -> world.Characters[id])

    match verbAndArgument command, actor with
    | ("recruit", argument), Some actor when isCommand command -> recruiting world actor argument |> Result.toOption
    | _ -> None

/// The words the Resolver and Narrator read for a command turn: the actions' intents, as prose.
let said (actions: PlannedAction list) =
    actions
    // An order the whole party holds is said once.
    |> List.distinctBy (fun action ->
        (if action.Kind.IsFlee || action.Kind.IsYield then None else Some action.Actor), action.Intent)
    |> List.map (fun action ->
        let intent = action.Intent.Trim()

        if intent.EndsWith '.' || intent.EndsWith '!' || intent.EndsWith '?' || intent.EndsWith '"' then
            intent
        else
            intent + ".")
    |> String.concat " "

/// The words the Resolver and Narrator read for a round page (#115): the party's orders as played, defaults
/// included, as `said` writes them, without any order of a member who could not act as the round began
/// (`Mechanics.hideFallen`). Never the player's words: those can give a downed member an act.
let roundSaid (world: World) (orders: PlannedAction list) =
    orders
    |> List.filter (fun order -> world.Party |> List.contains order.Actor)
    |> fun party -> Mechanics.hideFallen world party [] |> fst
    |> said

/// A turn page's words without the acts nobody did (#385): `words` (what the player wrote), unless they gave an
/// act to a member who could not act (`Mechanics.hideUnable`); then the party's acts that are left, as `said` writes them,
/// each with its actor's name.
let private wordsFor (world: World) (shown: PlannedAction list) (actions: PlannedAction list) (words: string) =
    let withName (action: PlannedAction) =
        let actor = world.Characters[action.Actor]

        if (Spellcasting.namedAt actor action.Intent).IsSome then
            action
        else
            { action with
                Intent = $"{actor.Name}: {action.Intent}" }

    if shown.Length = actions.Length then
        words
    else
        match shown |> List.filter (fun action -> List.contains action.Actor world.Party) with
        | [] when world.Party |> List.exists (fun id -> Sheet.canAct world.Characters[id]) ->
            "Nothing for those who can act."
        | [] -> "Nobody in the party can act."
        | acts -> acts |> List.map withName |> said

/// The words the Resolver and Narrator read for a turn page (#385, `wordsFor`). The checks made while the page is
/// written read the player's words.
let turnSaid (world: World) (outcome: Mechanics.Outcome) (actions: PlannedAction list) (words: string) =
    wordsFor world (Mechanics.hideUnable world outcome actions |> fst) actions words

/// What the player wrote for a page, as the book shows it: a command in words ("Bram makes a Stealth check"), and their own
/// words as they are. `world`: the world before the page.
let inWords (world: World) (input: string) =
    match ofInput world input with
    | Some(Ok actions) when not actions.IsEmpty ->
        // The models read "makes a Athletics check" as it is.
        Regex.Replace((said actions).TrimEnd '.', @"\bmakes a (?=[AEIOU])", "makes an ")
    | _ -> input

/// The words the Narrator read for a stored page (#408), for the questions asked after it. `world`: the world before it.
let pageSaid (world: World) (page: Page) =
    match page.Round with
    | Some _ -> roundSaid world page.Actions
    | None ->
        let words =
            // A march has no acts.
            if isOrder world page.Input && not page.Actions.IsEmpty then
                said page.Actions
            else
                inWords world page.Input

        wordsFor world (Mechanics.shownActs world page) page.Actions words

// ---------- Completions ----------

/// One choice for an argument: the words to insert and, for a skill, whether the character is proficient, or for a way out,
/// where it leads.
type Choice =
    { Value: string
      Id: string option
      Note: string option }

/// One argument of a verb: its name, the keyword before it (with, on, to, for), and its choices now.
type Argument =
    { Name: string
      Keyword: string option
      Optional: bool
      Choices: Choice list }

type VerbChoices =
    {
        Verb: string
        Usage: string
        Help: string
        /// Some true for a class power, which the quill offers for every hero who has it, by name.
        Power: bool option
        Arguments: Argument list
    }

/// For one party member: each verb and its arguments' current choices.
type ActorChoices =
    { Actor: string
      Name: string
      Verbs: VerbChoices list }

/// The commands as the quill offers them, from the players' view of the world: for each party member, every verb
/// with its arguments' choices (exits from here, never hidden ones; what the actor holds; who is present; the
/// party; the skills, the actor's proficient ones first). `Default` is the party member a command acts for.
type Completions =
    { Default: string option
      Actors: ActorChoices list }

let private choice (value: string) (id: string) =
    { Value = value
      Id = Some id
      Note = None }

let private plain (value: string) =
    { Value = value
      Id = None
      Note = None }

let private argument name keyword optional choices =
    { Name = name
      Keyword = keyword
      Optional = optional
      Choices = choices }

let private forActor (world: World) (actor: Character) =
    // The words to insert are the name, or the id when another choice has the same name (two wolves).
    let byName (named: (string * string) list) =
        named
        |> List.map (fun (shown, id) ->
            if named |> List.filter (fst >> normal >> (=) (normal shown)) |> List.length > 1 then
                choice id id
            else
                choice shown id)

    let characters list =
        list |> List.map (fun (character: Character) -> character.Name, Id.character character.Id) |> byName

    // In a fight a foe is shown with how far off it stands ("near").
    let zoned (choices: Choice list) =
        choices
        |> List.map (fun choice ->
            world.Combat
            |> Option.bind (fun combat ->
                combat.Order
                |> List.tryFind (fun combatant -> Some(Id.character combatant.Id) = choice.Id)
                |> Option.bind _.Zone)
            |> Option.map (fun zone ->
                { choice with
                    Note = Some((string zone).ToLowerInvariant()) })
            |> Option.defaultValue choice)

    let items list = list |> List.map (fun (item: Item) -> item.Name, Id.item item.Id) |> byName
    let present = others world actor.Id

    let targets =
        present |> List.filter (fun character -> character.Kind = NonPlayer && character.Life <> Dead)

    let holding = held world actor.Id
    let having = holding @ Lookup.packed world actor.Id

    // A way out with the place it leads to ("the way back": Harrow Mill), unless its own words name that place.
    let ways (exits: Exit list) =
        let leadsTo (exit: Exit) =
            world.Locations.TryFind exit.To
            |> Option.map _.Name
            |> Option.filter (fun name -> not ((normal exit.Label).Contains(normal name)))

        List.map2
            (fun (choice: Choice) exit -> { choice with Note = leadsTo exit })
            (exits |> List.map (fun exit -> exit.Label, Id.location exit.To) |> byName)
            exits

    let party = world.Party |> List.choose world.Characters.TryFind

    let skills =
        Srd.allSkills
        |> List.sortBy (fun skill -> if actor.SkillProficiencies.Contains skill then 0 else 1)
        |> List.map (fun skill ->
            { plain (skillName skill) with
                Note = if actor.SkillProficiencies.Contains skill then Some "proficient" else None })

    let arguments verb =
        match verb with
        | "rest" -> [ argument "kind" None false [ plain "short"; plain "long" ] ]
        | "go" -> [ argument "exit" None false (ways (exits world)) ]
        | "flee" -> [ argument "exit" None false (openWays world |> ways) ]
        | "pay"
        | "dodge" -> []
        | "yield" -> [ argument "words" None true [] ]
        | "power" -> [ argument "name" None false (ownPowers world actor |> List.map (_.Name >> plain)) ]
        | "attack"
        | "spare"
        | "surge"
        | "stun"
        | "reckless"
        | "aim" ->
            [ argument
                  "target"
                  None
                  false
                  (characters (targets |> List.filter (fun character -> inFight world character.Id)) |> zoned)
              argument "weapon" (Some "with") true (items holding) ]
        | "use" ->
            [ argument "item" None false (items (having @ lyingHere world))
              argument "target" (Some "on") true (characters present @ items (having @ lyingHere world)) ]
        | "give" ->
            [ argument "item" None false (items having)
              argument
                  "character"
                  (Some "to")
                  false
                  (characters (present |> List.filter (fun character -> character.Life = Alive))) ]
        | "recruit" ->
            [ argument
                  "character"
                  None
                  false
                  (characters (targets |> List.filter (fun character -> (Recruit.problems world character).IsEmpty)))
              argument "skill" (Some "with") true (recruitWays |> List.map (fst >> plain))
              argument "party member" (Some "by") true (characters (party |> List.filter (World.isAnimal >> not))) ]
        | "check" -> [ argument "skill" None false skills; argument "character" (Some "for") true (characters party) ]
        | _ -> [ argument "character" None false (characters present) ]

    { Actor = Id.character actor.Id
      Name = actor.Name
      Verbs =
        verbsFor world
        |> List.filter (fun verb ->
            not (World.isAnimal actor && List.contains verb.Verb [ "say"; "recruit" ])
            && canGive world actor verb)
        |> List.map (fun verb ->
            { Verb = verb.Verb
              Usage = verb.Usage
              Help = verb.Help
              Power =
                if
                    verb.Verb = powerVerb.Verb
                    || powerBlows |> List.exists (fun (_, power, _) -> power.Verb = verb.Verb)
                then
                    Some true
                else
                    None
              Arguments = arguments verb.Verb }) }

let completions (world: World) : Completions =
    { Default = defaultActor world |> Option.map Id.character
      Actors = world.Party |> List.choose world.Characters.TryFind |> List.map (forActor world) }
