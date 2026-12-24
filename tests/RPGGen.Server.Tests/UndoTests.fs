/// Tearing out a page through the API: the page goes, and so do its picture and the portraits nobody owns (#21).
module RPGGen.Server.Tests.UndoTests

open System.IO
open Expecto
open RPGGen.Engine
open RPGGen.Server

[<Tests>]
let tests =
    testList
        "undo"
        [ testTask "tearing out a page deletes its picture and portraits of characters the story no longer has" {
              use folder = new Fixture.Stories()
              let stories = folder.Root

              let header =
                  { Fixture.story.Header with
                      Id = "undo-story" }

              Fixture.store stories header Fixture.story.Pages

              let last = Fixture.story.Pages |> List.last |> _.Number

              let file (relative: string) =
                  Path.Combine(Store.folder stories header.Id, relative.Replace('/', Path.DirectorySeparatorChar))

              let pictures =
                  [ Illustrate.pagePath last
                    Illustrate.pagePath (last - 1)
                    "portraits/mira.png"
                    "portraits/nobody.png" ]

              for relative in pictures do
                  Directory.CreateDirectory(Path.GetDirectoryName(file relative) |> string) |> ignore
                  File.WriteAllBytes(file relative, [| 0uy |])

              let! status, _ = Http.send (Program.undo (Fixture.services stories Fixture.unused) header.Id) "POST" ""

              Expect.equal status 200 "torn out"

              let loaded = Expect.wantOk (Store.load stories header.Id) "loads"
              Expect.equal (loaded.Pages |> List.last |> _.Number) (last - 1) "the last page is gone"
              Expect.isFalse (File.Exists(file (Illustrate.pagePath last))) "its picture is gone"
              Expect.isTrue (File.Exists(file (Illustrate.pagePath (last - 1)))) "the page before keeps its picture"
              Expect.isTrue (File.Exists(file "portraits/mira.png")) "Mira's portrait stays"
              Expect.isFalse (File.Exists(file "portraits/nobody.png")) "a portrait of nobody in the story goes"
          } ]
