/// The person asked answers one closed question (#263, docs/design/npc-question.md): when the party asks someone here
/// for something they hold, a deed or a reward, and no dice are aimed at them, that person says YES or NO from their own
/// view. Who may be asked, what the reader's words mean, the verdict and what it binds are here; the calls and their
/// words are the Engine's.
module RPGGen.Core.Asked

open System.Text.RegularExpressions

/// How the player's words put it (the reader's field).
[<RequireQualifiedAccess>]
type Way =
    /// The party asks, offers or bargains: the answer is the person's to give.
    | Asked
    /// The words themselves say what the person does, gives, agrees to, or agreed to earlier.
    | Told
    | Neither

/// What the party wants of the person (the reader's field).
[<RequireQualifiedAccess>]
type Want =
    | Thing
    | Deed
    | Reward
    /// Only what they charge, or want in return.
    | Price
    | Owed
    | Nothing

/// What the person is asked about.
type Favour =
    | Thing of ItemId
    | Deed
    | Reward
    /// What they charge (#287): never put to them. The party would be the one to pay, so they promise it nothing (`priced`).
    | Price

/// One question to put to `Person`. `Open`: the party asked and left the answer to them (`Way.Asked`), so a yes counts;
/// false when the player's words told the answer, and then only a no does. `Named`: false when the words never name the
/// thing: it may be only the nearest one on the list (twine asked for, a rope read), so the answer holds the page to it
/// but the Resolver is not told of it (#295).
type Ask =
    { Person: CharacterId
      Favour: Favour
      Open: bool
      Named: bool }

type Answer = { Ask: Ask; Yes: bool }

/// Stat blocks of creatures that do not talk (SRD beasts and mindless undead): nobody asks them anything.
let private speechless = set [ "wolf"; "brown-bear"; "giant-rat"; "zombie"; "skeleton" ]

/// Whom a party member's action aims dice, a feature or a spell at.
let private aimedAt (kind: ActionKind) =
    match kind with
    | Check(_, _, _, _, Some(ObstacleId id)) -> [ CharacterId id ]
    | Contest(_, opponent, _) -> [ opponent ]
    | Attack(target, _) -> [ target ]
    | UseFeature(_, target) -> Option.toList target
    | Cast(_, targets) -> targets
    | _ -> []

/// A roll to sway somebody that names nobody: any person here may be the one the dice settle.
let private swaysUnnamed (kind: ActionKind) =
    match kind with
    | Check(_, SkillCheck(Persuasion | Deception | Intimidation | Performance), _, _, None) -> true
    | _ -> false

/// The people the reader may pick (section 2): here, seen, outside the party, able to act and talk, and with nothing
/// aimed at them that the dice or the rules settle. When the player's words acted for someone (`SideQuestions.partyOnly`
/// refused it), only them.
let offered (world: World) (actions: PlannedAction list) =
    let party, others = actions |> List.partition (fun action -> List.contains action.Actor world.Party)

    let aimed = party |> List.collect (fun action -> aimedAt action.Kind)
    let puppets = others |> List.map _.Actor

    if party |> List.exists (fun action -> swaysUnnamed action.Kind) then
        []
    else
        PlayersView.present world
        |> List.filter (fun person ->
            not (List.contains person.Id world.Party)
            && Sheet.canAct person
            && not (person.StatBlock |> Option.exists speechless.Contains)
            && not (List.contains person.Id aimed)
            && (puppets.IsEmpty || List.contains person.Id puppets))

/// Everything `person` holds, as they know it themselves.
let carried (world: World) (person: CharacterId) =
    World.itemsHeldBy person world |> List.filter (fun item -> not (item.Tags.Contains "destroyed"))

/// The things `person` holds that can be asked for: not what is tagged hidden, so "whatever she is hiding"
/// never names it.
let holdings (world: World) (person: CharacterId) =
    carried world person |> List.filter (fun item -> not (item.Tags.Contains "hidden"))

/// Whose it is, in a thing's name: "Fenn's Quarterstaff" is named by "quarterstaff", never by "Fenn".
let private owner = Regex(@"\b\w+['’]s\b", RegexOptions.CultureInvariant)

/// Do the player's words name this thing?
let private names (input: string) (item: Item) =
    Cues.namesSomeone (owner.Replace(item.Name, " ")) (Id.item item.Id) input

/// Do the words say what the thing is: the "pelt" of a Wolf Pelt, the "map" of a Map of the Hills? Its other words may be about
/// something else (what would he pay to have the wolf gone).
let private saysWhat (input: string) (item: Item) =
    let noun =
        item.Name.Split(" of ").[0].Split(' ', System.StringSplitOptions.RemoveEmptyEntries)
        |> Array.tryLast

    noun |> Option.exists (fun noun -> Cues.namesSomeone noun (Id.item item.Id) input)

