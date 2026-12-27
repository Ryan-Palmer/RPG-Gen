/// The fist sets (#543, docs/design/fist-for-weapon.md): lines in which an armed hero strikes with their own body, or strikes
/// with nothing named. Each is put to the fist question alone and, where its scene is a fixture, played from the
/// Interpreter to the attack. Ids and answers only are printed, never a line's text. The blind set is frozen.
module RPGGen.Eval.FistSet

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

type Item =
    {
        Id: string
        /// body | plain (a blow with nothing named).
        Kind: string
        /// Empty for a line from a saved run or with a foe of its own: the question alone.
        Fixture: string
        Actor: string
        Input: string
    }

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          { Id = text "id"
            Kind = text "kind"
            Fixture = text "fixture"
            Actor = text "actor"
            Input = text "input" } ]

let setName =
    function
    | None -> Ok "fists"
    | Some "blind" -> Ok "fists-blind"
    | Some other -> Error $"unknown fist set '{other}' (use blind, or no --set for the seen set)"

/// The name the question gives the hero.
let heroName (item: Item) = item.Actor[..0].ToUpperInvariant() + item.Actor[1..]

let world (item: Item) = (Interpret.view (Fixtures.world item.Fixture) (Fixtures.pages item.Fixture)).Seen.World

/// What is wrong with a line, by its id: a hero with no weapon in hand, or nobody to strike.
let problems (items: Item list) =
    [ for item in items do
          if not (List.contains item.Kind [ "body"; "plain" ]) then
              $"{item.Id}: kind {item.Kind}"

          if item.Fixture <> "" then
              let world = world item

              match world.Characters.TryFind(CharacterId item.Actor) with
              | None -> $"{item.Id}: no such hero in {item.Fixture}"
              | Some actor ->
                  if (AttackChoice.offeredWeapons world actor).IsEmpty then
                      $"{item.Id}: no weapon in hand"

                  if
                      AttackChoice.offeredTargets world actor
                      |> List.exists (fun other ->
                          not (List.contains other.Id world.Party)
                          && Cues.namesSomeone other.Name (Id.character other.Id) item.Input)
                      |> not
                  then
                      $"{item.Id}: names no foe of the scene" ]

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

type Outcome =
    {
        Id: string
        Kind: string
        Repeat: int
        /// The question alone: OPEN clear in both orders.
        Open: bool
        /// The share of OPEN in each order asked.
        Shares: float list
        /// fist | weapon | none (no attack by this hero) | error; empty when not played.
        Played: string
        /// This hero's weapon was given back by the question; without it the blow was a fist.
        GivenBack: bool
    }

/// What the hero does in the played line.
let playedOf (actor: string) (actions: PlannedAction list) =
    let blows =
        actions
        |> List.filter (fun action -> action.Actor = CharacterId actor)
        |> List.choose (fun action ->
            match action.Kind with
            | Attack(_, weapon) -> Some weapon
            | _ -> None)

    match blows with
    | [] -> "none"
    | blows when blows |> List.exists Option.isNone -> "fist"
    | _ -> "weapon"

type Summary =
    {
        /// Mark 1: body lines that the question alone would arm, in any repeat.
        BodyRead: Stats.Ratio
        BodyOpen: string list
        /// Plain lines that the question alone leaves open.
        PlainOpen: Stats.Ratio
        /// Mark 3: body lines whose hero got the weapon back in play.
        BodyArmed: string list
        /// Mark 2: plain lines played with a fist, with the question and without it.
        PlainFists: string list
        PlainFistsBefore: int
        PlayedBodyFists: int
        NoAttack: int
        Errors: int
    }

let summarise (outcomes: Outcome list) =
    let kind name = outcomes |> List.filter (fun outcome -> outcome.Kind = name)
    let ids (chosen: Outcome list) = chosen |> List.map _.Id |> List.distinct
    let played word = List.filter (fun outcome -> outcome.Played = word)
    let body, plain = kind "body", kind "plain"
    let isOpen = List.filter _.Open

    { BodyRead = Stats.ratio (body.Length - (isOpen body).Length) body.Length
      BodyOpen = ids (isOpen body)
      PlainOpen = Stats.ratio (isOpen plain).Length plain.Length
      BodyArmed = body |> List.filter _.GivenBack |> ids
      PlainFists = plain |> played "fist" |> ids
      PlainFistsBefore = (played "fist" plain).Length + (plain |> List.filter _.GivenBack).Length
      PlayedBodyFists = (played "fist" body).Length
      NoAttack = (played "none" outcomes).Length
      Errors = (played "error" outcomes).Length }
