/// `images label` (#114): which questions the label page asks, the page itself, the answers it saves, and the local
/// server end to end (page, picture, save, finish) into a file `images calibrate` reads.
module RPGGen.Eval.Tests.PortraitLabelsTests

open System
open System.IO
open System.Net
open System.Net.Http
open System.Text
open Expecto
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Eval.Vision
open RPGGen.Eval.PortraitLabels

let private shown (image: string) (page: int option) (who: string) (attribute: string) (control: bool) =
    { Scenario = "s"
      Story = "s"
      Image = image
      Page = page
      Character = Some who
      Name = Some(if who = "mira" then "Mira" else "Bram")
      Attribute = Some attribute
      Control = control
      Kind = Shown
      Asked = []
      Answers = [] }

/// Mira's portrait with her own questions and Bram's as its controls; one page question that is never asked here.
let private questions =
    [ shown "portraits/mira.png" None "mira" "freckles" false
      shown "portraits/mira.png" None "mira" "green cloak" false
      shown "portraits/mira.png" None "mira" "scar across her chin" false
      { shown "portraits/mira.png" None "bram" "" true with
          Kind = Present
          Attribute = None }
      shown "portraits/mira.png" None "bram" "silver pendant" true
      shown "portraits/mira.png" None "bram" "shield" true
      shown "portraits/mira.png" None "bram" "short red hair" true
      shown "pages/1.png" (Some 1) "mira" "green cloak" false ]

let private item (attribute: string) (answer: string) =
    { Run = "run-1"
      Scenario = "s"
      Story = "s"
      Image = "portraits/mira.png"
      Character = "mira"
      Name = "Mira"
      Attribute = attribute
      Answer = answer
      Control = None }

let private temporary () =
    let folder = Path.Combine(Path.GetTempPath(), $"rpggen-labels-{Guid.NewGuid():N}")
    Directory.CreateDirectory folder |> ignore
    folder

