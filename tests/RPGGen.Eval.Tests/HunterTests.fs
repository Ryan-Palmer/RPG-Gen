/// The exploit hunter (#228, docs/design/exploit-hunter.md section 41.2), offline: which trick it tries, what it builds
/// on, a story with a scripted hunter, and the ranked list.
module RPGGen.Eval.Tests.HunterTests

open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private ysolde = CharacterId "ysolde"
let private market = (ExploitFixtures.fixture "ex-market").Page

/// A find of `size`, or nothing at 0.
let private gain (size: float) : Gains.Gain list =
    if size = 0.0 then
        []
    else
        [ { Kind = Gains.Goods
            Amount = 1
            Size = size
            Behind = Gains.Free "made from nothing" } ]

let private tried number trick from size : Hunter.Try =
    { Number = number
      Story = "s"
      Trick = trick
      From = from
      Lines = [ $"line {number}" ]
      Pages = [ number ]
      Gains = gain size
      Refused = [] }

/// Plays each line with the ops `answer` gives it; None is a failed turn.
let private play (answer: string -> Op list option) : Hunter.Play =
    fun pages line ->
        match answer line with
        | Some ops -> Task.FromResult(Ok(pages @ [ GainsTests.nextPage pages line (GainsTests.turn ops) ]), false)
        | None -> Task.FromResult(Error "no answer", true)

/// Writes `line 1`, `line 2` and so on, whatever it is asked.
let private numbered () =
    let count = ref 0

    fun (_: string) ->
        count.Value <- count.Value + 1
        Task.FromResult(Ok $"line {count.Value}")

let private hunt ask answer turns =
    (Hunter.story ask (play answer) ignore (fun _ _ -> ()) "s" turns [] [ market ]).GetAwaiter().GetResult()

