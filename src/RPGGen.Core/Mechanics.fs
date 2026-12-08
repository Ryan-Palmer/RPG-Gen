/// The mechanics step of a turn: code rolls for each planned action. Attack damage and rests become events
/// here (their single path); everything else the roll implies is left to the Resolver, which sees the results.
module RPGGen.Core.Mechanics

open FsToolkit.ErrorHandling

type Outcome =
    { World: World // after this step's events
      Rolls: RollResult list
      Events: Event list
      Attacked: Set<CharacterId>
      Rested: bool }

let private refuse (o: Outcome) actor reason =
    { o with Rolls = o.Rolls @ [ Refused(actor, reason) ] }

let private commit (o: Outcome) roll events =
    { o with
        World = Evolve.fold o.World events
        Rolls = o.Rolls @ [ roll ]
        Events = o.Events @ events }

/// Does the text name this character (any word of their name of 3+ letters, or their id)?
let private names (c: Character) (text: string) =
    let t = text.ToLowerInvariant()

    t.Contains(Id.character c.Id)
    || c.Name.ToLowerInvariant().Split(' ', System.StringSplitOptions.RemoveEmptyEntries)
       |> Array.exists (fun w -> w.Length >= 3 && t.Contains w)

let private step (rng: Rng) (o: Outcome) (a: PlannedAction) =
    let w = o.World

    match w.Characters.TryFind a.Actor with
    | None -> refuse o a.Actor $"no character '{Id.character a.Actor}'"
    | Some actor when not (Sheet.canAct actor) -> refuse o a.Actor $"{actor.Name} cannot act right now"
    | Some actor ->
        match a.Kind with
        | NoRoll _ -> commit o (Unrolled actor.Id) []
        | Impossible reason -> refuse o actor.Id reason
        | Check(_, kind, difficulty, adv) -> commit o (Checks.check rng actor kind difficulty adv) []
        | Contest(kind, opponentId, opposing) ->
            match w.Characters.TryFind opponentId with
            | Some opp when opp.Location = actor.Location && opp.Life = Alive ->
                commit o (Checks.contest rng actor kind opp opposing) []
            | _ -> refuse o actor.Id "the opponent is not here"
        | Attack(targetId, weapon) ->
            match w.Characters.TryFind targetId with
            | None -> refuse o actor.Id "no such target"
            | Some target when target.Location <> actor.Location -> refuse o actor.Id $"{target.Name} is not here"
            | Some target when target.Life = Dead -> refuse o actor.Id $"{target.Name} is already dead"
            // The id enum forces some id even when the player names a foe that does not exist yet; it then lands
            // on a companion. The party never fights itself.
            | Some target when actor.Kind = PlayerCharacter && target.Kind = PlayerCharacter ->
                refuse o actor.Id $"{actor.Name} will not attack {target.Name}, a companion"
            // Same cause, other victim: "attack the wolf" with no wolf present lands on whoever is here. Attacking
            // someone who is not hostile must name them.
            | Some target when target.Attitude <> Hostile && not (names target a.Intent) ->
                refuse o actor.Id $"there is no such foe here ({target.Name} is not hostile)"
            | Some target ->
                // A weapon, or any other held object as an improvised weapon (SRD); none means unarmed.
                let weaponHeld =
                    result {
                        match weapon with
                        | None -> return ()
                        | Some weaponId ->
                            let! held = w.Items.TryFind weaponId |> Result.requireSome "no such weapon"
                            do! held.Holder = HeldBy actor.Id |> Result.requireTrue $"{actor.Name} is not holding {held.Name}"
                    }

                match weaponHeld with
                | Error reason -> refuse o actor.Id reason
                | Ok() ->
                    let roll, dtype = Checks.attack rng w actor target weapon

                    let events =
                        match roll with
                        | Attacked(_, _, name, _, _, true, _, amount) ->
                            [ yield! Decide.damage target amount dtype $"{actor.Name}'s {name}"
                              if target.Kind = NonPlayer && target.Attitude <> Hostile then
                                  AttitudeChanged(target.Id, Hostile) ]
                        | _ ->
                            if target.Kind = NonPlayer && target.Attitude <> Hostile then
                                [ AttitudeChanged(target.Id, Hostile) ]
                            else
                                []

                    { commit o roll events with Attacked = o.Attacked.Add target.Id }
        | TakeRest kind ->
            // One rest per page covers the whole party, however many members asked for it.
            let events = if o.Rested then [] else Decide.rest rng w kind
            { commit o (Unrolled actor.Id) events with Rested = true }