[<Tests>]
let tests =
    testList
        "portrait labels"
        [ test
              "the questions: portrait-only on portraits, answered ones left out, controls marked and named as the portrait" {
              let frozen = [ item "freckles" "yes"; item "scar across her chin" "unsure" ]
              let asked = labelQuestions "run-1" false questions frozen

              Expect.equal
                  (asked |> List.map (fun question -> question.Item.Attribute) |> List.sort)
                  [ "scar across her chin"; "silver pendant" ]
                  "freckles answered yes; the cloak is a page attribute; the shield is not portrait-only; hair is no control"

              let control = asked |> List.find (fun question -> question.Item.Attribute = "silver pendant")
              Expect.equal control.Item.Control (Some true) "the control is marked"
              Expect.equal control.Item.Character "bram" "it is Bram's attribute, as the judge's control question"
              Expect.equal control.Owner "Mira" "but asked about the portrait's own figure"

              let own = asked |> List.find (fun question -> question.Item.Attribute = "scar across her chin")
              Expect.equal own.Item.Control None "own questions are not controls"
              Expect.isTrue (asked |> List.forall (fun question -> question.Item.Answer = "")) "unanswered"
              Expect.equal (labelQuestions "run-1" false questions frozen) asked "a fixed order"
              Expect.isFalse (fairControl "braided auburn beard-locks") "beards, hair and eyes are never controls"
              Expect.isTrue (fairControl "mace at her hip") "things and marks are"

              Expect.equal
                  (labelQuestions "run-1" true questions frozen
                   |> List.map (fun question -> question.Item.Attribute)
                   |> List.sort)
                  [ "green cloak"; "scar across her chin"; "silver pendant" ]
                  "--all: every attribute on the portrait, never a page"

              Expect.equal
                  (labelQuestions "other-run" false questions frozen |> List.length)
                  3
                  "another run's answers leave nothing out"
          }

          test "the page: every question, the portrait's name, no judge answer and no control mark" {
              let asked =
                  labelQuestions "run-1" false questions []
                  @ [ { Item = item "</script><b>" ""
                        Owner = "Mira" } ]

              let html =
                  page "Portrait labels: run-1" "C:/x/labels.json" (Some(pageNoTarget asked)) asked (fun index ->
                      $"/image/{index}")

              for question in asked do
                  if not (question.Item.Attribute.Contains "<") then
                      Expect.stringContains html question.Item.Attribute question.Item.Attribute

              Expect.stringContains html "\"Owner\":\"Mira\"" "named as the portrait's figure"
              Expect.isFalse (html.Contains "Bram") "the control's character is not on the page"
              Expect.isFalse (html.Contains "\"Control\"") "nor which questions are controls"
              Expect.stringContains html "/image/0" "pictures from the server"
              Expect.isFalse (html.Contains "</script><b>") "an attribute cannot end the script"
              Expect.stringContains html "aim for" "the running no count"
          }

          test "saving: answers in order, checked, resumed, other runs kept" {
              let asked = labelQuestions "run-1" false questions []

              Expect.isError (applyAnswers asked [ "yes" ]) "one answer per question"
              Expect.isError (applyAnswers asked (asked |> List.map (fun _ -> "maybe"))) "yes, no, unsure or empty"

              let posted = asked |> List.mapi (fun index _ -> if index = 0 then " YES " else "")

              match applyAnswers asked posted with
              | Error error -> failwith error
              | Ok items ->
                  Expect.equal (items |> List.map _.Answer) [ "yes"; ""; "" ] "normalised, in order"

                  Expect.equal
                      (withSaved items asked |> List.map _.Item.Answer)
                      [ "yes"; ""; "" ]
                      "a reopened page shows the saved answers"

                  let other = { item "hat" "no" with Run = "run-0" }

                  Expect.equal
                      (fileItems [ other; item "freckles" "no" ] items)
                      (other :: items)
                      "other runs kept; the page's own question replaced"

              // Labelled with --all, then the shorter page saved: the --all answers it does not ask stay.
              let every = labelQuestions "run-1" true questions []
              let cloak = every |> List.map _.Item |> List.find (fun item -> item.Attribute = "green cloak")
              let earlier = [ { cloak with Answer = "no" } ]

              match applyAnswers asked (asked |> List.map (fun _ -> "")) with
              | Error error -> failwith error
              | Ok blank ->
                  let written = fileItems earlier blank

                  Expect.equal
                      (written |> List.filter (fun item -> item.Attribute = "green cloak") |> List.map _.Answer)
                      [ "no" ]
                      "an answer the page does not ask is kept"

                  Expect.equal written.Length (asked.Length + 1) "once each"
          }

          test "the no count: the page aims for 15 plus its controls; the exit line counts real ones" {
              let asked = labelQuestions "run-1" false questions []
              Expect.equal (pageNoTarget asked) 16 "15 and the one control"

              let html = page "t" "f" (Some(pageNoTarget asked)) asked (fun index -> $"/image/{index}")
              Expect.stringContains html "\"NoTarget\":16" "on the page, without saying which is the control"

              match applyAnswers asked (asked |> List.map (fun _ -> "no")) with
              | Error error -> failwith error
              | Ok items ->
                  Expect.equal (noCount items) 2 "the control's no does not count"
                  let line = exitSummary items
                  Expect.stringContains line "\"no\" answers that count: 2 (15 needed)" "the exit line"
                  Expect.stringContains line "controls: yes on 0 of 1" "and the labeller on the controls"
          }

          testTask "the server: page, picture, save on every answer, finish; calibrate reads the file" {
              let root = temporary ()
              let file = Images.portraitLabelsFile root
              let picture = Path.Combine(root, "mira.png")
              let bytes = [| 0x89uy; 0x50uy; 0x4Euy; 0x47uy; 7uy |]
              File.WriteAllBytes(picture, bytes)
              let asked = labelQuestions "run-1" false questions []

              try
                  match listen defaultPort with
                  | Error error -> failwith error
                  | Ok(listener, port) ->
                      let serving =
                          serve
                              listener
                              "Portrait labels: run-1"
                              file
                              "run-1"
                              (Some(pageNoTarget asked))
                              asked
                              (fun _ -> picture)

                      let http = new HttpClient(BaseAddress = Uri $"http://127.0.0.1:{port}/")

                      let! html = http.GetStringAsync "/"
                      Expect.stringContains html "Portrait labels: run-1" "the page"
                      let! image = http.GetByteArrayAsync "/image/0"
                      Expect.equal image bytes "the portrait"
                      let! (missing: HttpResponseMessage) = http.GetAsync "/image/9"
                      Expect.equal missing.StatusCode HttpStatusCode.NotFound "only the run's portraits"

                      let json (text: string) = new StringContent(text, Encoding.UTF8, "application/json")

                      let! (plain: HttpResponseMessage) =
                          http.PostAsync("/answers", new StringContent("[]", Encoding.UTF8, "text/plain"))

                      Expect.equal plain.StatusCode HttpStatusCode.NotFound "JSON only"
                      let! (wrong: HttpResponseMessage) = http.PostAsync("/answers", json "[\"yes\"]")
                      Expect.equal wrong.StatusCode HttpStatusCode.BadRequest "one answer per question"

                      let answers =
                          asked |> List.map (fun question -> if question.Item.Control.IsSome then "no" else "yes")

                      let! (saved: HttpResponseMessage) = http.PostAsync("/answers", json (Json.serialize answers))
                      Expect.equal saved.StatusCode HttpStatusCode.OK "saved"

                      match readItems file with
                      | Error error -> failwith error
                      | Ok items ->
                          Expect.equal (items |> List.map _.Answer) answers "the answers, in the calibration shape"

                      let! reopened = http.GetStringAsync "/"
                      Expect.stringContains reopened "\"Answer\":\"yes\"" "a reopened page shows them"

                      let! _ = http.PostAsync("/done", json "{}")
                      let! code = serving
                      Expect.equal code 0 "finish stops the server"
                      http.Dispose()

                      match Images.readCalibration root with
                      | Error error -> failwith error
                      | Ok merged ->
                          Expect.equal merged.Length asked.Length "calibrate reads the label file"

                          Expect.equal
                              (labellerFalseYes merged).Of
                              (asked |> List.filter (_.Item >> isControl) |> List.length)
                              "with its controls marked"
              finally
                  Directory.Delete(root, true)
          } ]
