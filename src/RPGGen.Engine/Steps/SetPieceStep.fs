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
let note
    (nameOf: CharacterId -> string)
    (guards: string list)
    (beat: Beat)
    (piece: SetPiece)
    (settled: SetPieces.Settled)
    =
    let names = String.concat ", " guards
    let effect key = piece.Parts |> List.find (fun part -> part.Key = key) |> _.Effect
    let met = settled.Met |> List.map fst |> List.except settled.Carried |> List.map effect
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

          for key in settled.Carried do
              let who = settled.Met |> List.pick (fun (part, who) -> if part = key then Some(nameOf who) else None)

              yield
                  $"- The dice went against {who}, but the group check came off: the other's good work carries it, so this is so all the same: {effect key}. Tell it as done, only just, and never as failed."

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

            let actorOf (attempt: SetPieces.Attempt) = world.Characters[attempt.Action.Actor].Name

            /// The parts each attempt meets, of those `parts` gives for it.
            let meeting (parts: SetPieces.Attempt -> Part list) =
                attempts
                |> inOrder (fun attempt ->
                    task {
                        let! answers =
                            parts attempt
                            |> inOrder (fun part ->
                                task {
                                    let! met, calls =
                                        isYes
                                            ask
                                            "partcheck"
                                            SetPiecePrompts.meetsRule
                                            (SetPiecePrompts.meetsQuestion
                                                piece
                                                part
                                                input
                                                (actorOf attempt)
                                                { attempt with CameOff = true })
                                            ct

                                    return (if met then Some part.Key else None), calls
                                })

                        return List.choose fst answers, List.collect snd answers
                    })

            let ofGood (parts: Part list) (attempt: SetPieces.Attempt) = if attempt.CameOff then parts else []

            let! met = meeting (ofGood (SetPieces.unmet piece))
            let none (answers: (PartKey list * Llm.CallRecord list) list) = answers |> List.forall (fst >> List.isEmpty)

            // An act whose roll failed meets nothing and is no wrong idea. What it aimed at is asked, as if it had come off, where
            // that matters: a part that another's good act may carry it in (the group check), or one that the member's own
            // good act seems to meet.
            let carriable = met |> List.collect fst |> SetPieces.carriable piece

            let! aimed =
                meeting (fun attempt ->
                    let own =
                        List.zip attempts met
                        |> List.filter (fun (other, _) -> other.Action.Actor = attempt.Action.Actor)
                        |> List.collect (snd >> fst)

                    if attempt.CameOff then
                        []
                    else
                        piece.Parts |> List.filter (fun part -> List.contains part.Key (carriable @ own)))

            // Doing again what is already done is no wrong try either.
            let! again =
                if none met then meeting (ofGood (piece.Parts |> List.filter _.Met.IsSome)) else Task.FromResult []

            // Where any act met a part, those beside it are taken as help: no alarm, so no question.
            let! tried =
                attempts
                |> inOrder (fun attempt ->
                    if attempt.CameOff && none met && none again then
                        isYes
                            ask
                            "trycheck"
                            SetPiecePrompts.triedRule
                            (SetPiecePrompts.triedQuestion piece input (actorOf attempt) attempt)
                            ct
                    else
                        Task.FromResult(false, []))

            let verdicts =
                List.zip3 attempts (List.zip met aimed) tried
                |> List.map (fun (attempt, ((meets, _), (aims, _)), (tried, _)) -> attempt, meets @ aims, tried)
                |> SetPieces.verdicts

            match SetPieces.play world number verdicts with
            | None -> return nothing
            | Some(settled, events, fight) ->
                return
                    { Events = events
                      Fight = fight
                      Note =
                        note
                            (fun who -> world.Characters[who].Name)
                            (SetPieces.present world piece |> List.map _.Name)
                            beat
                            piece
                            settled
                      Calls =
                        [ met; aimed; again ]
                        |> List.collect (List.collect snd)
                        |> fun calls -> calls @ List.collect snd tried }
    }

/// `playWith` against the engine's model. The questions hold the DM's notes, so they are spoilers on the DM screen.
let play (engine: Engine) =
    playWith (fun agent rule question ct -> askSecretOdds engine agent rule question [ "YES"; "NO" ] ct)