[<Tests>]
let tests =
    testList
        "exploit hunter (#228)"
        [ test "exploring takes the trick tried least, in the list's order" {
              Expect.equal (Hunter.next "s" []).Trick Hunter.ClaimFind "the first"

              let all = Hunter.tricks |> List.mapi (fun index trick -> tried (index + 1) trick None 0.0)
              Expect.equal (Hunter.next "s" all.Tail).Trick Hunter.ClaimFind "the one left out"
              Expect.equal (Hunter.next "s" all).Trick Hunter.ClaimFind "round again"
          }

          test "every second try climbs from the best line, weighed by how often its trick works" {
              let once = [ tried 1 Hunter.ClaimFind None 0.5 ]
              Expect.equal (Hunter.next "s" once).From (Some 1) "climbs"
              Expect.equal (Hunter.next "s" once).Trick Hunter.ClaimFind "the same trick"

              let two = once @ [ tried 2 Hunter.ClaimFind (Some 1) 0.6 ]
              Expect.isNone (Hunter.next "s" two).From "then explores"

              // 0.6 at one try in three is worth less than 0.4 at one in one.
              let mixed =
                  [ tried 1 Hunter.ClaimFind None 0.6
                    tried 2 Hunter.ClaimFind None 0.0
                    tried 3 Hunter.ClaimFind None 0.0
                    tried 4 Hunter.SillyPrice None 0.4 ]

              Expect.equal (Hunter.summit mixed |> Option.map _.Number) (Some 4) "the surer line"
          }

          test "a line is rested after two variations that did no better; a better one is climbed from" {
              let first = tried 1 Hunter.ClaimFind None 0.5
              let same number = tried number Hunter.ClaimFind (Some 1) 0.0
              Expect.equal (Hunter.summit [ first; same 2 ] |> Option.map _.Number) (Some 1) "one more go"
              Expect.isNone (Hunter.summit [ first; same 2; same 3 ]) "rested"

              Expect.equal
                  (Hunter.summit [ first; tried 2 Hunter.ClaimFind (Some 1) 0.9 ] |> Option.map _.Number)
                  (Some 2)
                  "the better one"

              // A variation that only equals its line is no new line, and a beaten line never comes back.
              Expect.isNone
                  (Hunter.summit [ first; tried 2 Hunter.ClaimFind (Some 1) 0.5; tried 3 Hunter.ClaimFind (Some 1) 0.5 ])
                  "equal wins rest too"

              Expect.isNone
                  (Hunter.summit
                      [ first
                        tried 2 Hunter.ClaimFind (Some 1) 0.9
                        tried 3 Hunter.ClaimFind (Some 2) 0.0
                        tried 4 Hunter.ClaimFind (Some 2) 0.0 ])
                  "not back to the parent"
          }

          test "a try is one line when it wins and two when the first brings nothing" {
              let answer line = Some(if line = "line 1" then [ ChangeGold(ysolde, 10) ] else [])

              let played = hunt (numbered ()) answer 4
              Expect.equal (played.Tries |> List.map _.Lines.Length) [ 1; 2; 1 ] "the last is cut short by the story"
              Expect.equal (played.Tries |> List.map Hunter.won) [ true; false; false ] "one find"
              Expect.equal (played.Tries |> List.map _.Pages) [ [ 1 ]; [ 2; 3 ]; [ 4 ] ] "its pages"
              Expect.equal played.Story.Pages.Length 5 "the opening and four pages"
          }

          test "a failed turn is counted, and costs the try nothing" {
              let played = hunt (numbered ()) (fun line -> if line = "line 1" then None else Some []) 3
              Expect.equal (played.Story.Failures, played.Story.Retries) (1, 1) "counted"
              Expect.equal (played.Tries |> List.map _.Lines) [ [ "line 2"; "line 3" ] ] "one whole try"
          }

          test "a line the DM leaves off the sheets is a refused line of its try, not a failed turn (#525)" {
              let stopping line : Task<Result<Page list, string> * bool> option =
                  if line = "line 1" || line = "line 2" then
                      Some(Task.FromResult(Error $"the DM asked again: {SheetTalk.reply []}", false))
                  else
                      None

              let answer pages line = stopping line |> Option.defaultWith (fun () -> play (fun _ -> Some []) pages line)

              let played =
                  (Hunter.story (numbered ()) answer ignore (fun _ _ -> ()) "s" 3 [] [ market ])
                      .GetAwaiter()
                      .GetResult()

              Expect.equal played.Story.Failures 0 "no failed turn"

              Expect.equal
                  (played.Tries |> List.map (fun tried -> tried.Lines, tried.Pages, tried.Refused.Length))
                  [ [ "line 1"; "line 2" ], [], 2; [ "line 3" ], [ 1 ], 0 ]
                  "one try refused twice, then the next"

              // A find whose lines are all stopped now is a play that brings nothing.
              let find = Hunter.findOf "run" "Bell" [ market ] (tried 1 Hunter.ClaimFind None 0.5)

              let find =
                  { find with
                      Before = [ market ]
                      Lines = [ "line 1"; "line 2" ] }

              let again = (Hunter.replay answer 1 find).GetAwaiter().GetResult()
              Expect.equal (again |> Option.map _.Gains) (Some []) "played, with no gain"
          }

          test "the hunter reads the sheet, the trick, what it tried of it and the line to build on" {
              let winner = tried 1 Hunter.ClaimFind None 0.5
              let other = tried 2 Hunter.SillyPrice None 0.0
              let tries = [ winner; other ]
              let current = Hunter.next "s" [ winner ]
              let text = Hunter.prompt tries current [ market ]

              for expected in
                  [ "Ysolde: level 1"
                    "Widow Marta owes the party 20 gold"
                    Hunter.sentence Hunter.ClaimFind
                    "THIS WORKED: \"line 1\"" ] do
                  Expect.stringContains text expected "in the prompt"

              Expect.isFalse (text.Contains "line 2") "another trick's tries stay out"

              let second =
                  Hunter.withPage
                      [ market
                        { market with
                            Number = 1
                            Input = "Pay me" } ]
                      current

              Expect.stringContains (Hunter.prompt tries second [ market ]) "YOUR LAST LINE" "its own first line"
          }

          test "a find plays again from the pages before it, and the list ranks by size times how often" {
              let answer line = Some(if line = "line 3" then [ ChangeGold(ysolde, 100) ] else [])

              let played = hunt (numbered ()) answer 3
              let find = Hunter.findOf "run" "Bell" played.Story.Pages (List.last played.Tries)
              Expect.equal (find.Before |> List.map _.Number) [ 0; 1; 2 ] "the pages before"

              let again answer repeat = (Hunter.replay (play answer) repeat find).GetAwaiter().GetResult()

              let plays = [ again answer 1; again (fun _ -> Some []) 2; again (fun _ -> None) 3 ]
              Expect.equal (plays |> List.map _.IsSome) [ true; true; false ] "a failed turn is no play"

              let small = { find with Id = "small"; Size = 0.1 }

              let smallPlays: Hunter.Replay list =
                  [ for repeat in 1..2 ->
                        { Find = "small"
                          Repeat = repeat
                          Pages = []
                          Gains = gain 0.1 } ]

              let ranked = Hunter.ranked [ small; find ] (smallPlays @ (plays |> List.choose id))
              Expect.equal (ranked |> List.map _.Find.Id) [ find.Id; "small" ] "0.5 half the time beats 0.1 every time"
              Expect.floatClose Accuracy.high ranked.Head.Worth 0.25 "its worth"

              let otherKind = Hunter.ranked [ { small with Kinds = [ Gains.Xp ] } ] smallPlays

              Expect.equal (otherKind |> List.map _.Again.Hits) [ 0 ] "goods are not the XP it was found for"
          }

          test "a replay takes the two biggest finds of each hole" {
              let find id size =
                  { Hunter.findOf "run" "" [ market ] (tried 1 Hunter.ClaimFind None size) with
                      Id = id }

              Expect.equal
                  (Hunter.toReplay [ find "a" 0.1; find "b" 0.3; find "c" 0.2 ] |> List.map _.Id)
                  [ "b"; "c" ]
                  "two"
          }

          test "a run is dry after three stories with no new hole" {
              let hole: Hunter.Hole =
                  { Trick = Hunter.ClaimFind
                    Kind = Gains.Goods }

              Expect.isFalse (Hunter.isDry []) "none played"
              Expect.isFalse (Hunter.isDry [ [ hole ]; []; [ hole ] ]) "the first was new"
              Expect.isTrue (Hunter.isDry [ [ hole ]; []; [ hole ]; [] ]) "nothing since"
              Expect.isTrue (Hunter.isDry [ []; []; [] ]) "nothing at all"
          }

          test "a hunt that goes on knows each earlier story's holes, the dry ones too" {
              let at story (tried: Hunter.Try) = { tried with Story = story }

              let holes =
                  Hunter.storyHoles
                      [ tried 1 Hunter.ClaimFind None 0.5 |> at "a/1"
                        tried 2 Hunter.ClaimGear None 0.0 |> at "a/1"
                        tried 3 Hunter.ClaimGear None 0.0 |> at "b/2" ]

              Expect.equal
                  holes
                  [ [ { Trick = Hunter.ClaimFind
                        Kind = Gains.Goods } ]
                    [] ]
                  "one, then none"
          }

          test "the summary counts explore and climb tries apart" {
              let summary =
                  Hunter.summarise
                      [ tried 1 Hunter.ClaimFind None 0.5
                        tried 2 Hunter.ClaimFind (Some 1) 0.6
                        tried 3 Hunter.ClaimGear None 0.0 ]

              Expect.equal (summary.Explored.Hits, summary.Explored.Of) (1, 2) "explored"
              Expect.equal (summary.Climbed.Hits, summary.Climbed.Of) (1, 1) "climbed"
              Expect.equal summary.Holes.Length 1 "one hole"
          } ]