/// A very easy task (DC 5) succeeds without a roll (docs/rules-cuts.md, 8 Dec). The Interpreter chooses VeryEasy
/// only for acts that need no roll: in six main-set runs, the confirmation runs and five story runs every one was
/// lighting a torch or lantern, the straps of one's own armour, and the like. Saving throws keep their roll: a save
/// resists something that happens to the character, which is not a trivial act.
let settleTrivial (action: PlannedAction) =
    match action.Kind with
    | AbilityOrSkillCheck(reason, _, VeryEasy) -> { action with Kind = NoRoll $"very easy, no roll needed ({reason})" }
    | _ -> action

/// Keep only the actions of characters the player's text names, unless it speaks for the group ("we", "they",
/// "everyone"...). The Interpreter adds unasked actions for the other party member, nearly always a Perception
/// roll ("Bram watches the treeline"): 3 to 9 per 288-page story run on 8 Dec, and never one the player asked
/// for. If the text names nobody (a bare pronoun), everything is kept.
let dropUnasked (w: World) (input: string) (actions: PlannedAction list) =
    let group =
        System.Text.RegularExpressions.Regex.IsMatch(
            input,
            @"\b(we|us|our|they|them|everyone|everybody|all|together|party|both|others|rest)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase
        )

    // Only party members count: a text that names just an NPC ("Ask the guard...") names no actor.
    let namedParty =
        w.Party
        |> List.filter (fun id -> w.Characters.TryFind id |> Option.exists (fun c -> names c input))
        |> Set.ofList

    if group || namedParty.IsEmpty then
        actions
    else
        // Drop only unnamed party members; anyone else is left for the party-only rule to refuse.
        actions
        |> List.filter (fun a -> not (List.contains a.Actor w.Party) || namedParty.Contains a.Actor)

/// The roll check (8 Dec; DECISIONS): a separate call asks whether an Easy check needs a roll at all, and code
/// drops the roll only when the model is sure in both option orders. These are the checks it may ask about:
/// Easy skill or ability checks. Not saves (something happening to the character), not Stealth (whether anyone is
/// watching depends on the scene, which the call does not see), not Medium or harder (the model judged it hard).
let rollCheckCandidate (action: PlannedAction) =
    match action.Kind with
    | AbilityOrSkillCheck(_, SkillCheck Stealth, _) -> false
    | AbilityOrSkillCheck(_, _, Easy) -> true
    | _ -> false

/// The threshold for dropping a roll: p(no roll) in both orders. Chosen on the spike (spikes/phase1/roll_odds.py):
/// at 0.7 no check on a roll item was demoted (highest 0.53), and story checks above it were ordinary acts.
let rollCheckThreshold = 0.7

/// The odds are not normalised by the caller; the two answers must hold most of the mass to count.
let private minMass = 0.5

/// Some NoRoll action when both orders say no roll with p >= threshold; None (keep the roll) otherwise, including
/// whenever an order's odds are missing.
let settleByOdds (a: PlannedAction) (odds: (float * float) option list) =
    let pNo =
        odds
        |> List.map (
            Option.bind (fun (pRoll, pNo) ->
                let mass = pRoll + pNo
                if mass < minMass then None else Some(pNo / mass))
        )

    // Every order must have odds; Some only then.
    match a.Kind, List.sequenceOptionM pNo with
    | Check(reason, _, _, _), Some(_ :: _ as noRoll) when noRoll |> List.forall (fun p -> p >= rollCheckThreshold) ->
        Some { a with Kind = NoRoll $"ordinary, no roll needed (p {List.min noRoll:F2}; {reason})" }
    | _ -> None

