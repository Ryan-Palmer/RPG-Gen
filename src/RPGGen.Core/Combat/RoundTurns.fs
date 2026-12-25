/// A round page's turns as the Resolver and the Narrator are told them (#210, docs/design/beat-dice.md). Code names
/// each turn and says what its dice allow; the Resolver writes one line for each turn named, and code joins the lines
/// into the beat, in code's order.
module RPGGen.Core.RoundTurns

/// One turn as told: its id, the turn-taker, the orders it played (as the Resolver is shown them) and its dice. `Said`:
/// code's own line for it (#400), which the Resolver then does not write.
type Told =
    { Id: TurnId
      Who: CharacterId
      Orders: PlannedAction list
      Rolls: RollResult list
      Said: string option }

/// The party's leaving as told (#397): who gets away on their feet, who is carried, and the foes that struck as they
/// went.
type Leaving =
    { Away: CharacterId list
      Carried: CharacterId list
      Strikers: CharacterId list }

/// The round as told: the initiative rolls (round 1), the turns in initiative order, and the dice after every turn
/// (opportunity attacks as the party leaves, morale saves) with the party's leaving, told as one more turn with the id
/// `endId` when there are any.
type Round =
    { Initiative: RollResult list
      Turns: Told list
      End: RollResult list
      Leaving: Leaving option }

/// The id of the dice after every turn.
let endId = TurnId "round-end"

/// Whether a turn struck a blow by its dice: an attack or a contest, a saving throw someone else rolled against the
/// turn's spell, or a harmful cast that needed no d20 (as the metric's strikers, #219).
let struck (turn: Told) =
    let rolled =
        turn.Rolls
        |> List.exists (function
            | Attacked _
            | Contested _ -> true
            | Checked(who, SavingThrow _, _, _, _) -> who <> turn.Who
            | _ -> false)

    let unrolledCast =
        turn.Orders |> List.exists (fun order -> (ActionKinds.harmfulCast order.Kind).IsSome)
        && turn.Rolls |> List.contains (Unrolled turn.Who)

    rolled || unrolledCast

/// The round of a page as told. `before`: the world as the round began (whose fallen party members' refusals are
/// hidden, `Mechanics.hideFallen`); `after`: the world after the round. A turn that only lost its turn and whose
/// combatant is dead or gone after the round is left out: there is nothing to tell of it. `orders`: the orders as the
/// Resolver is shown them (hidden ones left out).
let ofRound (before: World) (after: World) (orders: PlannedAction list) (outcome: RoundOutcome) =
    let shown rolls = Mechanics.hideFallen before [] rolls |> snd

    let initiative =
        outcome.Rolls
        |> List.takeWhile (function
            | Initiative _ -> true
            | _ -> false)

    let inTurns = outcome.Turns |> List.sumBy (snd >> List.length)

    let gone who = after.Characters.TryFind who |> Option.forall (fun character -> character.Life = Dead)

    let onlySkipped rolls =
        rolls
        |> List.forall (function
            | Skipped _ -> true
            | _ -> false)

    let turns =
        outcome.Turns
        |> List.filter (fun (who, rolls) -> not (onlySkipped rolls && gone who))
        |> List.map (fun (who, rolls) ->
            { Id = TurnId(Id.character who)
              Who = who
              Orders = orders |> List.filter (fun order -> order.Actor = who)
              Rolls = shown rolls
              Said = None })

    let rest = outcome.Rolls |> List.skip (initiative.Length + inTurns) |> shown

    let leaving =
        if outcome.Events |> List.exists _.IsPartyMoved then
            let away, carried =
                after.Party |> List.partition (fun id -> after.Characters.TryFind id |> Option.exists Sheet.canAct)

            Some
                { Away = away
                  Carried = carried
                  Strikers =
                    rest
                    |> List.choose (function
                        | Attacked(foe, _, _, _, _, _, _, _) -> Some foe
                        | _ -> None) }
        else
            None

    { Initiative = initiative
      Turns = turns
      End = rest
      Leaving = leaving }

/// The round with code's own lines (`RoundPlay.Lines`) on the turns that have one.
let withLines (lines: Map<CharacterId, string>) (round: Round) =
    { round with
        Turns =
            round.Turns
            |> List.map (fun turn ->
                { turn with
                    Said = lines.TryFind turn.Who }) }

let private allIds (round: Round) =
    (round.Turns |> List.map _.Id)
    @ (if round.End.IsEmpty && round.Leaving.IsNone then [] else [ endId ])

let private saidBy (round: Round) id = round.Turns |> List.tryFind (fun turn -> turn.Id = id) |> Option.bind _.Said

/// The turns that the Resolver writes a line for, the end included, in order: its enum. Those with code's own line are
/// left out, unless every turn has one: the answer needs a turn to name, and its line is then dropped.
let ids (round: Round) =
    match allIds round |> List.filter (saidBy round >> Option.isNone) with
    | [] -> allIds round
    | open' -> open'

/// The beat: for each turn told, in code's order, code's own line or the first that the Resolver wrote for it. A turn
/// with no line is left out; a line for a turn code did not name, or a second line for a turn, is dropped. Also the
/// count of turns with no line and of lines dropped (the page's "turnmissing" and "turnextra").
let beat (round: Round) (lines: TurnLine list) =
    let asked = ids round
    let written id = lines |> List.tryFind (fun line -> line.Turn = id) |> Option.map _.Line.Trim()

    let chosen =
        allIds round
        |> List.choose (fun id -> saidBy round id |> Option.orElseWith (fun () -> written id))
        |> List.filter (fun line -> line <> "")

    let answered = asked |> List.filter (fun id -> lines |> List.exists (fun line -> line.Turn = id))
    let missing = asked |> List.filter (written >> Option.forall ((=) ""))
    String.concat " " chosen, missing.Length, lines.Length - answered.Length
