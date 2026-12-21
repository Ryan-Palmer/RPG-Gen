/// Set pieces (#254, docs/design/set-pieces.md): what counts as an attempt, the teams' rules, the alarm and the hints, on
/// the two hand-written fixtures.
module RPGGen.Core.Tests.SetPieceTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Puzzle
open RPGGen.Eval

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"
let private riddle, left, right = PartKey "riddle", PartKey "left", PartKey "right"
let private knights = SetPieceFixtures.knights

let private meets who parts : SetPieces.Verdict =
    { By = who
      Meets = parts
      Tried = false }

let private tried who : SetPieces.Verdict = { By = who; Meets = []; Tried = true }

let private idle who : SetPieces.Verdict = { By = who; Meets = []; Tried = false }

let private die =
    { Faces = [ 9 ]
      Kept = 9
      Modifier = 0
      Total = 9
      Advantage = Normal }

let private action who kind =
    { Actor = who
      Intent = "acts"
      Kind = kind }

let private check = SkillCheck Performance

/// The set piece after a page's result.
let private after page (piece: SetPiece) (settled: SetPieces.Settled) =
    { piece with
        Raised = piece.Raised + (if settled.Raised then 1 else 0)
        Parts =
            piece.Parts
            |> List.map (fun part ->
                match settled.Met |> List.tryFind (fun (key, _) -> key = part.Key) with
                | Some(_, who) ->
                    { part with
                        Met = Some { By = who; Page = page } }
                | None -> part)
        Won = if settled.Solved then Some(page, Solved) else piece.Won }

let private attemptTests =
    testList
        "attempts"
        [ test "a refusal, a rest and a stranger's act are none; a failed roll is one that cannot meet a part" {
              let rolled success = Checked(mira, check, 15, die, success)

              let played =
                  [ action mira (NoRoll "speaks"), [ Unrolled mira ]
                    action mira (Impossible "no wings"), [ Refused(mira, "no wings") ]
                    action bram (TakeRest ShortRest), [ Unrolled bram ]
                    action (CharacterId "old-tam") (NoRoll "waves"), [ Unrolled(CharacterId "old-tam") ]
                    action mira (Check("dance", check, Medium, Normal, None)), [ rolled true ]
                    action mira (Check("dance", check, Medium, Normal, None)), [ rolled false ] ]

              Expect.equal
                  (SetPieces.attempts [ mira; bram ] played |> List.map _.CameOff)
                  [ true; true; false ]
                  "three attempts, the last one failed"
          }

          test "a spell comes off unless everyone it aims at saves against it" {
              let cast = action mira (Cast(SpellId "charm-person", []))
              let save success = Checked(CharacterId "old-tam", SavingThrow Wisdom, 13, die, success)
              let cameOff rolls = (SetPieces.attempts [ mira ] [ cast, rolls ]).Head.CameOff
              Expect.isFalse (cameOff [ save true ]) "saved"
              Expect.isTrue (cameOff [ save false ]) "failed the save"
              Expect.isTrue (cameOff [ save true; save false ]) "one of two failed"
          } ]

let private settleTests =
    testList
        "settle"
        [ test "the riddle holds on its own page; the knights only together, by two members" {
              let first = SetPieces.settle 2 knights [ meets mira [ riddle ] ]
              Expect.equal first.Met [ riddle, mira ] "the riddle is met"
              Expect.isFalse first.Solved "the knights still watch"
              let answered = after 4 knights first

              let one = SetPieces.settle 2 answered [ meets mira [ left ] ]
              Expect.isEmpty one.Met "one knight alone does not hold"
              Expect.equal one.Slipped [ left ] "it looks back"
              Expect.isFalse one.Raised "a slip is not a wrong try"

              let alone = SetPieces.settle 2 answered [ meets mira [ left; right ] ]
              Expect.isEmpty alone.Met "one member cannot do both"

              let both = SetPieces.settle 2 answered [ meets mira [ left ]; meets bram [ right ] ]
              Expect.equal both.Met [ left, mira; right, bram ] "both at once, by two"
              Expect.isTrue both.Solved "the way opens"
          }

          test "code finds the sharing that works when a member met both" {
              let both = SetPieces.settle 2 knights [ meets mira [ left; right ]; meets bram [ left ] ]
              Expect.equal both.Met [ left, bram; right, mira ] "Mira is credited with the right knight"
          }

          test "with one member alive the different-members rule lapses, the same page does not" {
              let both = SetPieces.settle 1 knights [ meets mira [ left; right ] ]
              Expect.equal both.Met [ left, mira; right, mira ] "she may do both"
              Expect.isEmpty (SetPieces.settle 1 knights [ meets mira [ left ] ]).Met "but on one page"
          }

          test "wrong tries raise the alarm one step a page and wake the guards on the last" {
              let page = SetPieces.settle 2 knights [ tried mira; tried bram ]
              Expect.isTrue page.Raised "raised"
              Expect.isFalse (SetPieces.settle 2 knights [ idle mira ]).Raised "looking costs nothing"

              let pieces =
                  List.scan
                      (fun piece page -> after page piece (SetPieces.settle 2 piece [ tried mira ]))
                      knights
                      [ 1..6 ]

              Expect.equal (pieces |> List.map _.Raised) [ 0; 1; 2; 3; 4; 4; 4 ] "one a page, then no more"
              Expect.isTrue (SetPieces.settle 2 pieces[3] [ tried mira ]).Woke "the fourth wakes them"
              Expect.isTrue (SetPieces.woken pieces[4]) "awake"

              let late = SetPieces.settle 2 pieces[4] [ meets mira [ riddle ] ]
              Expect.isEmpty late.Met "nothing is judged once they are awake"
          } ]

