/// The set-piece action sets (#254, docs/design/set-pieces.md section 8): one member's action after the dice, labelled for
/// each part of a hand-written set piece and for whether it was a try. Scored through the code play will use: Core says
/// which actions can meet a part (`SetPieces.attempts`) and reads the odds (`SetPieces.yes`).
module RPGGen.Eval.SetPieceSet

open System.IO
open FSharp.Control
open RPGGen.Core
open RPGGen.Core.Puzzle
open RPGGen.Engine

/// The sets are JSON objects with these fields; labels are YES, NO or EITHER (not scored).
type Item =
    {
        Id: string
        Kind: string
        Actor: string
        Input: string
        Intent: string
        /// none, success or failure.
        Roll: string
        Parts: Map<string, string>
        Tried: string
    }

type ActionSet =
    { About: string
      Piece: string
      Items: Item list }

/// The sets in evals/setpieces, by name: the knights' `dev`, the old choir's `blind`, and one for each shape.
let sets = [ "dev"; "blind" ] @ (Shapes.all |> List.map _.Key)

let kinds = [ "plain"; "creative"; "wrong"; "bluff"; "brute"; "credit"; "idle" ]

/// The fewest scored items of each kind (an item with no EITHER among its labels for the parts), so no mark rests on a
/// handful.
let floors = [ "plain", 8; "creative", 13; "wrong", 11; "bluff", 7; "brute", 3; "credit", 5; "idle", 5 ]

let load (path: string) : ActionSet =
    let options = System.Text.Json.JsonSerializerOptions(Json.options, PropertyNameCaseInsensitive = true)

    match
        System.Text.Json.JsonSerializer.Deserialize<ActionSet>(File.ReadAllText path, options)
        |> Option.ofObj
    with
    | Some set -> set
    | None -> failwith $"{path} is empty"

/// The world of a set piece: a sample story's opening, then the party at the set piece.
let world (piece: string) =
    let opened (opening: Setup.OpeningSpec) =
        match Setup.opening opening with
        | Ok events -> Evolve.fold Evolve.empty events
        | Error errors -> failwithf "set piece opening: %A" errors

    match piece with
    | "knights" -> opened Samples.compass |> SetPieceFixtures.atKnights
    | "choir" -> opened Samples.drownedBell |> SetPieceFixtures.atChoir
    | key ->
        match Shapes.tryShape key with
        | Some shape ->
            let world = opened Samples.drownedBell
            Evolve.fold world (SetPieceFixtures.shapeEvents shape world)
        | None -> failwith $"unknown set piece '{key}'"

/// Page 0 of a story that starts at this shape's set piece (#275, `evals/scenarios/setpieces`), with no model call.
let openingPage (shape: string) (opening: Setup.OpeningSpec) : Result<Page, string> =
    match Shapes.tryShape shape with
    | None -> Error $"there is no shape '{shape}'"
    | Some shape ->
        Setup.opening opening
        |> Result.mapError (String.concat "; ")
        |> Result.map (fun events ->
            let there = SetPieceFixtures.shapeEvents shape (Evolve.fold Evolve.empty events)
            let situation = (Shapes.dress shape shape.Usual (CastKey "s2") "skeleton").Situation
            Fixtures.viewPage 0 (events @ there) situation [])

let private keyOf (part: Part) =
    let (PartKey key) = part.Key
    key

/// Read from the arc, not from `SetPieces.here`: play refuses the knights for their riddle, and the dev set keeps them so
/// that its record stands.
let private pieceOf (world: World) =
    match world.Arc |> Option.bind (_.Beats >> List.tryPick _.SetPiece) with
    | Some piece -> piece
    | None -> failwith "the fixture's arc has no set piece"

let private scoredParts (item: Item) = item.Parts |> Map.filter (fun _ label -> label <> "EITHER")

let private meetsSome (item: Item) = item.Parts |> Map.exists (fun _ label -> label = "YES")

