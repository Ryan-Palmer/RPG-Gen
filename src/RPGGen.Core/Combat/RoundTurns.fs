/// A round page's turns as the Resolver and the Narrator are told them (#210, docs/design/beat-dice.md). Code names
/// each turn and says what its dice allow; the Resolver writes one line for each turn named, and code joins the lines
/// into the beat, in code's order.
module RPGGen.Core.RoundTurns

open System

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
        if outcome.Events |> List.exists (fun event -> event.IsPartyMoved || event = FightEnded FightEnd.Fled) then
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

/// The turns left for the Resolver to tell, the end included, in order.
let private open' (round: Round) = allIds round |> List.filter (saidBy round >> Option.isNone)

/// The Resolver's enum: the turns left to it. With none left the answer still needs a turn to name: the round's end,
/// whose line is then dropped.
let ids (round: Round) =
    match open' round with
    | [] -> [ endId ]
    | left -> left

/// What was wrong with the Resolver's lines (a round page's counts): the turns it left without a line of their own, its
/// lines that were not used, and how many of those told another turn again.
type Gaps =
    { Missing: int
      Dropped: int
      Doubled: int }

    static member None =
        { Missing = 0
          Dropped = 0
          Doubled = 0 }

/// Whether a line names this turn's taker.
let private namesTaker (nameOf: CharacterId -> string) (line: string) (turn: Told) =
    Cues.namesSomeone (nameOf turn.Who) (Id.character turn.Who) line

/// Whether a line written for `id` tells another turn (#400): it holds code's own line, or it opens with a hero whose
/// turn code told and does not name the one whose turn it is.
let private tellsAnother (nameOf: CharacterId -> string) (round: Round) id (line: string) =
    let others = round.Turns |> List.filter (fun turn -> turn.Id <> id)

    let opens (turn: Told) =
        let first = (nameOf turn.Who).Split(' ')[0]

        line.StartsWith(first, StringComparison.OrdinalIgnoreCase)
        && not (line.Length > first.Length && Char.IsLetterOrDigit line[first.Length])

    let isCopy =
        others
        |> List.choose _.Said
        |> List.exists (fun said -> line.Contains(said.TrimEnd '.', StringComparison.OrdinalIgnoreCase))

    let isAnothers =
        round.Turns
        |> List.tryFind (fun turn -> turn.Id = id)
        |> Option.exists (fun own ->
            not (namesTaker nameOf line own)
            && others |> List.exists (fun other -> other.Said.IsSome && opens other))

    isCopy || isAnothers

/// The beat: every turn told once, in code's order. A turn has code's own line, else the first that the Resolver wrote
/// for it and that is not another turn's (`tellsAnother`) or said before, else code's plain line (`plain`, empty when
/// there is nothing to tell). Lines for a turn code did not name, and second ones, are dropped.
let beat (nameOf: CharacterId -> string) (plain: TurnId -> string) (round: Round) (lines: TurnLine list) =
    let left = open' round

    let told =
        lines
        |> List.map (fun line -> line.Turn, line.Line.Trim())
        |> List.filter (fun (_, line) -> line <> "")

    let anothers, own =
        told
        |> List.partition (fun (id, line) -> List.contains id left && tellsAnother nameOf round id line)

    // Of turns with the same words, the one that they name keeps them, else the first.
    let keeper line =
        let same = own |> List.filter (fun (id, other) -> other = line && List.contains id left) |> List.map fst

        round.Turns
        |> List.filter (fun turn -> List.contains turn.Id same)
        |> List.tryFind (namesTaker nameOf line)
        |> Option.map _.Id
        |> Option.defaultValue same.Head

    let again, own = own |> List.partition (fun (id, line) -> List.contains id left && keeper line <> id)

    let written id = own |> List.tryPick (fun (turn, line) -> if turn = id then Some line else None)

    let sentence (line: string) = if line = "" || ".!?”\"’'".Contains(line[line.Length - 1]) then line else line + "."

    let text =
        allIds round
        |> List.map (fun id ->
            saidBy round id
            |> Option.orElseWith (fun () -> written id)
            |> Option.defaultWith (fun () -> sentence (plain id)))
        |> List.filter (fun line -> line <> "")
        |> String.concat " "

    let used = left |> List.filter (written >> Option.isSome)
    // With nothing left to tell, the one line asked for is not a fault.
    let expected = max used.Length (if left.IsEmpty then 1 else 0)

    text,
    { Missing = left.Length - used.Length
      Dropped = max 0 (lines.Length - expected)
      Doubled = anothers.Length + again.Length }
