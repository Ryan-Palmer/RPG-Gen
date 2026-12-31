/// Slash commands in the quill (#89, part A). For a well-defined act the player can say exactly what to do:
/// `/attack wolf with shortsword` parses, against the world, into the same `PlannedAction list` the Interpreter
/// would write, so the turn skips the Interpreter and its side questions (no misread, no false roll). A command that
/// does not fit the world is refused with a reason ("there is no way north from here"), and no page is written.
/// Everything here is the players' view: hidden exits and destroyed items are never offered or accepted.
module RPGGen.Core.Commands

open System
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
            if several |> List.filter (fun other -> other.Shown = candidate.Shown) |> List.length > 1 then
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

/// "a rope", "an oil flask", "the bell" (a phrase with its own article is kept as said).
let private withArticle (phrase: string) =
    let trimmed = phrase.Trim()
    let lowered = trimmed.ToLowerInvariant()

    if articles |> List.exists lowered.StartsWith then trimmed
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
        Help = "take the Dodge action: attacks against you have Disadvantage this round" }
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
          [ "action-surge", "surge", "attack twice in one turn, once until the next rest", "surges and strikes again"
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

let private ownPowers (world: World) (character: Character) =
    Features.usable
    |> List.filter (fun entry ->
        entry.Aim = Features.Self
        && entry.Feature <> Features.ActionSurge
        && hasPower character entry
        // Never one that would only be refused.
        && Mechanics.isUsable
            world
            { Actor = character.Id
              Intent = entry.Name
              Kind = UseFeature(FeatureId entry.Key, None) })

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
    | blows, _ -> $"""In a fight, type {String.concat " or " blows}."""

/// Whether this hero has what the command uses.
let private canGive (world: World) (character: Character) (verb: Verb) =
    match powerBlows |> List.tryFind (fun (_, power, _) -> power.Verb = verb.Verb) with
    | Some(entry, _, _) -> hasPower character entry
    | None -> verb.Verb <> powerVerb.Verb || not (ownPowers world character).IsEmpty

/// Commands that make no sense while a fight is on: the round has no time for them (leaving is `/flee`).
let private notInFight = [ "rest"; "go"; "recruit" ]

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

let private present (world: World) (actor: CharacterId) (phrase: string) =
    find phrase (others world actor |> List.map characterCandidate)
    |> required $"there is no {phrase.Trim()} here" phrase

/// As `present`, but a dead namesake is in no living one's way. "Tam" stays Old Tam when he is dead, and is never Tamsin.
let private presentAlive (world: World) (actor: CharacterId) (phrase: string) =
    let everybody = others world actor
    let living = everybody |> List.filter _.Life.IsAlive

    let among =
        match find phrase (everybody |> List.map characterCandidate) with
        | Found who when world.Characters[who].Life = Dead ->
            living |> List.filter (fun other -> normal other.Name = normal world.Characters[who].Name)
        | Ambiguous _ -> living
        | _ -> []

    match find phrase (among |> List.map characterCandidate) with
    | NotFound -> present world actor phrase
    | found -> found |> required $"there is no {phrase.Trim()} here" phrase

/// What the words name among `near`; only when that is nothing, what they name in the actor's bags.
let private findOrPacked (world: World) (actor: Character) (near: Item list) (toCandidate: Item -> Candidate<'a>) said =
    match find said (near |> List.map toCandidate) with
    | NotFound -> find said (Lookup.packed world actor.Id |> List.map toCandidate)
    | found -> found

let private asHeld (world: World) (actor: Character) (said: string) found =
    found
    |> required $"{actor.Name} does not hold {withArticle said}" said
    |> Result.map (fun id -> world.Items[id])

let private heldItem (world: World) (actor: Character) (said: string) =
    find said (held world actor.Id |> List.map itemCandidate) |> asHeld world actor said

/// A member of the party, by the words that name them.
let private memberNamed (world: World) (said: string) =
    find said (world.Party |> List.choose world.Characters.TryFind |> List.map characterCandidate)
    |> required $"{said.Trim()} is not in the party" said
    |> Result.map (fun id -> world.Characters[id])

let private able (who: Character) = if Sheet.canAct who then Ok who else Error $"{who.Name} cannot act right now"

let private rest (world: World) (argument: string) =
    let kind =
        match normal argument with
        | "short" -> Ok ShortRest
        | "long" -> Ok LongRest
        | _ -> Error "rest short or long: /rest short|long"

    kind
    |> Result.bind (fun kind ->
        // Who rests is code's choice, as when the rest check adds one (Mechanics.settleRest): the downed rest too.
        match Mechanics.settleRest world (Some kind) [] with
        | rest, true ->
            match Rest.restRefusal world kind with
            | Some reason -> Error reason
            | None -> Ok rest
        | _ -> Error "nobody in the party can rest")

/// The exit a phrase names, and the name of the place it leads to.
let private wayOut (world: World) (phrase: string) =
    find phrase (exits world |> List.map (exitCandidate world))
    |> required $"there is no way {phrase.Trim()} from here" phrase
    |> Result.map (fun exit ->
        exit, world.Locations.TryFind exit.To |> Option.map _.Name |> Option.defaultValue (Id.location exit.To))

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
            present world actor.Id said
            |> Result.bind (fun id ->
                let target = world.Characters[id]

                if target.Life = Dead then Error $"{target.Name} is already dead"
                elif target.Kind = NonPlayer then Error $"{target.Name} is not in this fight"
                else Error $"{actor.Name} will not attack {target.Name}, a companion")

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
            Result.map2 attackWith (target targetSaid) (heldItem world actor weaponSaid |> Result.map Some))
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
        findOrPacked world actor near itemCandidate said
        |> required $"{actor.Name} has no {said.Trim()} to hand" said
        |> Result.map (fun id -> world.Items[id])

    // People first, the actor among them (by name or a self word; #149): the actor's item ids start with the
    // actor's name ("mira-rope"), so "on mira" would otherwise match their items.
    let target (said: string) =
        let self = shownAs (characterCandidate actor)

        let people =
            { self with
                Names = self.Names @ [ "me"; "myself"; "herself"; "himself"; "themself"; "themselves"; "self" ] }
            :: (others world actor.Id |> List.map (characterCandidate >> shownAs))

        match find said people with
        | NotFound -> findOrPacked world actor near (itemCandidate >> shownAs) said
        | found -> found
        |> required $"there is no {said.Trim()} here" said

    splitOr
        "on"
        phrase
        (fun (itemSaid, targetSaid) ->
            Result.map2
                (fun (used: Item) target ->
                    action actor.Id $"{actor.Name} uses {used.Name} on {target}" (NoRoll "using an item"))
                (item itemSaid)
                (target targetSaid))
        (item
         >> Result.map (fun used -> action actor.Id $"{actor.Name} uses {used.Name}" (NoRoll "using an item")))

let private give (world: World) (actor: Character) (phrase: string) =
    // Only the living take things: not the dead, not the downed (#156).
    let receiver (id: CharacterId) =
        match world.Characters[id].Life with
        | Alive -> Ok id
        | Down -> Error $"{name world id} is down"
        | Dead -> Error $"{name world id} is dead"

    firstSplit "to" phrase (fun (itemSaid, whoSaid) ->
        Result.map2
            (fun (given: Item) receiver ->
                action
                    actor.Id
                    $"{actor.Name} gives {given.Name} to {name world receiver}"
                    (NoRoll "handing something over"))
            (findOrPacked world actor (held world actor.Id) itemCandidate itemSaid |> asHeld world actor itemSaid)
            (presentAlive world actor.Id whoSaid |> Result.bind receiver))
    |> Option.defaultValue (Error "say who gets it: /give <item> to <character>")

let private skillCandidates =
    Srd.allSkills
    |> List.map (fun skill ->
        { Value = skill
          Shown = skillName skill
          Names = [ string skill; skillName skill ] })

let private check (world: World) (actor: Character) (phrase: string) =
    let skill (said: string) = find said skillCandidates |> required $"there is no skill called {said.Trim()}" said

    let checkFor (skill: Skill) (who: Character) =
        // No model sets the difficulty here: a command asks for an ordinary try, Medium (DC 15).
        action
            who.Id
            $"{who.Name} makes a {skillName skill} check"
            (Check($"the player asked for a {skillName skill} check", SkillCheck skill, Medium, Normal, None))

    splitOr
        "for"
        phrase
        (fun (skillSaid, whoSaid) ->
            Result.map2 checkFor (skill skillSaid) (memberNamed world whoSaid |> Result.bind able))
        (fun phrase -> Result.map2 (fun who skill -> checkFor skill who) (able actor) (skill phrase))

let private dodge (actor: Character) = action actor.Id $"{actor.Name} dodges" (Dodge "the player ordered a dodge")

let private flee (world: World) (actor: Character) (phrase: string) =
    wayOut world phrase
    |> Result.bind (fun (exit, destination) -> if isShut exit then Error "that way is shut" else Ok(exit, destination))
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

        if listener.Trim() = "" then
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
        presentAlive world by.Id said
        |> Result.bind (fun who ->
            match Recruit.problems world world.Characters[who] with
            | problem :: _ -> Error problem
            | [] when World.isAnimal by -> Error $"{by.Name} is an animal and cannot ask anyone"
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
        firstSplit "with" phrase (fun (whoSaid, skillSaid) ->
            find skillSaid ways
            |> required
                "ask with persuasion, deception or intimidation, or win an animal over with animal handling or food"
                skillSaid
            |> Result.bind (fun way -> ask way by whoSaid))
        |> Option.defaultWith (fun () -> ask (snd recruitWays.Head) by phrase)

    firstSplit "by" phrase (fun (said, bySaid) ->
        memberNamed world bySaid |> Result.bind able |> Result.bind (fun by -> withSkill by said))
    |> Option.defaultWith (fun () -> able actor |> Result.bind (fun actor -> withSkill actor phrase))

/// A command line's verb, in lower case, and what follows it.
let private verbAndArgument (input: string) =
    let text = input.Trim().TrimStart('/')

    match text.IndexOf ' ' with
    | -1 -> text.ToLowerInvariant(), ""
    | space -> text.Substring(0, space).ToLowerInvariant(), text.Substring(space + 1).Trim()

/// Parse a command for `actor` (a party member). `/check ... for <character>` acts for someone else; a rest is the
/// whole party's. Ok: the actions, as the Interpreter would give them; Error: why the command does not fit.
let parse (world: World) (actor: CharacterId) (input: string) : Result<PlannedAction list, string> =
    let verb, argument = verbAndArgument input
    let available = verbsFor world
    let known = available |> List.map (fun verb -> $"/{verb.Verb}") |> String.concat ", "

    let usage verb =
        payVerb :: (powerBlows |> List.map (fun (_, verb, _) -> verb)) @ powerVerb :: fightVerbs @ verbs
        |> List.tryFind (fun candidate -> candidate.Verb = verb)
        |> Option.map _.Usage
        |> Option.defaultValue ""

    match world.Characters.TryFind actor with
    | None -> Error $"no character '{Id.character actor}'"
    | Some _ when not (world.Party |> List.contains actor) -> Error "only the party acts on the player's word"
    | Some character ->
        match verb with
        | "" -> Error $"type a command after the slash: {known}"
        | "pay" when (Ransom.stands world).IsNone -> Error "nobody asks the party for gold now, so /pay has no use"
        | "pay" when argument <> "" -> Error "/pay gives the robbers the whole sum they ask for; type it alone"
        | "pay" -> Ransom.paying world Ransom.anybody [] |> Result.requireSome "nobody can pay now"
        | _ when fightVerbs |> List.exists (fun candidate -> candidate.Verb = verb) && world.Combat.IsNone ->
            Error $"there is no fight, so /{verb} has no use now"
        | _ when world.Combat.IsSome && List.contains verb notInFight ->
            Error(
                if verb = "go" then "the party cannot walk off in a fight; use /flee <exit>"
                elif verb = "recruit" then "nobody joins the party during a fight"
                else "there is no time to rest in a fight"
            )
        | _ when not (available |> List.exists (fun candidate -> candidate.Verb = verb)) ->
            Error $"there is no /{verb} command; the commands are {known}, and /ask for a question to the DM"
        | "rest" -> rest world argument
        | "yield"
        | "dodge" when not (Sheet.canAct character) -> Error $"{character.Name} cannot act right now"
        | "yield" -> Ok(yieldFight character argument)
        | "dodge" -> Ok(dodge character)
        | _ when argument = "" -> Error $"say more: {usage verb}"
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
        | _ when not (Sheet.canAct character) -> Error $"{character.Name} cannot act right now"
        | "say" when World.isAnimal character -> Error $"{character.Name} is an animal and cannot talk"
        | "go" -> go world character argument
        | "flee" -> flee world character argument
        | "attack" -> attack world character argument
        | "spare" -> attack world character argument |> Result.bind (List.traverseResultM (Spare.typed world))
        | "power" ->
            let said = argument.Trim()

            match
                ownPowers world character
                |> List.tryFind (fun entry -> entry.Name.Equals(said, StringComparison.OrdinalIgnoreCase))
            with
            | None -> Error $"{character.Name} has no power called {said} to use now"
            | Some entry ->
                Mechanics.featureReady character entry
                |> Result.map (fun () ->
                    action character.Id $"{character.Name} uses {entry.Name}" (UseFeature(FeatureId entry.Key, None)))
        | _ when powerBlows |> List.exists (fun (_, power, _) -> power.Verb = verb) ->
            let entry, _, said = powerBlows |> List.find (fun (_, power, _) -> power.Verb = verb)

            Mechanics.featureReady character entry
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

/// Who gives a command that names nobody: the default actor, or for a power that they lack the one hero who has it (#614).
let private giver (world: World) (defaultActor: CharacterId) (input: string) =
    let verb, argument = verbAndArgument input

    let isAsked (entry: Features.Usable) =
        powerBlows |> List.exists (fun (blow, power, _) -> blow = entry && power.Verb = verb)
        || (verb = powerVerb.Verb
            && entry.Aim = Features.Self
            && entry.Name.Equals(argument.Trim(), StringComparison.OrdinalIgnoreCase))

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
        let parts = parts (input.Trim())

        let isPaying (part: string) = pays (part.Substring(part.IndexOf ':' + 1))

        do!
            (parts.Length <= 1 || not (List.exists isPaying parts))
            |> Result.requireTrue "/pay is the whole party's order; give it alone"

        let! orders = parts |> List.traverseResultM (order world defaultActor)
        let actions = List.concat orders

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

/// A turn's input as actions, when it is a command: None for free text (the Interpreter reads it); Some Error when
/// the command does not fit the world or nobody can act. The actor is `defaultActor` (part B may let the quill pick).
let ofInput (world: World) (input: string) : Result<PlannedAction list, string> option =
    // The first order of a fight line may name its member as the others do (#582).
    let isAddressed =
        world.Combat.IsSome && (addressed input |> Option.exists (fst >> memberNamed world >> Result.isOk))

    if not (isCommand input || isAddressed) then
        None
    else
        let run (actor: CharacterId) =
            if world.Combat.IsSome then
                fightLine world actor input
            else
                parse world (giver world actor input) input

        match defaultActor world, world.Party with
        | Some actor, _ -> Some(run actor)
        // Nobody can act, but a rest needs nobody to act (Mechanics.settleRest picks who); the rest is refused.
        | None, first :: _ -> Some(run first)
        | None, [] -> Some(Error "there is no party")

/// The ask of a `/recruit` turn (#224), when it is one and fits.
let recruit (world: World) (input: string) : Recruit.Ask option =
    match verbAndArgument input, defaultActor world with
    | ("recruit", argument), Some actor when isCommand input ->
        recruiting world world.Characters[actor] argument |> Result.toOption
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

/// The words the Narrator read for a stored page (#408), for the questions asked after it. `world`: the world before it.
let pageSaid (world: World) (page: Page) =
    match page.Round with
    | Some _ -> roundSaid world page.Actions
    | None ->
        let words = if isCommand page.Input then said page.Actions else page.Input
        wordsFor world (Mechanics.shownActs world page) page.Actions words

// ---------- Completions ----------

/// One choice for an argument: the words to insert and, for a skill, whether the character is proficient.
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
    { Verb: string
      Usage: string
      Help: string
      Arguments: Argument list }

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
            if named |> List.filter (fst >> (=) shown) |> List.length > 1 then choice id id else choice shown id)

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
    let ways = List.map (fun exit -> choice exit.Label (Id.location exit.To))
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
        | "flee" -> [ argument "exit" None false (exits world |> List.filter (isShut >> not) |> ways) ]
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
              Arguments = arguments verb.Verb }) }

let completions (world: World) : Completions =
    { Default = defaultActor world |> Option.map Id.character
      Actors = world.Party |> List.choose world.Characters.TryFind |> List.map (forActor world) }
