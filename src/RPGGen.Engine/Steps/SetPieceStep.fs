/// A turn page at a set piece (#275, docs/design/set-pieces.md sections 3 and 12): after the dice, does each action meet
/// a part, and was it a try? Code settles the page (`SetPieces.play`), and the Resolver is told what holds.
module RPGGen.Engine.SetPieceStep

open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Core.Puzzle
open RPGGen.Engine.Shared

type Outcome =
    {
        /// The page's set-piece events, before the Resolver's.
        Events: Event list
        /// The waking guards' fight, for `Combat.ambush`.
        Fight: Op list
        /// What the Resolver is told; "" away from a set piece.
        Note: string
        Calls: Llm.CallRecord list
    }

let nothing =
    { Events = []
      Fight = []
      Note = ""
      Calls = [] }

/// One question in one order: the agent's name, the rule and the question.
type Ask = string -> string -> string -> CancellationToken -> Task<Map<string, float> option * Llm.CallRecord>

/// The page's facts for the Resolver. It is never told a part that is still open: that is for the party to find.
let note (guards: string list) (beat: Beat) (piece: SetPiece) (settled: SetPieces.Settled) =
    let names = String.concat ", " guards
    let effect key = piece.Parts |> List.find (fun part -> part.Key = key) |> _.Effect
    let met = settled.Met |> List.map (fst >> effect)
    let holding = piece.Parts |> List.filter _.Met.IsSome |> List.map _.Effect

    String.concat
        "\n"
        [ yield "\n"
          yield
              $"AN OBSTACLE BARS THE WAY HERE. The game has judged what the action does to it, and these are facts: {piece.Situation}"

          if not guards.IsEmpty then
              yield $"- Its guards here (use these exact names): {names}."

          for effect in holding do
              yield $"- Already so, and it stays so: {effect}."

          for effect in met do
              yield $"- The action makes this so: {effect}."

          for key in settled.Slipped do
              yield $"- The action makes this so for a moment only, and then it is undone: {effect key}."

          if settled.Raised then
              yield $"- The attempt goes wrong: {piece.Alarm[min piece.Raised (piece.Alarm.Length - 1)]}"

          if settled.Solved then
              yield $"- THE WAY OPENS on this page, because of what the party did. Then this happens: {beat.What}"
          elif settled.Woke then
              yield "- The guards attack at the end of this page. The way stays shut."
          elif SetPieces.woken piece then
              yield "- The guards are awake and hostile. The way stays shut while they stand."
          else
              yield
                  "- The way stays shut on this page, whatever the action says. The party does not get past it or round it. Show plainly what comes of what they do; never say what is still missing." ]

/// YES in both orders. The second is asked only when the first said YES: it could not change the verdict.
let private isYes (ask: Ask) agent rule (question: string list -> string) ct =
    let rec go (orders: string list list) (odds: Map<string, float> option list) (calls: Llm.CallRecord list) =
        task {
            match orders with
            | [] -> return true, calls
            | order :: rest ->
                let! answer, call = ask agent rule (question order) ct
                let odds, calls = odds @ [ answer ], calls @ [ call ]
                if SetPieces.yes odds then return! go rest odds calls else return false, calls
        }

    go QuestionPrompts.yesNoOrders [] []

/// `input`: the player's words, as the Resolver reads them.
let playWith (ask: Ask) (number: int) (input: string) (mechanics: Mechanics.Outcome) (ct: CancellationToken) =
    task {
        let world = mechanics.World

        match StoryArc.facing world with
        | None -> return nothing
        | Some(beat, piece) ->
            let attempts = if SetPieces.playable piece then SetPieces.attempts world.Party mechanics.Played else []

            /// Whether the attempt meets each of these parts.
            let meeting actor attempt parts =
                parts
                |> inOrder (fun (part: Part) ->
                    task {
                        let! met, calls =
                            isYes
                                ask
                                "partcheck"
                                SetPiecePrompts.meetsRule
                                (SetPiecePrompts.meetsQuestion piece part input actor attempt)
                                ct

                        return (if met then Some part.Key else None), calls
                    })

            let! judged =
                attempts
                |> inOrder (fun attempt ->
                    task {
                        let actor = world.Characters[attempt.Action.Actor].Name

                        let! answers = meeting actor attempt (if attempt.CameOff then SetPieces.unmet piece else [])

                        let meets = answers |> List.choose fst

                        // Doing again what is already done is no wrong try: it raises no alarm.
                        let! again =
                            meeting
                                actor
                                attempt
                                (if meets.IsEmpty && attempt.CameOff then
                                     piece.Parts |> List.filter _.Met.IsSome
                                 else
                                     [])

                        let! tried, tryCalls =
                            if meets.IsEmpty && again |> List.forall (fst >> Option.isNone) then
                                isYes
                                    ask
                                    "trycheck"
                                    SetPiecePrompts.triedRule
                                    (SetPiecePrompts.triedQuestion piece input actor attempt)
                                    ct
                            else
                                Task.FromResult(false, [])

                        return
                            ({ By = attempt.Action.Actor
                               Meets = meets
                               Tried = tried }
                            : SetPieces.Verdict),
                            List.collect snd (answers @ again) @ tryCalls
                    })

            match SetPieces.play world number (List.map fst judged) with
            | None -> return nothing
            | Some(settled, events, fight) ->
                return
                    { Events = events
                      Fight = fight
                      Note = note (SetPieces.present world piece |> List.map _.Name) beat piece settled
                      Calls = List.collect snd judged }
    }

/// `playWith` against the engine's model. The questions hold the DM's notes, so they are spoilers on the DM screen.
let play (engine: Engine) =
    playWith (fun agent rule question ct -> askSecretOdds engine agent rule question [ "YES"; "NO" ] ct)
