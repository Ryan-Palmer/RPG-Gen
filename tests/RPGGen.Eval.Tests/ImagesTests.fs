/// The images commands without ComfyUI or LM Studio: the frozen set, writing it as stories, and the contact sheets
/// from a run folder on disk.
module RPGGen.Eval.Tests.ImagesTests

open System
open System.IO
open System.Text.Json
open Expecto
open RPGGen.Engine
open RPGGen.Eval

let private devSet () =
    match Images.readSet (Path.Combine(Context.repoRoot, "evals", "images", "dev.jsonl")) with
    | Ok stories -> stories
    | Error error -> failwith error

let private temporary () =
    let folder = Path.Combine(Path.GetTempPath(), $"rpggen-images-{Guid.NewGuid():N}")
    Directory.CreateDirectory folder |> ignore
    folder

let private pngBytes = [| 0x89uy; 0x50uy; 0x4Euy; 0x47uy |]

[<Tests>]
let tests =
    testList
        "images"
        [ test "the frozen dev set: 8 scenarios of 13 pages, seed 1, every page after the opening has a shot" {
              let stories = devSet ()
              Expect.equal stories.Length 8 "scenarios"

              for scenario, seed, pages in stories do
                  Expect.equal seed 1 scenario
                  Expect.equal (pages |> List.map _.Number) [ 0..12 ] scenario

                  Expect.isTrue
                      (pages |> List.forall (fun page -> page.Number = 0 || page.Shot.IsSome))
                      $"{scenario} shots"
          }

          test "a scenario written as a story, with and without a reseed tag" {
              let folder = temporary ()

              try
                  let root = Store.StoriesRoot folder
                  let scenario, seed, pages = devSet () |> List.head

                  let story = Images.export root scenario seed None None pages |> Result.defaultWith failwith
                  Expect.equal story.Header.Id scenario "named after the scenario"
                  Expect.equal story.Pages pages "the pages as frozen"

                  let again = Images.export root scenario seed (Some "b") None pages |> Result.defaultWith failwith
                  Expect.equal again.Header.Id $"{scenario}-b" "tagged"

                  Expect.notEqual
                      (Illustrate.pageSeed story.Header.Id 3)
                      (Illustrate.pageSeed again.Header.Id 3)
                      "other seeds for the same page"

                  Expect.isError
                      (Images.export root scenario seed None None pages)
                      "an existing story is never overwritten"

                  let styled =
                      Images.export root scenario seed (Some "w") (Some "watercolour") pages
                      |> Result.defaultWith failwith

                  Expect.equal styled.Header.Style (Some "watercolour") "the preset is on the header"
                  Expect.equal story.Header.Style None "no preset: the bible's own style"

                  Expect.stringContains
                      (Illustrate.styleFor styled.Header.Style (RPGGen.Core.Evolve.ofPages pages).Bible)
                      "watercolour"
                      "drawn in the preset"
              finally
                  Directory.Delete(folder, true)
          }

          test "contact sheets for a run on disk: drawn and judged pages, recomputed where not drawn" {
              let folder = temporary ()

              try
                  let scenario, seed, pages = devSet () |> List.find (fun (name, _, _) -> name = "compass-shore")
                  let root = Store.StoriesRoot(Path.Combine(folder, "stories"))
                  Directory.CreateDirectory(Path.Combine(folder, "stories")) |> ignore
                  Images.export root scenario seed None None pages |> Result.defaultWith failwith |> ignore
                  let storyFolder = Store.folder root scenario

                  for relative in [ "pages/1.png"; "pages/2.png"; "portraits/mira.png"; "portraits/bram.png" ] do
                      let path = Path.Combine(storyFolder, relative)

                      Directory.CreateDirectory(
                          Path.GetDirectoryName path |> Option.ofObj |> Option.defaultValue folder
                      )
                      |> ignore

                      File.WriteAllBytes(path, pngBytes)

                  let manifest: Images.RunManifest =
                      { Set = "dev"
                        Label = "test"
                        Reseed = None
                        Style = None
                        GitCommit = "abc"
                        Created = "2026-12-09T00:00:00"
                        Stories =
                          [ {| Scenario = scenario
                               Story = scenario |} ] }

                  File.WriteAllText(
                      Path.Combine(folder, Images.manifestFile),
                      JsonSerializer.Serialize(manifest, Runner.reportOptions)
                  )

                  let drawn: ImageSheets.Drawn =
                      { Scenario = scenario
                        Story = scenario
                        Page = 1
                        Image = Some "pages/1.png"
                        Prompt = "THE DRAWN PROMPT"
                        Seed = 42UL
                        Cast =
                          Vision.castOf pages 1 |> List.map (fun character -> RPGGen.Core.Id.character character.Id)
                        Portraits = []
                        Timings = Map [ "page", 14.2 ]
                        GpuBefore = 20000
                        GpuAfter = Some 20100
                        WordsOnCpu = None
                        Error = None }

                  File.WriteAllText(Images.drawnFile folder, Json.serialize drawn + "\n")

                  let source = Images.source folder |> Result.defaultWith failwith
                  let has (relative: string) = File.Exists(Path.Combine(storyFolder, relative))
                  let questions = Vision.questions scenario scenario pages (fun _ -> None) has

                  let judged =
                      questions
                      |> List.map (fun question ->
                          Json.serialize (
                              { Repeat = 1
                                Question = question
                                P = (if question.Kind = Vision.Figures then None else Some 0.8)
                                Count = (if question.Kind = Vision.Figures then Some 2 else None)
                                Odds = []
                                Errors = []
                                Seconds = 0.2 }
                              : Vision.Judged
                          ))

                  File.WriteAllLines(Images.judgedFile folder None, judged)

                  let index = Images.writeSheets source None |> Result.defaultWith failwith
                  let indexHtml = File.ReadAllText index
                  Expect.stringContains indexHtml "compass-shore.html" "links the scenario"
                  Expect.stringContains indexHtml "CastAccurate" "the metrics"

                  let sheet = File.ReadAllText(Path.Combine(folder, "sheets", "compass-shore.html"))
                  Expect.stringContains sheet "THE DRAWN PROMPT" "page 1's prompt from drawn.jsonl"
                  Expect.stringContains sheet "page 14.2 s" "its timings"
                  Expect.stringContains sheet "recomputed" "page 2 has no drawn line"
                  Expect.stringContains sheet "../stories/compass-shore/pages/1.png" "pictures relative to the sheet"
                  Expect.stringContains sheet "small halfling woman" "Mira's checklist"
                  Expect.stringContains sheet "✓ 0.80" "the judge's answers"
                  Expect.stringContains sheet "not drawn" "pages without a picture"
              finally
                  Directory.Delete(folder, true)
          }

          test "a folder that is neither a run nor a story" {
              let folder = temporary ()

              try
                  Expect.isError (Images.source folder) "refused"
              finally
                  Directory.Delete(folder, true)
          } ]
