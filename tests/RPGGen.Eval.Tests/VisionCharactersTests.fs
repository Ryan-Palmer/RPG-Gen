/// The image report's per-character rows and the page attributes missed most often (docs/evals.md § 3).
module RPGGen.Eval.Tests.VisionCharactersTests

open Expecto
open RPGGen.Eval
open RPGGen.Eval.Vision

let private question (kind: Kind) (character: string) (page: int option) (attribute: string option) =
    { Scenario = "s"
      Story = "s"
      Image =
        match page with
        | Some number -> $"pages/{number}.png"
        | None -> $"portraits/{character}.png"
      Page = page
      Character = Some character
      Name = Some(if character = "mira" then "Mira" else "Bram")
      Attribute = attribute
      Control = false
      Kind = kind
      Asked = []
      Answers = [] }

let private yes = { P = Some 0.9; Count = None }
let private no = { P = Some 0.1; Count = None }

let private shown character page attribute = question Shown character page (Some attribute)

let private present character page = question Present character page None

/// Mira: portrait 2/2; page 1 recognisable (present, 1 of 2 attributes), page 2 not (absent). Bram: page 1 only, 0/1.
/// A control question and a Figures question are left out.
let private answers =
    [ shown "mira" None "red cloak", yes
      shown "mira" None "freckles", yes
      { shown "mira" None "silver pendant" with
          Control = true },
      no
      present "mira" (Some 1), yes
      shown "mira" (Some 1) "red cloak", yes
      shown "mira" (Some 1) "freckles", no
      present "mira" (Some 2), no
      shown "mira" (Some 2) "red cloak", yes
      shown "mira" (Some 2) "freckles", no
      question Figures "mira" (Some 2) None, no
      present "bram" (Some 1), yes
      shown "bram" (Some 1) "axe", no ]

let private pair (ratio: Stats.Ratio) = ratio.Hits, ratio.Of

[<Tests>]
let tests =
    testList
        "vision characters"
        [ test "one row per story and character: portrait, pages and recognisable slots" {
              let rows = characters answers
              Expect.equal (rows |> List.map _.Character) [ "bram"; "mira" ] "sorted by story, then character"
              let bram, mira = rows[0], rows[1]
              Expect.equal mira.Name "Mira" "name"
              Expect.equal mira.Attributes [ "red cloak"; "freckles" ] "distinct, no control"
              Expect.equal (pair mira.Portrait) (2, 2) "portrait checklist"
              Expect.equal (pair mira.Pages) (2, 4) "page checklist"
              Expect.equal (pair mira.Recognisable) (1, 2) "page 1 yes (half of two), page 2 no (absent)"
              Expect.equal (pair bram.Portrait) (0, 0) "no portrait asked"
              Expect.equal (pair bram.Recognisable) (0, 1) "present, but no attribute passes"
          }

          test "missed page attributes: failed at least once, most failures first, portraits and controls left out" {
              let missed = missedAttributes answers

              Expect.equal
                  (missed |> List.map (fun row -> row.Name, row.Attribute, row.Failed, row.Asked))
                  [ "Mira", "freckles", 2, 2; "Bram", "axe", 1, 1 ]
                  "red cloak always passes on pages"
          }

          test "at most 20 missed attributes" {
              let many = [ for index in 1..25 -> shown "mira" (Some 1) $"attribute {index}", no ]

              Expect.equal (missedAttributes many).Length 20 "truncated"
          } ]