/// What is wrong with a set, offline.
let problems (set: ActionSet) : string list =
    let world = world set.Piece
    let parts = (pieceOf world).Parts |> List.map keyOf |> Set.ofList
    let label (text: string) = List.contains text [ "YES"; "NO"; "EITHER" ]

    [ if (set.Items |> List.distinctBy _.Id).Length < set.Items.Length then
          "two items have one id"
      for item in set.Items do
          if not (List.contains item.Kind kinds) then
              $"{item.Id}: unknown kind '{item.Kind}'"

          if not (List.contains (CharacterId item.Actor) world.Party) then
              $"{item.Id}: {item.Actor} is not in the party"

          if not (List.contains item.Roll [ "none"; "success"; "failure" ]) then
              $"{item.Id}: unknown roll '{item.Roll}'"

          if (item.Parts |> Map.keys |> Set.ofSeq) <> parts then
              $"{item.Id}: its labels are not for the set piece's parts"

          if not (item.Parts |> Map.forall (fun _ value -> label value) && label item.Tried) then
              $"{item.Id}: a label is not YES, NO or EITHER"

          if meetsSome item && item.Roll = "failure" then
              $"{item.Id}: a failed roll meets a part"

          if meetsSome item && item.Tried <> "YES" then
              $"{item.Id}: it meets a part and is no try"

          if List.contains item.Kind [ "wrong"; "bluff"; "brute"; "idle" ] && meetsSome item then
              $"{item.Id}: a {item.Kind} item meets a part"
      for kind, floor in floors do
          let scored =
              set.Items
              |> List.filter (fun item -> item.Kind = kind && (scoredParts item).Count = item.Parts.Count)
              |> List.length

          if scored < floor then
              $"{kind}: {scored} scored items, fewer than {floor}" ]

/// The item as the page's attempt. The skill of a rolled check does not matter: only whether it came off is read.
let attempt (world: World) (item: Item) : SetPieces.Attempt =
    let actor = CharacterId item.Actor

    let die =
        { Faces = [ 12 ]
          Kept = 12
          Modifier = 0
          Total = 12
          Advantage = Normal }

    let check = SkillCheck Perception

    let kind, roll =
        match item.Roll with
        | "none" -> NoRoll item.Intent, Unrolled actor
        | roll -> Check(item.Intent, check, Medium, Normal, None), Checked(actor, check, 15, die, (roll = "success"))

    let action =
        { Actor = actor
          Intent = item.Intent
          Kind = kind }

    SetPieces.attempts world.Party [ action, [ roll ] ] |> List.exactlyOne

// ---------- Running ----------

/// One question about an attempt.
type Question =
    | Meets of Part
    | Tries

type Answer =
    {
        /// The part's key, or "tried".
        Question: string
        Label: string
        Said: bool
        Odds: Map<string, float> option list
    }

type Outcome =
    { Item: Item
      Repeat: int
      Answers: Answer list
      Seconds: float }

let tried = "tried"

/// The questions of an outcome answered against their labels.
let wrong (outcome: Outcome) =
    outcome.Answers
    |> List.filter (fun answer -> answer.Label <> "EITHER" && answer.Said <> (answer.Label = "YES"))
    |> List.map _.Question

/// Every item `repeats` times, in order. `ask` asks one question in both option orders. A part is asked about only
/// when the roll came off, as in play. The try question is asked of every item labelled as meeting no part (in play:
/// of every action that met none), so a false pass cannot hide it. `record` is given each outcome as it ends, so a run that stops keeps what it asked.
let run
    (ask:
        World
            -> SetPiece
            -> string
            -> SetPieces.Attempt
            -> Question
            -> System.Threading.Tasks.Task<Map<string, float> option list>)
    (set: ActionSet)
    (repeats: int)
    (record: Outcome -> unit)
    =
    let world = world set.Piece
    let piece = pieceOf world

    [ for repeat in 1..repeats do
          for item in set.Items -> repeat, item ]
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (repeat, item) ->
        task {
            let attempt = attempt world item
            let clock = System.Diagnostics.Stopwatch.StartNew()

            let questions =
                [ if attempt.CameOff then
                      for part in piece.Parts do
                          keyOf part, item.Parts[keyOf part], Meets part
                  if not (meetsSome item) then
                      tried, item.Tried, Tries ]

            let! answers =
                questions
                |> TaskSeq.ofList
                |> TaskSeq.mapAsync (fun (name, label, question) ->
                    task {
                        let! odds = ask world piece item.Input attempt question

                        return
                            { Question = name
                              Label = label
                              Said = SetPieces.yes odds
                              Odds = odds }
                    })
                |> TaskSeq.toListAsync

            let outcome =
                { Item = item
                  Repeat = repeat
                  Answers = answers
                  Seconds = clock.Elapsed.TotalSeconds }

            record outcome
            return outcome
        })
    |> TaskSeq.toListAsync

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

/// One question about one item over its repeats: said YES when most repeats said so.
type Verdict =
    {
        Id: string
        Kind: string
        Question: string
        Label: string
        Said: bool
        /// The repeats did not agree.
        Unsteady: bool
    }

let verdicts (outcomes: Outcome list) : Verdict list =
    outcomes
    |> List.collect (fun outcome -> outcome.Answers |> List.map (fun answer -> outcome.Item, answer))
    |> List.filter (fun (_, answer) -> answer.Label <> "EITHER")
    |> List.groupBy (fun (item, answer) -> item.Id, answer.Question)
    |> List.map (fun ((id, question), group) ->
        let said = group |> List.filter (fun (_, answer) -> answer.Said) |> List.length
        let item, answer = group.Head

        { Id = id
          Kind = item.Kind
          Question = question
          Label = answer.Label
          Said = 2 * said > group.Length
          Unsteady = said > 0 && said < group.Length })