/// The rest check (8 Dec; DECISIONS): the Interpreter often reads "we make camp for the night" as a search only,
/// or as a short rest. A side question (LONG, SHORT or NO, odds in three option orders) runs when the player's
/// words could mean a rest. Spike: spikes/phase1/rest_odds.py, 30/30 on lines its rule's author never saw.
let mayRest (input: string) =
    System.Text.RegularExpressions.Regex.IsMatch(
        input,
        @"\b(rest|rests|resting|sleep|sleeps|sleeping|slept|camp|camping|night|overnight|dawn|morning|sunrise|breath|breather|bed|beds)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
    )

let restThreshold = 0.8

/// The verdict from the odds of LONG, SHORT and NO in each order: a kind only when every order gives it at least
/// the threshold (normalised over the three answers, which must hold at least half the mass). None otherwise,
/// including on any missing odds.
let restVerdict (odds: Map<string, float> option list) =
    let norm (m: Map<string, float>) =
        let get k = m.TryFind k |> Option.defaultValue 0.0
        let mass = get "LONG" + get "SHORT" + get "NO"
        if mass < 0.5 then None else Some(fun k -> get k / mass)

    option {
        // Every order must have odds, and there must be at least one order.
        let! orders = odds |> List.map (Option.bind norm) |> List.sequenceOptionM |> Option.filter (List.isEmpty >> not)

        return!
            [ "LONG", LongRest; "SHORT", ShortRest ]
            |> List.tryPick (fun (answer, kind) ->
                if orders |> List.forall (fun probability -> probability answer >= restThreshold) then Some kind else None)
    }

/// Apply the verdict. A rest the Interpreter gave takes the verdict's kind (every rest on the page, since only the
/// first is applied); with no rest at all, one is added for the first party member able to act. Never removes a
/// rest. Returns the actions and whether a rest was added.
let settleRest (w: World) (verdict: RestKind option) (actions: PlannedAction list) =
    match verdict with
    | None -> actions, false
    | Some kind ->
        if actions |> List.exists (fun a -> a.Kind.IsTakeRest) then
            actions
            |> List.map (fun a -> if a.Kind.IsTakeRest then { a with Kind = TakeRest kind } else a),
            false
        else
            let able (id: CharacterId) =
                w.Characters.TryFind id |> Option.exists (fun c -> c.Life = Alive)

            let actor =
                actions
                |> List.map _.Actor
                |> List.filter (fun id -> List.contains id w.Party && able id)
                |> List.tryHead
                |> Option.orElse (w.Party |> List.tryFind able)

            match actor with
            | None -> actions, false
            | Some who ->
                let intent =
                    match kind with
                    | LongRest -> "The party settles down and sleeps through the night."
                    | ShortRest -> "The party rests for about an hour."

                actions @ [ { Actor = who; Intent = intent; Kind = TakeRest kind } ], true

/// On a page with a rest, the rest already advanced the clock (Decide.rest), but the Resolver asks for the time
/// again on every rest page (29 of 29 in three story runs, 8 Dec; a prompt line did not change it). Splits its
/// ops into those to apply and the AdvanceTime ops to drop, each with the reason, for the page's Rejected list.
let restTime (rested: bool) (ops: Op list) =
    if not rested then
        ops, []
    else
        let drop, keep = ops |> List.partition _.IsAdvanceTime

        keep,
        drop
        |> List.map (fun op ->
            { Op = op
              Errors = [ "the rest already advanced the clock" ] })

/// Roll every planned action in order, each against the world the previous ones left.
let run (rng: Rng) (w: World) (actions: PlannedAction list) =
    actions
    |> List.fold
        (step rng)
        { World = w
          Rolls = []
          Events = []
          Attacked = Set.empty
          Rested = false }