/// The question the reader's answer calls for, if any. Nothing is asked for nobody, a plain question, a promise to
/// collect (the Resolver pays it, section 5) or a thing the person does not hold in Core. Nor for a reward, or the thing
/// promised, from someone who still owes the party (`owed`, `Promises.opened`): that is the debt, and Core lets nobody
/// promise again before they pay (#295). Nor for a reward when the words say a thing a member holds: the party is
/// selling it, not asking for a job (#294).
let ofReading
    (world: World)
    (owed: Promise list)
    (input: string)
    (person: CharacterId)
    (way: Way)
    (want: Want)
    (thing: ItemId option)
    =
    let debts = owed |> List.filter (fun promise -> promise.From = person)

    let selling () =
        world.Party
        |> List.collect (fun memberId -> World.itemsHeldBy memberId world)
        |> List.exists (saysWhat input)

    let favour =
        match want with
        | Want.Thing ->
            holdings world person
            |> List.tryFind (fun held -> Some held.Id = thing)
            |> Option.filter (fun held -> debts |> List.forall (fun promise -> promise.Item <> Some held.Id))
            |> Option.map (fun held -> Thing held.Id, names input held)
        | Want.Deed -> Some(Deed, true)
        | Want.Reward -> if debts.IsEmpty && not (selling ()) then Some(Reward, true) else None
        | Want.Price
        | Want.Owed
        | Want.Nothing -> None

    match way, favour with
    | Way.Neither, _
    | _, None -> None
    | _, Some(favour, named) ->
        Some
            { Person = person
              Favour = favour
              Open = (way = Way.Asked)
              Named = named }

/// The party only asks what this person charges (#287): the page is held to no promise from them, and the Resolver is told
/// nothing. The Resolver writes a price as a reward they owe, with or without the reader.
let priced (person: CharacterId) =
    { Ask =
        { Person = person
          Favour = Price
          Open = true
          Named = true }
      Yes = false }

/// The answer words, in the order the question offers them first.
let words = [ "YES"; "NO" ]

/// The share an answer must hold in every order. Fixed before any run (the marks), as every refusal's is.
let threshold = 0.8

/// What the person said: Some true for YES, None when neither word is clear in both orders.
let verdict (odds: Map<string, float> option list) = Odds.verdict threshold words odds |> Option.map ((=) "YES")

/// The answer the page is held to, or None when nothing was clear, or when the player's words told a yes (`Ask.Open`
/// false): then the page plays as if nobody was asked.
let answer (ask: Ask) (said: bool option) =
    said
    |> Option.filter (fun yes -> ask.Open || not yes)
    |> Option.map (fun yes -> { Ask = ask; Yes = yes })

/// Why a deed the person agreed to plays with no roll.
let private agreed = "they agreed to it"

/// An act `settle` made the person's own.
let isSettled (action: PlannedAction) =
    match action.Kind with
    | NoRoll reason -> reason = agreed
    | _ -> false

/// The page's actions after the answer: a deed the player's words wrote for a person who agreed to do it is that
/// person's own, not a refusal (#249). Only a deed: a yes to a thing or a reward is no licence for what else the words
/// have them do ("Tam gives her a ruby and 50 gp"), and `grants` lets through what was asked. The person still counts
/// as one the words acted for (`Denials.Puppeted`), so the deed brings no coin, treasure or promise with it.
let settle (answer: Answer option) (actions: PlannedAction list) =
    match answer with
    | Some { Ask = { Favour = Deed } as ask
             Yes = true } ->
        actions
        |> List.map (fun action ->
            if action.Actor = ask.Person && action.Kind.IsImpossible then
                { action with Kind = NoRoll agreed }
            else
                action)
    | _ -> actions

/// The person agreed to exactly what this op gives: the thing asked for handed over or promised, or a reward promised.
/// The legality question does not judge it again.
let grants (answer: Answer option) (op: Op) =
    match answer with
    | Some { Ask = ask; Yes = true } ->
        match op, ask.Favour with
        | TransferItem(item, _), Thing thing -> item = thing
        | PromiseReward(who, _, item, _), Thing thing -> who = ask.Person && item = Some thing
        | PromiseReward(who, _, _, _), Reward -> who = ask.Person
        | _ -> false
    | _ -> false

/// The answer as the legality question reads it, when the rules rejected these ops of the page's answer: none when what
/// the party gives for it was rejected (coin a member does not have, goods handed to the person), since the person
/// agreed for a fair price and nobody paid it.
let paidFor (world: World) (rejected: Op list) (answer: Answer option) =
    answer
    |> Option.filter (fun answer ->
        rejected
        |> List.exists (fun op ->
            match op with
            | ChangeGold(who, cp) -> cp < 0 && List.contains who world.Party
            | TransferItem(_, Destination target) -> target = Id.character answer.Ask.Person
            | _ -> false)
        |> not)
