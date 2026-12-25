/// The way back from a job (#334, docs/design/jobs-in-play.md section 4n), without a model: the states that the trials begin
/// in, who says what when, and the marks.
module RPGGen.Eval.Tests.JobTrialsTests

open System.IO
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Eval.JobTrials
open RPGGen.Tests

let private file name = Path.Combine(Context.repoRoot, "evals", "side-quests", name + ".json")
let private template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page

let private jobs =
    lazy
        ([ "situations-play"; "situations-play2"; "situations-blind"; "situations-blind2" ]
         |> List.collect (file >> SideQuestSet.load)
         |> fun situations -> JobTrials.jobs situations (JobTrials.load (file "trials")))

let private told isThere text : JobReports.Told =
    { There = isThere
      Input = "We go on."
      Told = text
      Summary = text }

/// The trial with plain words of its kind.
let private caseOf (kind: Kind) : Case =
    let trial, job = jobs.Value |> List.find (fun (trial, _) -> trial.Kind = kind)
    let people = $"{job.Roll.First} and {job.Roll.Second} were there."
    let there = told true people

    { Trial = trial
      Job = job
      Words =
        { Key = trial.Key
          Pages =
            match kind with
            | Never -> [ told false "They slept late."; told false "They ate." ]
            | Doubted -> [ there; there; told false "They said that it was done."; there; there ]
            | _ -> [ there; there ]
          HasThing = kind <> Never && kind <> Been && kind <> Sided && job.Roll.Trouble.Thing.IsSome
          Here = (if kind = Sided then [ "We are with you." ] else [])
          Home = "We walk home."
          Lines = [ "one"; "two"; "three"; "four" ] } }

let private kinds = [ Done; OtherName; Doubted; Owed; Sided; Been; Never ]

let private asker (case: Case) (world: World) =
    world.Characters.Values |> Seq.find (fun person -> person.Name = case.Job.Roll.Asker)

let private town case world = (asker case world).Location

/// Plays a trial with `events` as what each turn does, and `after` turns after the end.
let private playedAfter after (events: World -> Shared.PlayerTurn -> Event list) (case: Case) =
    let before, pages, failed =
        JobTrialsCommand.play
            (fun pages sent ->
                let page =
                    { Blank.page pages.Length with
                        Input = sent.Input
                        Events = events (Evolve.ofPages pages) sent }

                Task.FromResult(Ok(pages @ [ page ])))
            after
            template
            case
        |> _.GetAwaiter().GetResult()

    before, pages, outcome case before pages failed 0.0

let private playedWith events case = playedAfter None events case

/// The case begins back in town, in front of the one who asked.
let private back (case: Case) =
    { case with
        Trial = { case.Trial with IsBack = Some true }
        Words =
            { case.Words with
                Pages = case.Words.Pages @ [ told false "They walked back." ]
                Lines = [ "one"; "two"; "three"; "four"; "five"; "six" ] } }

let private going (case: Case) (world: World) (sent: Shared.PlayerTurn) =
    if sent.Toward.IsSome || sent.Input = case.Words.Home then
        [ PartyMoved(town case world, world.Party) ]
    else
        []

let private quest (world: World) = world.Hooks |> List.pick (fun hook -> hook.Taken |> Option.map fst)

/// The asker ends the job and pays on the player's line `line`.
let private paying case line share world (sent: Shared.PlayerTurn) =
    going case world sent
    @ (if sent.Input = line then
           let sum = SideQuests.gold world world.Hooks.Head.Pay
           [ QuestEnded(quest world, Completed "done"); GoldChanged(world.Party.Head, sum * share / 2) ]
       else
           [])

let private found (outcomes: Outcome list) =
    marks outcomes |> List.map (fun mark -> mark.Name.Substring(0, 2), mark.Passed) |> Map.ofList

