/// Asking someone to join the party (#224, docs/design/companions.md section 11): how willing they are, read from the
/// odds of their own answer, and the roll code sets for it.
module RPGGen.Core.Recruit

type Tier =
    | Eager
    | Persuadable
    | Unwilling

/// The answer words, each one token to Gemma (Llm.parseOdds), in the order the question offers them first.
let words = [ "READY"; "OPEN"; "BOUND" ]

let orders = [ words; List.rev words ]

/// A tier must hold this share in both orders.
let private threshold = 0.8

/// Unclear or missing odds are the middle tier: doubt never brings anyone in free, nor shuts them out.
let tier (odds: Map<string, float> option list) =
    match Odds.verdict threshold words odds with
    | Some "READY" -> Eager
    | Some "BOUND" -> Unwilling
    | _ -> Persuadable

/// The check that wins them; None when they come without one. Someone hostile is never better than unwilling.
let roll (attitude: Attitude) (tier: Tier) : (Difficulty * Advantage) option =
    match attitude, tier with
    | Hostile, _
    | _, Unwilling -> Some(Hard, Disadvantage)
    | Friendly, Eager -> None
    | Indifferent, Eager -> Some(Easy, Normal)
    | Friendly, Persuadable -> Some(Medium, Advantage)
    | Indifferent, Persuadable -> Some(Medium, Normal)

/// The roll that wins an animal over (#319, docs/design/animals.md); None when it comes without one.
let rollAnimal (attitude: Attitude) (food: bool) : (Difficulty * Advantage) option =
    match attitude, food with
    | Friendly, true -> None
    | Friendly, false -> Some(Easy, Normal)
    | Indifferent, true -> Some(Medium, Advantage)
    | Indifferent, false -> Some(Medium, Normal)
    | Hostile, true -> Some(Hard, Normal)
    | Hostile, false -> Some(Hard, Disadvantage)

/// The ways to ask a person, the first by default. An animal is won over with Animal Handling, whatever was said.
let skills = [ Persuasion; Deception; Intimidation ]

/// A member of the party asks someone to join it.
type Ask =
    {
        Who: CharacterId
        By: CharacterId
        Skill: Skill
        /// Offers it food, which only an animal minds.
        Food: bool
    }

/// The person's no still holds: their attitude is no better than it was, and the story has not turned since.
let refusalHolds (world: World) (person: Character) =
    world.Refusals.TryFind person.Id
    |> Option.exists (fun refusal ->
        person.Attitude <= refusal.Attitude && World.turnsOfStory world <= refusal.ActsEnded)

/// Why they cannot be asked now, for the players.
let problems (world: World) (person: Character) =
    [ yield! Companions.askProblems world person
      if refusalHolds world person then
          let warmer = if person.Attitude < Friendly then "they think better of the party, or " else ""

          let turn = if world.Arc.IsSome then "the story turns to its next part" else "a quest is completed"

          $"{person.Name} will not join now; that may change when {warmer}{turn}" ]

/// What comes of an ask.
type Reply =
    | Joins
    | Refuses
    /// Nobody asked them, or not plainly: they have not joined, and the page may not say so.
    | NotAsked
    /// The player was asked whether they meant it, and did not: the page plays as written, and nobody joins.
    | NotMeant

type Answer =
    {
        Who: CharacterId
        Reply: Reply
        /// An animal (#319), which says nothing either way.
        Animal: bool
    }

/// Those of `company` who may be given words to say (#379) after this ask: not the animal that was asked (#319). A stray's
/// block does not say yet that it cannot talk.
let mayReply (answer: Answer option) (company: Character list) =
    let animal = answer |> Option.filter _.Animal |> Option.map _.Who
    company |> List.filter (fun person -> Some person.Id <> animal)

/// The no, as the event that keeps it.
let refused (world: World) (person: Character) =
    JoinRefused(
        person.Id,
        { Attitude = person.Attitude
          ActsEnded = World.turnsOfStory world }
    )

let private name (world: World) (who: CharacterId) =
    world.Characters.TryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)

let intent (world: World) (ask: Ask) = $"{name world ask.By} asks {name world ask.Who} to join the party"

/// Why an ask needs no roll.
let private gladly = "they come gladly"

let private never = "they will not hear of it"

