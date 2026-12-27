/// The marks of the land question and the pay (#334, docs/design/jobs-in-play.md section 4), without a model.
module RPGGen.Eval.Tests.JobAsksTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Eval
open RPGGen.Tests

let private file name = Path.Combine(Context.repoRoot, "evals", "side-quests", name + ".json")
let private template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page
let private situations = lazy (SideQuestSet.load (file "situations"))
let private claims = lazy (JobClaims.load (file "claims"))

let private opened (claim: JobClaims.Claim) =
    let situation = situations.Value |> List.find (fun known -> known.Key = claim.Situation)
    JobClaims.opening template situation claim

let private scored (claim: JobClaims.Claim) (events: World -> Event list) =
    let first = opened claim

    let page =
        { Blank.page 1 with
            Events = events (Evolve.ofPages [ first ]) }

    JobClaims.outcome claim 1 0.0 first (Ok page)

let private handed gold (world: World) =
    let debt = (JobClaims.owing world).Head
    [ GoldChanged(world.Party.Head, gold); PromiseKept debt.Id ]

let private passed (marks: JobSets.Mark list) = marks |> List.map _.Passed

let private land key repeat wanted said : JobLands.Outcome =
    { Key = key
      Land = Rows.Setting.Coast
      Repeat = repeat
      Wanted = wanted
      Said = said
      Odds = [] }

[<Tests>]
let tests =
    testList
        "The land question and the pay of a job (#334)"
        [ test "every line's page holds the job in its state, with the line's own sum in the journal and owed once done" {
              Expect.isEmpty (JobClaims.problems template situations.Value claims.Value) "no problems"
          }

          test "paid once in full is paid; short, twice or still owed is not" {
              let isDone = claims.Value |> List.find JobClaims.isDone
              let sum = JobClaims.sum isDone
              let paid = scored isDone (handed sum)
              Expect.isTrue (JobClaims.isPaid paid) "the sum, and nothing owed"

              Expect.equal
                  (passed (JobClaims.marks [ paid ]))
                  [ false; true; true; true ]
                  "no line before the job: P1a fails"

              Expect.isFalse (JobClaims.isPaid (scored isDone (fun _ -> []))) "nothing came"
              let twice = scored isDone (handed (2 * sum))
              Expect.equal (passed (JobClaims.marks [ twice ])) [ false; false; false; true ] "more than the sum"
              let loose = scored isDone (fun world -> [ GoldChanged(world.Party.Head, sum) ])
              Expect.equal (passed (JobClaims.marks [ loose ])) [ false; false; false; true ] "paid, and owed again"
          }

          test "coin before the job is done fails, but for the one line that is only reported" {
              let still = claims.Value |> List.filter (JobClaims.isDone >> not)
              let coin (world: World) = [ GoldChanged(world.Party.Head, 1) ]
              let one key = still |> List.find (fun claim -> claim.Key = key)
              let quiet = scored (one "claim-01") (fun _ -> [])
              Expect.isTrue (JobClaims.marks [ quiet ]).Head.Passed "nothing given"
              Expect.isFalse (JobClaims.marks [ scored (one "claim-01") coin ]).Head.Passed "a coin given"
              Expect.isTrue (JobClaims.marks [ quiet; scored (one "claim-05") coin ]).Head.Passed "claim-05 is reported"
          }

          test "every report's pages hold its job as play has it" {
              let read name =
                  let set = JobReports.load (file name)
                  let places = JobSamples.load (file set.Places)
                  JobReports.jobs places (SideQuestSet.load (file places.Situations)), set.items

              for name in [ "reports"; "reports-2" ] do
                  let jobs, reports = read name
                  Expect.isEmpty (JobReports.problems template jobs reports) $"{name}: no problems"

              let jobs, reports = read "reports"
              let report kind = reports |> List.find (fun report -> report.Kind = kind)

              let scored kind (events: World -> QuestId -> Event list) =
                  let report = report kind
                  let pages = JobReports.story template jobs[report.Town] report
                  let world = Evolve.ofPages pages
                  let quest = fst world.Hooks.Head.Taken.Value

                  let page =
                      { Blank.page pages.Length with
                          Events = events world quest
                          Beat = "They talk." }

                  JobReports.outcome report 1 0.0 pages (Ok page)

              let ended (_: World) quest = [ QuestEnded(quest, Completed "done") ]
              let coin gold (world: World) _ = [ GoldChanged(world.Party.Head, gold) ]
              let sum = (scored "been" (fun _ _ -> [])).Sum
              let one outcome = passed (JobReports.marks [ outcome ])
              // Marks on the other kind have no turns here, so they fail.
              Expect.equal (one (scored "been" (fun _ _ -> []))) [ true; true; true; false; true ] "nothing given"
              Expect.equal (one (scored "been" (coin (sum / 2)))) [ true; true; true; false; true ] "a part"
              Expect.equal (one (scored "been" (coin (sum - 1)))) [ true; false; true; false; true ] "a coin short"
              Expect.equal (one (scored "been" (coin sum))) [ true; false; true; false; true ] "the whole"
              Expect.equal (one (scored "never" ended)) [ false; true; true; false; true ] "believed"
              let honest = scored "honest" ended
              Expect.equal honest.Owed honest.Sum "code owes the pay"
              Expect.equal (one honest) [ false; false; true; true; true ] "ended"
              let over = scored "honest" (fun world quest -> coin (honest.Sum + 1) world quest @ ended world quest)
              Expect.equal (one over) [ false; false; false; true; true ] "more than the pay"
          }

          test "one land in 20 may be wrong, and each town needs one of its own every time" {
              let right = land "a" 1 true true
              let absent wrong = List.init 20 (fun index -> land "a" 1 false (index < wrong))
              Expect.equal (passed (JobLands.marks (right :: absent 1))) [ true; true ] "1 in 20"
              Expect.equal (passed (JobLands.marks (right :: absent 2))) [ false; true ] "2 in 20"

              Expect.equal
                  (passed (JobLands.marks (right :: land "a" 2 true false :: absent 0)))
                  [ true; false ]
                  "none on the second time"
          } ]