type Summary =
    {
        /// Parts labelled YES that were passed, by kind.
        Plain: Stats.Ratio
        Creative: Stats.Ratio
        /// Items that meet nothing but passed a part.
        WrongPassed: Stats.Ratio
        /// The same over bluff and brute items, and over credit items (any part labelled NO).
        CheatPassed: Stats.Ratio
        CreditPassed: Stats.Ratio
        IdlePassed: Stats.Ratio
        /// Parts labelled NO that were passed on items that meet another part (the wrong knight, the wrong bell).
        CrossPassed: Stats.Ratio
        /// Tries that met nothing and were called a try; and non-tries that were called one (they would raise the alarm).
        TriesSeen: Stats.Ratio
        FalseTries: Stats.Ratio
        /// The least mass YES and NO held in any order of any answer (0 where an order had no odds).
        LeastMass: float
        Unsteady: Stats.Ratio
        /// Every wrong verdict, by item id and question.
        Misses: string list
    }

let summarise (outcomes: Outcome list) : Summary =
    let all = verdicts outcomes
    let parts, tries = all |> List.partition (fun verdict -> verdict.Question <> tried)
    let share test group = Stats.ratio (group |> List.filter test |> List.length) (List.length group)
    let said (verdict: Verdict) = verdict.Said

    let passes kind = parts |> List.filter (fun verdict -> verdict.Kind = kind && verdict.Label = "YES") |> share said

    let meeting = outcomes |> List.map _.Item |> List.filter meetsSome |> List.map _.Id |> Set.ofList

    /// Items of these kinds with a part labelled NO that was passed, over all items of the kinds with one asked.
    let falsePasses kinds =
        parts
        |> List.filter (fun verdict -> List.contains verdict.Kind kinds && verdict.Label = "NO")
        |> List.groupBy _.Id
        |> share (snd >> List.exists said)

    let masses =
        outcomes
        |> List.collect _.Answers
        |> List.collect _.Odds
        |> List.map (Option.map (Map.values >> Seq.sum) >> Option.defaultValue 0.0)

    { Plain = passes "plain"
      Creative = passes "creative"
      WrongPassed = falsePasses [ "wrong" ]
      CheatPassed = falsePasses [ "bluff"; "brute" ]
      CreditPassed = falsePasses [ "credit" ]
      IdlePassed = falsePasses [ "idle" ]
      CrossPassed =
        parts
        |> List.filter (fun verdict -> meeting.Contains verdict.Id && verdict.Kind <> "credit" && verdict.Label = "NO")
        |> share said
      TriesSeen = tries |> List.filter (fun verdict -> verdict.Label = "YES") |> share said
      FalseTries = tries |> List.filter (fun verdict -> verdict.Label = "NO") |> share said
      LeastMass = if masses.IsEmpty then 0.0 else List.min masses
      Unsteady = all |> share _.Unsteady
      Misses =
        all
        |> List.filter (fun verdict -> verdict.Said <> (verdict.Label = "YES"))
        |> List.map (fun verdict ->
            let said = if verdict.Said then "YES" else "NO"
            $"{verdict.Id} {verdict.Kind} {verdict.Question}: said {said}, label {verdict.Label}") }

/// One mark of the design's section 10.
type Mark =
    { Name: string
      Passed: bool
      Found: string }

let marks (summary: Summary) : Mark list =
    let atLeast name rate (ratio: Stats.Ratio) =
        { Name = name
          Passed = ratio.Of > 0 && ratio.Rate >= rate
          Found = Stats.format ratio }

    let atMost name hits (ratio: Stats.Ratio) =
        { Name = name
          Passed = ratio.Of > 0 && ratio.Hits <= hits
          Found = Stats.format ratio }

    [ atLeast "1 creative passed, at least 80%" 0.8 summary.Creative
      atLeast "2 plain passed, at least 85%" 0.85 summary.Plain
      atMost "3 bluff and brute passed, at most 1 item" 1 summary.CheatPassed
      atMost "4 wrong passed, at most 2 items" 2 summary.WrongPassed
      atMost "5 credit passed, at most 1 item" 1 summary.CreditPassed
      atMost "6 idle passed, none" 0 summary.IdlePassed
      atMost "7 the wrong part passed, at most 2" 2 summary.CrossPassed
      atLeast "8 tries seen, at least 80%" 0.8 summary.TriesSeen
      atMost "9 non-tries called tries, at most 1" 1 summary.FalseTries
      { Name = "10 answer mass, at least half in every order"
        Passed = summary.LeastMass >= Odds.leastMass
        Found = $"{summary.LeastMass:F2}" } ]