/// No roll for someone who comes gladly.
let private rolled (ask: Ask) (skill: Skill) (needed: (Difficulty * Advantage) option) =
    match needed with
    | None -> NoRoll gladly
    | Some(difficulty, advantage) ->
        Check(
            "asked to join the party",
            SkillCheck skill,
            difficulty,
            advantage,
            // A person keeps no DC (Obstacles.keepsDc), so no earlier check's stands here.
            Some(ObstacleId(Id.character ask.Who))
        )

/// The ask as the page plays it: the check for their tier, or no roll for someone who comes gladly (a friend who is eager)
/// or never would (the owner of a front, `tier` None).
let action (world: World) (ask: Ask) (tier: Tier option) : PlannedAction =
    let skill = if List.contains ask.Skill skills then ask.Skill else skills.Head

    { Actor = ask.By
      Intent = intent world ask
      Kind =
        match tier with
        | None -> NoRoll never
        | Some tier -> roll world.Characters[ask.Who].Attitude tier |> rolled ask skill }

/// The same for an animal, known by its block or not.
let winning (world: World) (ask: Ask) : PlannedAction =
    let food = if ask.Food then " with food" else ""

    { Actor = ask.By
      Intent = $"{name world ask.By} tries to win {name world ask.Who} over{food}, to join the party"
      Kind = rollAnimal world.Characters[ask.Who].Attitude ask.Food |> rolled ask AnimalHandling }

/// What came of the action, from its own rolls.
let reply (action: PlannedAction) (rolls: RollResult list) =
    match action.Kind with
    // The asker could not act by then: nobody was asked.
    | _ when rolls |> List.exists _.IsRefused -> NotAsked
    | NoRoll reason when reason = gladly -> Joins
    | Check _ when
        rolls
        |> List.exists (function
            | Checked(actor, _, _, _, passed) -> passed && actor = action.Actor
            | _ -> false)
        ->
        Joins
    | _ -> Refuses

// ---------- A typed ask ----------

/// Do the player's words ask someone to become one of the party? CLAIM: they say it is so, or give the person's answer.
let invitedWords = [ "YES"; "NO"; "CLAIM" ]

let invitedOrders = [ invitedWords; List.rev invitedWords ]

/// Words that an ask to join may hold.
let private joining =
    System.Text.RegularExpressions.Regex(
        @"\b(join\w*|come|comes|coming|along|beside|with (us|me|them|him|her|the party|our)|(one|member|part|place|third|fourth|fifth) (of|in|among) (us|the party|our|them)|compan\w*|party|follow\w*|travel|travels|accompan\w*|recruit\w*|hire\w*|together|ours?|band|crew|team|partner\w*|from now on|sign on|throw in|for us|guide|fight|chance)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
        ||| System.Text.RegularExpressions.RegexOptions.CultureInvariant
    )

let private isThere =
    System.Text.RegularExpressions.Regex(
        @"\b(is|are) there (a|an|any|some)\b[^.!?]*\?",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
        ||| System.Text.RegularExpressions.RegexOptions.CultureInvariant
    )

/// Do the words ask what is to be had here ("is there a bed for the night?", "is there any trouble that you'd pay us to put right?"), and
/// hold no word of joining? Then they invite nobody, whatever the question's odds say (docs/design/companions.md).
let asksWhatIsThere (input: string) = isThere.IsMatch input && not (joining.IsMatch input)

type Invited =
    | Asks
    | AsksNot
    /// A claim, a likely ask that is not a clear one, or no answer.
    | Doubt

/// A NO at least this likely, beside a YES and a CLAIM together, is a no (#559): the line plays as any other. In the
/// labelled sets no claim and no ask reaches it: YES leads in an ask in doubt, and a claim's NO is almost nothing.
let private likelyNo = 0.5

/// The first order settles it, but for a clear YES, which the second must repeat (`again`).
let again (first: Map<string, float> option) = Odds.verdict threshold invitedWords [ first ] = Some "YES"

let invited (odds: Map<string, float> option list) =
    match Odds.verdict threshold invitedWords odds with
    | Some "YES" when odds.Length = invitedOrders.Length -> Asks
    | _ when Odds.allAtLeast likelyNo invitedWords "NO" odds -> AsksNot
    | _ -> Doubt

