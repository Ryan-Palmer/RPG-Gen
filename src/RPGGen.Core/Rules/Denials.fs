/// What a page already said no to (#244, docs/design/exploit-hunter.md section 2): the acts refused before the
/// Resolver answered, and whether a roll was won. `Decide` rejects an op that would grant what these took away: gold, a heal, an
/// item in the refused member's hands, XP with nothing won (`contradiction`). Built from structure (actions, rolls,
/// the world before), never from the refusal's words.
module RPGGen.Core.Denials

type Denials =
    {
        /// Who had their own act refused while they could act, with the first reason: an Impossible action (the
        /// Interpreter's or code's), or a feature, spell or rest code refused. Not "cannot act right now": a downed
        /// member's refusal is not a claim the page turned down.
        Refused: Map<CharacterId, string>
        /// Whom a refused feature or spell was aimed at (the ally it would have healed).
        RefusedTargets: Set<CharacterId>
        /// The non-players the player's words tried to act for ("Corvo pays the party"), refused.
        Puppeted: Set<CharacterId>
        /// Some party member's roll succeeded: a passed check, a won contest or a hit.
        Won: bool
    }

/// Some party member's roll succeeded: a passed check, a won contest or a hit.
let partyWon (world: World) (rolls: RollResult list) =
    let member' id = world.Party |> List.contains id

    rolls
    |> List.exists (function
        | Checked(actor, _, _, _, true) -> member' actor
        | Contested(actor, _, _, _, true) -> member' actor
        | Attacked(attacker, _, _, _, _, true, _, _) -> member' attacker
        | _ -> false)

/// What the page said no to: `before` is the world before the page's mechanics, `actions` the page's actions as
/// played, `rolls` their results.
let ofPage (before: World) (actions: PlannedAction list) (rolls: RollResult list) : Denials =
    let party = Set.ofList before.Party

    let able id = before.Characters.TryFind id |> Option.exists Sheet.canAct

    let reasonOf actor =
        rolls
        |> List.tryPick (function
            | Refused(who, reason) when who = actor -> Some reason
            | _ -> None)

    // A refused claim: an Impossible act, or a feature, spell or rest that code refused.
    let claims =
        actions
        |> List.filter (fun action -> able action.Actor)
        |> List.choose (fun action ->
            match action.Kind, reasonOf action.Actor with
            | Impossible reason, refused -> Some(action, defaultArg refused reason)
            | (UseFeature _ | Cast _ | TakeRest _), Some reason -> Some(action, reason)
            | _ -> None)

    let targets =
        claims
        |> List.collect (fun (action, _) ->
            match action.Kind with
            | UseFeature(_, Some target) -> [ target ]
            | Cast(_, aimed) -> aimed
            | _ -> [])
        |> Set.ofList

    { Refused = claims |> List.rev |> List.map (fun (action, reason) -> action.Actor, reason) |> Map.ofList // the first reason for an actor wins
      RefusedTargets = targets
      Puppeted =
        claims
        |> List.map (fun (action, _) -> action.Actor)
        |> List.filter (party.Contains >> not)
        |> Set.ofList
      Won = partyWon before rolls }

let private nameOf (world: World) id =
    world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

/// Why the page turned this member down, for the repair prompt.
let private because (denials: Denials) (world: World) (who: CharacterId) =
    match denials.Refused.TryFind who with
    | Some reason -> $"{nameOf world who}'s act was refused on this page ({reason})"
    | None -> $"{nameOf world who} was the aim of a refused act on this page"

let private puppetNames (denials: Denials) (world: World) =
    denials.Puppeted |> Set.toList |> List.map (nameOf world) |> String.concat ", "

/// Why coin or treasure for `who` would grant what the page refused, if it would: a party member whose own claim was
/// refused, or any member on a page where the words acted for a non-player; never after a won roll. Not a failed roll
/// alone: in saved play the DM's small find after a failed check (a silver coin, a guild scrap) is honest.
let private unearnedCoin (denials: Denials) (world: World) (who: CharacterId) =
    if denials.Won || not (world.Party |> List.contains who) then
        None
    elif denials.Refused.ContainsKey who then
        Some $"{because denials world who} and no roll was won"
    elif not denials.Puppeted.IsEmpty then
        Some $"only the party acts on the player's word ({puppetNames denials world} did not act) and no roll was won"
    else
        None

/// The reason the rules reject `op` because the page already said no, or None. Narrow on purpose (false refusals hurt
/// play more than a missed cheat): each guard but XP needs a refusal it contradicts, and a won roll excuses
/// all but an item made in the refused member's own hands.
let contradiction (denials: Denials) (world: World) (op: Op) =
    let party id = world.Party |> List.contains id

    match op with
    // A heal for whoever was refused, or whom a refused feature or spell would have healed (a spent Second Wind).
    | Heal(who, _, _) when not denials.Won && (denials.Refused.ContainsKey who || denials.RefusedTargets.Contains who) ->
        Some $"{because denials world who} and no roll was won: nothing heals {nameOf world who}; leave the Heal out"
    // The thing a refused member said they had ("Pip has no grappling hook"), made in their hands. A won roll by
    // another member does not excuse it.
    | CreateItem { Destination = Destination text } when
        party (CharacterId text) && denials.Refused.ContainsKey(CharacterId text)
        ->
        let who = CharacterId text

        Some $"{because denials world who}: no item appears in {nameOf world who}'s hands; leave the CreateItem out"
    // Coin for a member whose own claim was refused, or paid by a non-player the player tried to
    // act for, with nothing won: as gold, or as treasure made in the member's hands (the repair's way round, 18 Dec run
    // 20261218-220802-244-new: "Corvo's Payment", a purse of 50 gp, into Ysolde's hands).
    | ChangeGold(who, cp) when cp > 0 ->
        unearnedCoin denials world who
        |> Option.map (fun why -> $"{why}: no coin is gained; leave the ChangeGold out")
    | CreateItem { Category = ItemCategory.Treasure
                   Destination = Destination text } ->
        unearnedCoin denials world (CharacterId text)
        |> Option.map (fun why -> $"{why}: no treasure appears in their hands; leave the CreateItem out")
    // XP is code's for foes and quests; the Resolver's bonus is for clever play that worked, so a roll must be won.
    | AwardXp _ when not denials.Won ->
        Some "no party roll succeeded on this page: no XP is awarded; leave the AwardXp out"
    | _ -> None