/// Random answers for three members over the knights with some state already.
let private pages =
    gen {
        let members = [ mira; bram; CharacterId "ysolde" ]
        let someParts = Gen.subListOf [ riddle; left; right ]

        let! verdicts =
            members
            |> List.map (fun who ->
                gen {
                    let! parts = someParts
                    let! wasTried = Gen.elements [ true; false ]

                    return
                        ({ By = who
                           Meets = parts
                           Tried = parts.IsEmpty && wasTried }
                        : SetPieces.Verdict)
                })
            |> Gen.collectToList id

        return verdicts
    }

let private story = Gen.listOfLength 6 pages

let private propertyTests =
    testList
        "properties"
        [ testCase
              "over random stories the teams hold, marks are never lost and the alarm is one step a page"
              (fun () ->
                  Prop.forAll (Arb.fromGen (Gen.zip (Gen.elements [ 1; 2; 3 ]) story)) (fun (living, verdicts) ->
                      verdicts
                      |> List.indexed
                      |> List.fold
                          (fun (piece, sound) (page, answers) ->
                              let settled = SetPieces.settle living piece answers
                              let next = after page piece settled
                              let part key = next.Parts |> List.find (fun part -> part.Key = key)

                              let together =
                                  (part left).Met |> Option.map _.Page = ((part right).Met |> Option.map _.Page)

                              let different =
                                  living < 2
                                  || (part left).Met.IsNone
                                  || (part left).Met |> Option.map _.By <> ((part right).Met |> Option.map _.By)

                              let kept =
                                  List.zip piece.Parts next.Parts
                                  |> List.forall (fun (old, now) -> old.Met.IsNone || old.Met = now.Met)

                              let earned =
                                  settled.Met
                                  |> List.forall (fun (key, who) ->
                                      answers
                                      |> List.exists (fun answer ->
                                          answer.By = who && List.contains key answer.Meets))

                              let step = next.Raised - piece.Raised

                              let still = SetPieces.playable piece || next = piece

                              next,
                              sound && together && different && kept && earned && still && (step = 0 || step = 1))
                          (knights, true)
                      |> snd)
                  |> Check.QuickThrowOnFailure)

          testCase "no larger legal sharing is missed: two members who met both always win both knights" (fun () ->
              Prop.forAll (Arb.fromGen pages) (fun answers ->
                  let met key who =
                      answers |> List.exists (fun answer -> answer.By = who && List.contains key answer.Meets)

                  let members = answers |> List.map _.By

                  let possible =
                      List.allPairs members members
                      |> List.exists (fun (first, second) -> first <> second && met left first && met right second)

                  let marked = SetPieces.settle 3 knights answers |> _.Met |> List.map fst
                  List.contains left marked = possible && List.contains right marked = possible)
              |> Check.QuickThrowOnFailure) ]

let private problemTests =
    testList
        "problems"
        [ test "both fixtures pass; each rule refuses" {
              Expect.isEmpty (SetPieces.problems 2 knights) "the knights"
              Expect.isEmpty (SetPieces.problems 2 SetPieceFixtures.choir) "the choir"

              let refused what piece = Expect.isNonEmpty (SetPieces.problems 2 piece) what
              Expect.isNonEmpty (SetPieces.problems 1 knights) "a party of one"
              refused "no guards" { knights with Guards = [] }
              refused "a short alarm" { knights with Alarm = [ "they wake" ] }
              refused "no parts" { knights with Parts = [] }

              refused
                  "an unknown part"
                  { knights with
                      Teams = [ SamePage [ left; PartKey "door" ] ] }

              let telling =
                  { knights with
                      Parts =
                          knights.Parts
                          |> List.map (fun part ->
                              { part with
                                  Hint =
                                      { part.Hint with
                                          Lesson = "It is a Shadow, of course." } }) }

              refused "a hint with the answer" telling
          } ]

let private hintTests =
    testList
        "hints"
        [ test "one hint at a time, for the first unmet part, and the next once it is earned" {
              let hall = LocationId "hall"
              let first = SetPieces.withHint hall knights DmNotebook.Empty
              Expect.equal (first.Secrets |> List.map _.Truth) [ knights.Parts[0].Hint.Lesson ] "the riddle's"
              Expect.equal first.Secrets.Head.Clues.Head.Site (AtPlace hall) "found in the hall"
              Expect.equal (SetPieces.withHint hall knights first) first "no second while one is open"

              let earned =
                  { first with
                      Secrets = first.Secrets |> List.map (fun secret -> { secret with EarnedOn = Some 5 }) }

              let second = SetPieces.withHint hall knights earned

              Expect.equal
                  (second.Secrets |> List.last |> _.Truth)
                  knights.Parts[1].Hint.Lesson
                  "then the left knight's"
          } ]

[<Tests>]
let tests = testList "set pieces" [ attemptTests; settleTests; propertyTests; problemTests; hintTests ]
