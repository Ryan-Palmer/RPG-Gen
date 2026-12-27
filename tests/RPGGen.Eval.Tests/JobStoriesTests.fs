/// What code counts in the long stories, and the readers' sheets (#334), with no model.
module RPGGen.Eval.Tests.JobStoriesTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private file name = Path.Combine(Context.repoRoot, "evals", "side-quests", name + ".json")
let private template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page

/// A spent town: page 0 deals its two jobs, page 1 offers them, and page 2 is the first with one open.
let private pages =
    lazy
        (let set = JobSamples.load (file "places-blind2")
         let situation = (SideQuestSet.load (file set.Situations)).Head
         let setup = SideQuestSet.opening situation
         let world = Evolve.fold Evolve.empty setup

         let arc =
             match template.Arced with
             | Some events -> events |> List.filter _.IsArcDrafted
             | None -> []

         let page number events =
             { template with
                 Number = number
                 Input = $"line-{number}"
                 Narration = $"words-{number}"
                 Events = events
                 Plotted = None
                 Arced = None
                 Chronicle = None }

         let dealt = JobDeal.dealt world 0 (Set.singleton Tables.Rows.Setting.City)
         let dealtWorld = Evolve.fold world dealt
         let hook = dealtWorld.Hooks.Head
         let taking = SideQuests.take dealtWorld 1 hook

         let quest =
             taking
             |> List.pick (function
                 | HookTaken(_, quest, _) -> Some quest
                 | _ -> None)

         let member' = world.Party.Head

         hook,
         [ page 0 (setup @ dealt @ arc)
           { page 1 [ JobTold hook.Key; GoldChanged(member', 1) ] with
               Arced = Some taking }
           page 2 [ XpGained(member', 50); GoldChanged(member', 5) ]
           page 3 [ XpGained(member', 100); QuestEnded(quest, Completed "done") ] ])

[<Tests>]
let tests =
    testList
        "long stories with jobs on offer (#334)"
        [ test "the frozen openings are six that the server could be given" {
              for name in [ "openings"; "openings-2" ] do
                  let towns = JobStories.load (file name)
                  Expect.hasLength towns 6 $"{name}: six"
                  Expect.equal (JobStories.problems towns) [] $"{name}: sound"
                  let parties = JobStories.specs towns |> List.map (fun (_, spec) -> spec.Party.Head.Name)
                  Expect.equal (parties |> List.distinct |> List.length) 3 $"{name}: three parties"

              Expect.equal (JobStories.problems (fst JobStories.smoke)) [] "and our own"
          }

          test "code counts the page each job ends on, who was there, and the XP and coin while it was open" {
              let hook, pages = pages.Value
              let counted = JobStories.count "town" pages (Some "stopped")
              Expect.equal counted.Jobs.Length JobDeal.count "both jobs"
              let job = counted.Jobs.Head
              Expect.equal (job.Title, job.Taken) (hook.Title, Some 1) "taken"
              Expect.equal job.Ended (Some(3, Completed "done", JobStories.BeforeAsker)) "in front of the asker"
              Expect.equal (job.Told, counted.Jobs[1].Told) (Some 1, None) "told by its asker"
              Expect.isNone counted.Jobs[1].Taken "the other is left"
              Expect.equal counted.OpenXp [ 2, 50 ] "not the page that ends it"
              Expect.equal counted.Coin [ 2, 5 ] "not the coin from before"
              Expect.equal (counted.Dealt |> List.map snd) [ JobDeal.count ] "one town, two jobs"
              Expect.isTrue (JobStories.dealMark [ counted ]).Passed "no more than two"

              let over =
                  { counted with
                      Dealt = [ "town", JobDeal.count + 1 ] }

              Expect.isFalse (JobStories.dealMark [ counted; over ]).Passed "one town over"
              Expect.exists (JobStories.countLines counted) _.Contains("FAILED TURN: stopped") "a failed turn is said"
          }

          test "the readers' story holds no secret; the facts do, and the player is told their open quest" {
              let hook, pages = pages.Value
              let place = hook.Place.Value
              let story, facts = JobStories.storySheet "town" pages, JobStories.factSheet "town" pages
              Expect.stringContains story $"[The party took the job \"{hook.Title}\"]" "taken"
              Expect.stringContains story $"[The game ended the job \"{hook.Title}\"" "ended"
              Expect.isFalse (story.Contains place.Really) "no secret"
              Expect.stringContains facts place.Really "what is so"
              let note = JobStories.botNote (Evolve.ofPages (List.truncate 3 pages))
              Expect.stringContains note hook.Goal "the open job"
              Expect.isFalse (note.Contains place.Really) "no secret"
          } ]
