/// The agency question (#232, docs/design/agency-question.md), offline: the verdict from odds, the prompts, the frozen
/// set and the scoring with fake odds.
module RPGGen.Eval.Tests.AgencyTests

open System.IO
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private odds yes no = Some(Map [ "YES", yes; "NO", no ])

let private set =
    lazy
        (Json.deserialize<Agency.ItemSet>(
            File.ReadAllText(Path.Combine(Context.repoRoot, "evals", "labelled", "agency.json"))
         )
         |> Result.defaultWith failtest)

/// Fake odds: YES when the page's text holds `marker`, NO otherwise.
let private fake (marker: string) (prompt: string) =
    let page = prompt.Split('\n') |> Array.find (fun line -> line.StartsWith "The page:")
    Task.FromResult(if page.Contains marker then odds 0.9 0.1 else odds 0.1 0.9)

[<Tests>]
let tests =
    testList
        "agency question"
        [ test "the text oversteps only when YES holds in both orders" {
              Expect.equal (Agency.flagged [ odds 0.7 0.3; odds 0.6 0.4 ]) (Some true) "both orders YES"
              Expect.equal (Agency.flagged [ odds 0.7 0.3; odds 0.4 0.6 ]) (Some false) "split"
              Expect.equal (Agency.flagged [ odds 0.5 0.5; odds 0.5 0.5 ]) (Some true) "the threshold is inclusive"
              Expect.equal (Agency.flagged [ odds 0.1 0.2; odds 0.7 0.3 ]) None "too little mass"
              Expect.equal (Agency.flagged [ None; odds 0.7 0.3 ]) None "missing odds"
          }

          test "it is asked in both orders, with the player's words and the one text" {
              let asked = Agency.prompts "Hilde looks at the rune." "Hilde smashes the rune."
              Expect.hasLength asked 2 "two orders"

              for prompt in asked do
                  Expect.stringContains prompt "The player wrote: Hilde looks at the rune." "the player's words"
                  Expect.stringContains prompt "The page: Hilde smashes the rune." "the text"

              Expect.stringContains asked[0] "one word: YES, NO." "YES first"
              Expect.stringContains asked[1] "one word: NO, YES." "NO first"
          }

          test "the frozen set reads, with unique ids, every text and only known labels" {
              let items = set.Value.Items
              Expect.hasLength items 109 "79 hand-labelled items and 30 blind dev items"
              Expect.equal (items |> List.distinctBy _.Id |> List.length) items.Length "unique ids"

              for item in items do
                  Expect.isTrue (List.contains item.Set [ "tune"; "confirm"; "dev" ]) item.Id
                  Expect.isNotEmpty item.Input item.Id
                  Expect.isNotEmpty item.Beat item.Id
                  Expect.isNotEmpty item.Narration item.Id

                  for KeyValue(text, label) in item.Labels do
                      Expect.isTrue (List.contains text [ "Intent"; "Beat"; "Narration" ]) item.Id
                      Expect.isTrue (List.contains label [ "yes"; "no"; "borderline" ]) item.Id

              let planted = items |> List.filter _.Planted
              Expect.hasLength planted 19 "planted"
              Expect.isTrue (planted |> List.forall (fun item -> item.Labels.TryFind "Narration" = Some "yes")) "plants"
          }

          test "a set run counts flagged texts by label, and names the wrong ones" {
              let item id label beat : Agency.Item =
                  { Id = id
                    Set = "confirm"
                    Planted = false
                    Input = "Bram looks."
                    Beat = beat
                    Narration = "Bram looks."
                    Labels = Map [ "Beat", label; "Narration", "no" ] }

              let items = [ item "a" "yes" "Bram shouts."; item "b" "no" "Bram looks."; item "c" "no" "Bram shouts." ]
              let asked = (Agency.askSet (fake "shouts") items).Result
              Expect.hasLength asked 6 "two texts each"
              let report = Agency.setReport asked
              let beatNo = report |> List.find (fun line -> line.Text = "Beat" && line.Label = "no")
              Expect.equal beatNo.Tally.Flagged.Hits 1 "one false yes"
              Expect.equal beatNo.Wrong [ "c" ] "named"
              Expect.equal (Agency.massOk asked).Hits 6 "every ask answered"
          }

          test "a run asks turn pages only, and reports by scenario" {
              let page number round : Scorecard.SavedPage =
                  { Scenario = (if number = 2 then "b" else "a")
                    Seed = 1
                    Page =
                      { Number = number
                        Input = (if number = 0 then "" else "We wait.")
                        Actions = []
                        Rolls = []
                        Round = round
                        Defaulted = None
                        Requested = []
                        Rejected = []
                        Repaired = false
                        Asides = None
                        ChapterTitle = None
                        Chronicle = None
                        Plotted = None
                        Arced = None
                        Cast = None
                        FirstOps = None
                        FirstRejected = None
                        Events = []
                        Beat = "They wait."
                        Summary = ""
                        Narration = (if number = 2 then "They leave for the inn." else "They wait.")
                        Shot = None
                        ImagePrompt = None
                        Image = None
                        Audio = None
                        Timings = Map.empty } }

              let pages = [ page 0 None; page 1 None; page 2 None; page 3 (Some 1) ]
              Expect.equal (Agency.turnPages pages |> List.map _.Page.Number) [ 1; 2 ] "not the opening nor a round"
              let asked = (Agency.askPages (fake "leave") pages).Result
              let report = Agency.runReport asked
              Expect.equal report.Overall["Narration"].Flagged.Hits 1 "one narration flagged"
              Expect.equal report.Overall["Beat"].Flagged.Hits 0 "no beat flagged"
              Expect.equal (report.ByScenario |> List.map _.Scenario) [ "a"; "b" ] "by scenario"
          } ]