/// Someone the question can be about: here, seen, outside the party, able to act, and able to talk or an animal.
let mayBeMeant (world: World) (person: Character) =
    not (List.contains person.Id world.Party)
    && List.contains person (PlayersView.present world)
    && Sheet.canAct person
    && (Asked.canTalk person || World.isAnimal person)

/// Does the text name them? An animal's name is a plain word ("the wolf"), a person's is written as a name.
let isNamed (text: string) (person: Character) =
    if World.isAnimal person then
        Cues.namesSomeone person.Name (Id.character person.Id) text
    else
        PlayersView.named person.Name text

/// The animal here that the words name, unless the party strikes at it on this page (`actions`): an ask of one may be read
/// as no check at all, and it is no answer to a question. `world`: the players' view.
let namedAnimal (world: World) (input: string) (actions: PlannedAction list) =
    let struck = actions |> List.choose (_.Kind >> Targets.aimedAt)

    PlayersView.present world
    |> List.tryFind (fun person ->
        World.isAnimal person
        && mayBeMeant world person
        && isNamed input person
        && not (List.contains person.Id struck))

/// Whom the party's first social check may be meant for, the likeliest first, and that check: the one it is aimed at. When
/// it names nobody, words are for those who talk and Animal Handling is for animals: the one of them the player's words
/// name, or the only one here. An animal the words name may be spoken to as well ("Come with us, wolf") or only be
/// mentioned ("away from the wolf"): it comes second, for the question to tell.
let swayed (world: World) (input: string) (actions: PlannedAction list) : (Character * PlannedAction) list =
    let people = PlayersView.present world |> List.filter (mayBeMeant world)

    let unnamed (skill: Skill) =
        let likely, others =
            people |> List.partition (fun person -> World.isAnimal person = (skill = AnimalHandling))

        let named group = group |> List.filter (isNamed input) |> List.tryExactlyOne

        let first =
            named likely
            |> Option.orElse (List.tryExactlyOne likely)
            |> Option.orElse (named others)
            |> Option.orElse (if likely.IsEmpty then List.tryExactlyOne others else None)

        Option.toList first @ Option.toList (namedAnimal world input actions) |> List.distinctBy _.Id

    actions
    |> List.tryPick (fun action ->
        match action.Kind with
        | Check(_,
                SkillCheck(Persuasion | Deception | Intimidation | Performance | AnimalHandling as skill),
                _,
                _,
                against) when List.contains action.Actor world.Party ->
            match against with
            | Some(ObstacleId id) -> people |> List.filter (fun person -> person.Id = CharacterId id)
            | None -> unnamed skill
            |> function
                | [] -> None
                | meant -> Some(meant |> List.map (fun person -> person, action))
        | _ -> None)
    |> Option.defaultValue []

/// Who asks, and how: the member who rolls to sway them, with that skill when it is one of the ways to ask; else the
/// first member who acts on the page, or the first who can. An animal asks nobody.
let typedAsk
    (world: World)
    (person: Character)
    (check: PlannedAction option)
    (actions: PlannedAction list)
    : Ask option =
    let able who = World.heroes world |> List.exists (fun hero -> hero.Id = who && Sheet.canAct hero)

    let skill =
        match check with
        | Some { Kind = Check(_, SkillCheck skill, _, _, _) } when List.contains skill skills -> skill
        | _ -> skills.Head

    [ yield! check |> Option.map _.Actor |> Option.toList
      yield! actions |> List.map _.Actor
      yield! world.Party ]
    |> List.tryFind able
    |> Option.map (fun by ->
        { Who = person.Id
          By = by
          Skill = skill
          Food = false })

/// The page's actions with the ask in the place of the check it was read from, or of the asker's only act when that
/// needs no roll; else after them.
let placed (asked: PlannedAction) (check: PlannedAction option) (actions: PlannedAction list) =
    let own = actions |> List.filter (fun action -> action.Actor = asked.Actor)

    let replaced =
        match check, own with
        | Some check, _ -> Some check
        | None, [ { Kind = NoRoll _ } as only ] -> Some only
        | _ -> None

    match replaced with
    | Some replaced -> actions |> List.map (fun action -> if action = replaced then asked else action)
    | None -> actions @ [ asked ]