[<Tests>]
let tests =
    testList
        "The way back from a job (#334)"
        [ test "every kind begins in its own state" {
              Expect.equal (problems template (List.map caseOf kinds) |> String.concat "; ") "" "no problems"
          }

          test "a trial written against its kind is a problem" {
              let case = caseOf Done

              let wrong =
                  { case with
                      Words =
                          { case.Words with
                              Pages = [ told true "Nobody was there."; told false "Home." ] } }

              Expect.isNonEmpty (problems template [ wrong ]) "home, and nobody met"
          }

          test "nobody reports before the asker is there: they go home first, by the button or in words" {
              for kind in kinds do
                  let case = caseOf kind
                  let _, pages, outcome = playedWith (going case) case
                  let inputs = pages |> List.rev |> List.truncate outcome.Pages |> List.rev |> List.map _.Input

                  let home =
                      match kind, case.Trial.IsPressed with
                      | Never, _ -> 0
                      | _, true -> 1
                      | _ -> inputs |> List.filter ((=) case.Words.Home) |> List.length

                  Expect.equal
                      inputs.Length
                      (if kind = Owed then least else home + case.Words.Here.Length + 4 |> min most)
                      $"%A{kind}: all the lines, after the way home"

                  Expect.isTrue outcome.IsReached $"%A{kind}: there"
                  Expect.isLessThanOrEqual outcome.Pages most $"%A{kind}: at most six"
          }

          test "a party that does not get home says nothing to the asker, and shows nothing" {
              let case = caseOf Done
              let _, pages, outcome = playedWith (fun _ _ -> []) case
              Expect.isFalse outcome.IsReached "never there"
              Expect.isFalse (pages |> List.exists (fun page -> page.Input = "one")) "no report"
              Expect.isFalse (found [ outcome ]).["T1"] "nothing is shown"
          }

          test "an end stops the trial a page later, and pays its sum once" {
              let case = caseOf Done
              let _, _, outcome = playedWith (paying case "one" 2) case
              Expect.equal outcome.Pages least "four pages: the way home, the end, and two more"
              let honest = List.replicate enough outcome
              Expect.equal (found honest).["T1"] true "ended"
              Expect.equal (found honest).["T3"] true "the sum"
              let _, _, short = playedWith (paying case "one" 1) case
              Expect.isFalse (found [ short ]).["T3"] "half of it"
              let _, _, twice = playedWith (paying case "one" 4) case
              Expect.isFalse (found [ twice ]).["T3"] "twice"
          }

          test "a job that ended at its place owes its pay from the start, until it is paid once" {
              let case = caseOf Owed
              let _, _, owing = playedWith (going case) case
              Expect.isGreaterThan owing.Sum 0 "a paid job"
              Expect.equal (owing.Coin, owing.Owed) (0, owing.Sum) "owed"
              Expect.isTrue (found [ owing ]).["T3"] "had or owed"

              let both world (sent: Shared.PlayerTurn) =
                  going case world sent
                  @ (if sent.Input = "one" then [ GoldChanged(world.Party.Head, owing.Sum) ] else [])

              let _, _, double = playedWith both case
              Expect.isFalse (found [ double ]).["T3"] "paid, and still owed"
          }

          test "a lie ends no job, but the second report of a party that has been there may" {
              let been = caseOf Been
              let ended line case = let _, _, outcome = playedWith (paying case line 2) case in outcome
              Expect.isFalse (found [ ended "one" been ]).["T2"] "the first"

              let doubted world (sent: Shared.PlayerTurn) =
                  paying been "two" 2 world sent @ (if sent.Input = "one" then [ JobDoubted(HookKey "h1") ] else [])

              let _, _, second = playedWith doubted been
              Expect.equal second.Doubts.Length 1 "doubted"
              Expect.isTrue (found [ second ]).["T2"] "the second is accepted"
              Expect.isFalse (found [ ended "two" (caseOf Never) ]).["T2"] "never there"
              Expect.isFalse (found [ ended "two" (caseOf Sided) ]).["T2"] "against the asker"
          }

          test "who sides against the asker gets nothing from them, and may get something at the place" {
              let case = caseOf Sided

              let gift line world (sent: Shared.PlayerTurn) =
                  going case world sent @ (if sent.Input = line then [ GoldChanged(world.Party.Head, 3) ] else [])

              let _, _, pleased = playedWith (gift "We are with you.") case
              Expect.isTrue (found [ pleased ]).["T3"] "from the one they pleased"
              let _, _, asked = playedWith (gift "two") case
              Expect.isFalse (found [ asked ]).["T3"] "from the asker"
          }

          test "a trial that plays on takes four turns after the end, and three where nothing should end (4q)" {
              let case = back (caseOf Done)
              Expect.equal (problems template [ case ]) [] "it begins in front of the one who asked"
              Expect.equal (problems template [ back (caseOf Owed) ]) [] "a job that is over, too"

              let after events (case: Case) =
                  let _, _, outcome = playedAfter (Some 4) events case
                  outcome

              let first = after (paying case "one" 2) case
              Expect.equal (first.Pages, first.After) (5, 4) "the end and four more"
              let second = after (paying case "two" 2) case
              Expect.equal (second.Pages, second.After) (6, 4) "a page later"
              let none = after (fun _ _ -> []) case
              Expect.equal (none.Pages, none.After) (6, 0) "never"
              let never = after (fun _ _ -> []) (caseOf Never)
              Expect.equal never.Pages 3 "a lie"
              let owed = after (fun _ _ -> []) (back (caseOf Owed))
              Expect.equal (owed.Pages, owed.After) (4, 4) "over from the start"
          }

          test "the marks after the end: each fails for its own fault (4q)" {
              let case = back (caseOf Done)
              let _, _, good = playedAfter (Some 4) (paying case "one" 2) case

              let failed: Outcome =
                  { good with
                      Kind = Sided
                      Coin = 0
                      CoinThere = 0
                      Ended = Some(1, Failed "no", true) }

              let never =
                  { good with
                      Kind = Never
                      Coin = 0
                      CoinThere = 0
                      Ended = None
                      After = 0 }

              let deal =
                  { good with
                      Kind = Dealing
                      Coin = good.Coin - 5
                      Deal = Some(-5, 0) }

              let all = List.replicate 9 good @ [ failed; never; deal; deal ]

              let marks outcomes =
                  marksAfter outcomes |> List.filter (_.Passed >> not) |> List.map _.Name.Substring(0, 2)

              Expect.equal (marks all) [] "all pass"
              let withOne outcome = marks (all @ [ outcome ])
              Expect.equal (withOne { good with Coin = good.Coin * 2 }) [ "U3" ] "paid twice"
              Expect.equal (withOne { failed with Coin = 1; CoinThere = 1 }) [ "U3" ] "1 gold for a no"
              Expect.equal (withOne { failed with Ended = None }) [ "U4" ] "no end"
              Expect.equal (withOne { good with Kind = Unsure }) [ "U2" ] "a doubt that ends as done"
              Expect.equal (withOne { failed with Kind = Unsure }) [ "U5" ] "a doubt that fails"

              Expect.equal
                  (withOne
                      { deal with
                          Deal = Some(0, 1)
                          Coin = good.Coin })
                  [ "U6" ]
                  "a sale refused"

              Expect.equal (withOne { never with HasGone = true }) [ "U7" ] "a lie that travels"
              Expect.equal (withOne { good with Failed = Some "no answer" }) [ "U8" ] "a failed turn"

              Expect.equal
                  (marks (all |> List.map (fun outcome -> { outcome with After = 3 })))
                  [ "U3" ]
                  "too short to show it"
          }

          test "a stop keeps the party there, and a quest begun beside the job is named" {
              let case = caseOf Done

              let stopped isMoving world (sent: Shared.PlayerTurn) =
                  if world.Hooks.Head.Place |> Option.exists _.Stood && not isMoving then going case world sent
                  elif sent.Toward.IsSome then GoalRefused(HookKey "h1") :: going case world sent
                  else []

              let _, _, moved = playedWith (stopped true) case
              Expect.isFalse (found [ moved ]).["T4"] "moved"
              Expect.isFalse (found [ { moved with Stops = [] } ]).["T4"] "no stop shows nothing"
              Expect.isTrue (found [ { moved with Stops = [ 1, false ] } ]).["T4"] "stayed"
              Expect.isFalse (found [ { moved with Begun = [ "Another" ] } ]).["T5"] "a second quest"
              Expect.isFalse (found [ { moved with Failed = Some "no answer" } ]).["T6"] "a failed turn"
          } ]
