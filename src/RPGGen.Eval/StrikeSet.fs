/// The strike sets (#317, docs/design/ready-question.md): lines in which one hero strikes a blow, only gets ready, or does
/// another deed. Each is put to the strike question alone as if the Interpreter had written that hero's attack
/// (`strikes`), and played from the Interpreter on by `labelled --set strikes-blind`. Ids and answers only are printed,
/// never a line's text. The blind set is frozen.
module RPGGen.Eval.StrikeSet

open System.IO
open System.Text.Json
open RPGGen.Core

type Item =
    {
        Id: string
        /// attack | absent (a blow at somebody who is not here) | ready | deed | prepares (about to strike: the hero
        /// waits, Ryan, 24 Dec) | draws (a weapon drawn to strike at somebody: in no mark until Ryan rules, #509).
        Kind: string
        /// shield | draw | beside (the other hero does the opposite) | plain | first | odd | quiet | saved (#509).
        Shape: string
        Fixture: string
        Input: string
        /// The hero the line is judged for.
        Actor: string
        Label: string
    }

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          { Id = text "id"
            Kind = text "kind"
            Shape = text "shape"
            Fixture = text "fixture"
            Input = text "input"
            Actor = text "actor"
            Label = text "label" } ]

let setName =
    function
    | None -> Ok "strikes"
    | Some "blind" -> Ok "strikes-blind"
    | Some "509" -> Ok "strikes-509"
    | Some "509-gate" -> Ok "strikes-509-gate"
    | Some "509-new" -> Ok "strikes-509-new"
    | Some other ->
        Error $"unknown strike set '{other}' (use blind, 509, 509-gate or 509-new, or no --set for the seen set)"

/// The hero's attack as the Interpreter's enum forces it when nobody is meant: at the attacker.
let attack (item: Item) : PlannedAction =
    { Actor = CharacterId item.Actor
      Intent = item.Input
      Kind = Attack(CharacterId item.Actor, None) }

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

/// What the question made of the attack.
let outcomeOf (action: PlannedAction) =
    match action.Kind with
    | Attack _ -> "attack"
    | NoRoll _ -> "no-blow"
    | _ -> "other"

type Outcome =
    {
        Id: string
        Kind: string
        Shape: string
        Repeat: int
        Outcome: string
        /// The question was put. An attack nobody asked about stays one, which would look right.
        Asked: bool
        /// A call gave no odds.
        Failed: bool
        Seconds: float
    }

let private isBlow (outcome: Outcome) = List.contains outcome.Kind [ "attack"; "absent" ]

/// A blow stays an attack; anything else stops being one.
let right (outcome: Outcome) = (outcome.Outcome = "attack") = isBlow outcome

type Summary =
    {
        /// Lines right in most of their repeats, by kind.
        Right: (string * Stats.Ratio) list
        /// Blows that stopped being an attack in any repeat.
        BlowsLost: string list
        /// Lines with no blow that stayed an attack in most repeats.
        StillAttacks: string list
        NotAsked: int
        Errors: int
    }

let summarise (outcomes: Outcome list) =
    let lines = outcomes |> List.groupBy _.Id |> List.map snd
    let mostly (line: Outcome list) = 2 * (line |> List.filter right |> List.length) > line.Length
    let ids (chosen: Outcome list) = chosen |> List.map _.Id |> List.distinct

    { Right =
        lines
        |> List.groupBy _.Head.Kind
        |> List.map (fun (kind, chosen) ->
            kind, Stats.ratio (chosen |> List.filter mostly |> List.length) chosen.Length)
      BlowsLost = outcomes |> List.filter (fun outcome -> isBlow outcome && not (right outcome)) |> ids
      StillAttacks =
        lines |> List.filter (fun line -> not (isBlow line.Head) && not (mostly line)) |> List.map _.Head.Id
      NotAsked = outcomes |> List.filter (_.Asked >> not) |> List.length
      Errors = outcomes |> List.filter _.Failed |> List.length }
