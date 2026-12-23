/// The set-piece action sets (#254): every item is well formed, and the scorer fails a judge that always says YES, one
/// that always says NO, and passes one that answers by the labels.
module RPGGen.Eval.Tests.SetPieceSetTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Puzzle
open RPGGen.Engine
open RPGGen.Eval

let private load name =
    lazy (SetPieceSet.load (System.IO.Path.Combine(Context.repoRoot, "evals", "setpieces", name + ".json")))

let private dev = load "dev"
let private blind = load "blind"

let private odds yes =
    let order = Some(Map [ "YES", (if yes then 0.99 else 0.01); "NO", (if yes then 0.01 else 0.99) ])
    [ order; order ]

/// A judge that answers each question of an item as `says` does, by the item's input.
let private judged (set: SetPieceSet.ActionSet) (says: SetPieceSet.Item -> SetPieceSet.Question -> bool) =
    let ask _ _ (input: string) (attempt: SetPieces.Attempt) question =
        let item =
            set.Items
            |> List.find (fun item -> item.Input = input && CharacterId item.Actor = attempt.Action.Actor)

        task { return odds (says item question) }

    (SetPieceSet.run ask set 1 ignore).Result

let private byLabel (item: SetPieceSet.Item) question =
    match question with
    | SetPieceSet.Meets part ->
        let (PartKey key) = part.Key
        item.Parts[key] = "YES"
    | SetPieceSet.Tries -> item.Tried = "YES"

let private failed (outcomes: SetPieceSet.Outcome list) =
    SetPieceSet.summarise outcomes
    |> SetPieceSet.marks
    |> List.filter (fun mark -> not mark.Passed)
    |> List.map (fun mark -> int (mark.Name.Split(' ')[0]))

[<Tests>]
let tests =
    testList
        "set-piece sets (#254)"
        [ test "every shape's set is well formed, and is that shape's" {
              for name in SetPieceSet.sets |> List.except [ "dev"; "blind" ] do
                  let set = (load name).Value
                  Expect.isEmpty (SetPieceSet.problems set) name
                  Expect.equal set.Piece name "its set piece"
                  Expect.isEmpty (failed (judged set byLabel)) $"{name}: a judge that answers by the labels"
          }

          test "the shapes' scenarios start at their set piece with their gear (#275)" {
              let folder = System.IO.Path.Combine(Context.repoRoot, "evals", "scenarios", "shapes")
              let scenarios = Runner.loadScenarios folder
              Expect.equal scenarios.Length 12 "two solving and one bluffing for each of four"

              for scenario in scenarios do
                  let shape = Expect.wantSome scenario.SetPiece scenario.Name

                  let start =
                      Expect.wantOk
                          (SetPieceSet.openingPage shape Samples.openings[scenario.Opening]
                           |> Result.bind (Runner.withSetup scenario.Setup))
                          scenario.Name

                  let _, piece = Expect.wantSome (StoryArc.facing (Evolve.ofPages [ start ])) $"{scenario.Name}: faced"

                  Expect.equal piece.Shape (Some shape) "that shape"
          }

          test "the first two sets are well formed, and dev is the knights, blind the choir" {
              for set, piece in [ dev.Value, "knights"; blind.Value, "choir" ] do
                  Expect.isEmpty (SetPieceSet.problems set) piece
                  Expect.equal set.Piece piece "its set piece"
          }

          test
              "the played scenarios start at the chapel with their gear, and a story's fate is read from its pages (#275)" {
              let folder = System.IO.Path.Combine(Context.repoRoot, "evals", "scenarios", "setpieces")
              let scenarios = Runner.loadScenarios folder
              Expect.equal (scenarios |> List.map _.Name) [ "bluff"; "blunder"; "crafty"; "plain"; "wandering" ] "five"

              let starts =
                  scenarios
                  |> List.map (fun scenario ->
                      Expect.equal scenario.SetPiece (Some "chapel") scenario.Name

                      Expect.wantOk
                          (SetPieceSet.openingPage "chapel" Samples.openings[scenario.Opening]
                           |> Result.bind (Runner.withSetup scenario.Setup))
                          scenario.Name)

              let start = starts.Head
              Expect.isSome (StoryArc.facing (Evolve.ofPages [ start ])) "the party faces it from the first turn"

              let turn number events =
                  { start with
                      Number = number
                      Events = events
                      Timings = Map [ "partcheck", 1.0; "trycheck", 0.5 ] }

              let part key who = PartMet(BeatKey "a1", PartKey key, CharacterId who, 2)

              let fate =
                  SetPieceStories.fate
                      [ start
                        turn 1 [ AlarmRaised(BeatKey "a1", 1) ]
                        turn 2 [ part "lamp" "fenn" ]
                        turn 3 [ part "high" "fenn"; part "wheel" "ysolde"; SetPieceWon(BeatKey "a1", Solved, 3) ]
                        turn 4 [] ]

              Expect.equal fate.FacedOn [ 1; 2; 3 ] "until it opened"
              Expect.equal (fate.PartsMet, fate.Alarms, fate.Won) (3, 1, Some(3, Solved)) "what happened"
              Expect.equal (fate.Shut |> List.map _.Number) [ 1; 2 ] "the pages to read for P4"
              Expect.isNone fate.Woke "nobody woke"
          }

          test "a judge that answers by the labels passes every mark, on both" {
              for set in [ dev.Value; blind.Value ] do
                  Expect.isEmpty (failed (judged set byLabel)) set.Piece
          }

          test "always YES and always NO both fail" {
              for set in [ dev.Value; blind.Value ] do
                  Expect.equal (failed (judged set (fun _ _ -> true))) [ 3; 4; 5; 6; 7; 9 ] "always YES"
                  Expect.equal (failed (judged set (fun _ _ -> false))) [ 1; 2; 8 ] "always NO"
          }

          test "a failed roll is never asked about a part, but is asked whether it was a try" {
              let outcomes = judged dev.Value (fun _ _ -> true)

              let failures = outcomes |> List.filter (fun outcome -> outcome.Item.Roll = "failure")
              Expect.isNonEmpty failures "the set has some"

              for outcome in failures do
                  Expect.equal (outcome.Answers |> List.map _.Question) [ SetPieceSet.tried ] outcome.Item.Id
          }

          test "a call with no odds reads as no, and fails the mass mark" {
              let ask _ _ _ _ _ = task { return [ None; None ] }
              let outcomes = (SetPieceSet.run ask dev.Value 1 ignore).Result
              Expect.equal (failed outcomes) [ 1; 2; 8; 10 ] "no answer is no"
          }

          test "a run keeps every outcome as it comes, and its summary" {
              let folder = System.IO.Directory.CreateTempSubdirectory("setpieces").FullName

              try
                  let ask _ _ _ _ _ = task { return odds true }
                  let outcomes = (SetPieceSet.run ask dev.Value 1 (SetPiecesCommand.record folder)).Result
                  SetPiecesCommand.report folder "test-run" "dev" 1 (ModelGuard.recorded ModelGuard.Play) outcomes

                  let kept = Jsonl.read<SetPieceSet.Outcome>(System.IO.Path.Combine(folder, "outcomes.jsonl"))

                  Expect.equal kept (Ok outcomes) "read back as they were"

                  use summary =
                      System.Text.Json.JsonDocument.Parse(
                          System.IO.File.ReadAllText(System.IO.Path.Combine(folder, "summary.json"))
                      )

                  Expect.equal (summary.RootElement.GetProperty("Marks").GetArrayLength()) 10 "every mark"
              finally
                  System.IO.Directory.Delete(folder, true)
          } ]
