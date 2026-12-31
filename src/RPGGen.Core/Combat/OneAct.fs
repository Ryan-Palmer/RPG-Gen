/// The one act that a hero's orders in a round are about: the blow beside a check that is only the way into it (#562,
/// docs/design/kept-blow.md), and the act beside a few words (docs/design/shout-and-strike.md).
module RPGGen.Core.OneAct

open System.Text.RegularExpressions

/// The words that can tell of a blow, "strikes" as "strike": no short ones, and no "with" or "from".
let private tellingWords (text: string) =
    Cues.words text
    |> Set.filter (fun word -> word.Length > 3 && not (Pacing.stopWords.Contains word))
    |> Set.map _.TrimEnd('s')

/// Getting ready is no blow: "prepares to strike" waits for the player's word (Ryan, 24 Dec).
let private getsReady =
    Regex(@"^(?:prepar\w*|read(?:y|ies|ying)|gets? ready|getting ready|waits?|waiting)\b", RegexOptions.IgnoreCase)

/// Where an order's words go on to a blow that has its own order: "stands up and strikes the wolf" at " and strikes". The
/// part after an "and" does when a verb opens it, not one for getting ready, and it shares a word with one of `blows`. `names`: the words of these do
/// not count.
let blowBegins (names: string list) (blows: PlannedAction list) (intent: string) =
    let apart = names |> List.map tellingWords |> Set.unionMany
    let told text = Set.difference (tellingWords text) apart
    let struck = blows |> List.map (_.Intent >> told) |> Set.unionMany

    Regex.Matches(intent, @",? and (?:then )?(?!(?:the|a|an|his|her|their|its)\b)(?=[a-z])")
    |> Seq.tryFind (fun joint ->
        let rest = intent.Substring(joint.Index + joint.Length)
        not (getsReady.IsMatch rest) && not (Set.intersect struck (told rest)).IsEmpty)
    |> Option.map _.Index

/// A check that the state does not ask for: with the body, against nothing (a prone hero stands up as part of the turn,
/// `Mechanics.standUp`), or Medicine with nobody near who is dying.
let private isNeedless (world: World) (actor: Character) (order: PlannedAction) =
    match order.Kind with
    | Check(_, (SkillCheck(Athletics | Acrobatics) | AbilityCheck(Strength | Dexterity | Constitution)), _, _, None) ->
        true
    | Check(_, SkillCheck Medicine, _, _, _) -> (Harm.dyingNear world actor).IsEmpty
    | _ -> false

/// The orders without each one that `isIdle` finds beside the later ones.
let private withoutIdle isIdle (orders: PlannedAction list) =
    orders
    |> List.indexed
    |> List.filter (fun (index, order) -> not (isIdle order (List.skip (index + 1) orders)))
    |> List.map snd

/// The orders of a round without each check that only leads into the same hero's blow, so that the blow is the act. A hero
/// who is held keeps the check, for getting free takes the action; and so does one whose foe is not here to strike.
let keepBlows (world: World) (orders: PlannedAction list) =
    let leadsIntoBlow (order: PlannedAction) (later: PlannedAction list) =
        match world.Characters.TryFind order.Actor with
        | Some actor when List.contains actor.Id world.Party && not (Sheet.held actor) && isNeedless world actor order ->
            later
            |> List.exists (fun blow ->
                match blow.Kind with
                | Attack(target, _) when blow.Actor = order.Actor && CombatOrders.standing world target ->
                    (blowBegins [ actor.Name; world.Characters[target].Name ] [ blow ] order.Intent).IsSome
                | _ -> false)
        | _ -> false

    withoutIdle leadsIntoBlow orders

/// The orders of a round that ask for a turn: without the words, or another free thing, that come before the same hero's act
/// (a shout, then a blow). They stay in the round's orders, where the storyteller reads them. Words that ask for a roll are a
/// check, and so an act. What comes after the act is refused as before.
let withoutTalk (world: World) (orders: PlannedAction list) =
    let isBesideAct (order: PlannedAction) (later: PlannedAction list) =
        order.Kind.IsNoRoll
        && later
           |> List.exists (fun act ->
               act.Actor = order.Actor
               && Leaving.takesAction act
               && match act.Kind with
                  // These are refused, and the hero would do nothing at all.
                  | Attack(target, _) -> CombatOrders.standing world target && not (List.contains target world.Party)
                  | Contest(_, target, _) -> CombatOrders.standing world target
                  | TakeRest _ -> false
                  | _ -> true)

    withoutIdle isBesideAct orders
