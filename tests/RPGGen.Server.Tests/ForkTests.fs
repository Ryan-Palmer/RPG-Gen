/// Forking a story through the API: a new story holding the pages up to the chosen one, with the pictures they use (#36).
module RPGGen.Server.Tests.ForkTests

open System
open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

/// POST the fork route's handler with `body`: the status and the reply's text.
let private post stories id body = Http.send (Program.fork (Fixture.services stories Fixture.unused) id) "POST" body

[<Tests>]
let tests =
    testList
        "fork"
        [ test "a fork copies the portraits of the looks up to its page, not later ones (#44)" {
              use folder = new Fixture.Stories()
              let stories = folder.Root

              let header =
                  { Fixture.story.Header with
                      Id = "looks-parent" }

              let last = List.last Fixture.story.Pages

              let scarPage =
                  { last with
                      Number = last.Number + 1
                      Events =
                          [ DescriptionUpdated(EntityRef.Character(CharacterId "mira"), "a fresh scar across her cheek") ] }

              let pages = Fixture.story.Pages @ [ scarPage ]
              let scarred = Portraits.paths pages |> Map.find (CharacterId "mira") |> List.item 1

              let file (id: string) (relative: string) =
                  Path.Combine(Store.folder stories id, relative.Replace('/', Path.DirectorySeparatorChar))

              Fixture.store stories header pages

              for relative in [ "portraits/mira.png"; scarred ] do
                  Directory.CreateDirectory(Path.GetDirectoryName(file header.Id relative) |> string) |> ignore
                  File.WriteAllBytes(file header.Id relative, [| 1uy |])

              let before =
                  Expect.wantOk (Store.fork stories header.Id last.Number 2UL DateTimeOffset.UnixEpoch) "forked before"

              Expect.isTrue (File.Exists(file before.Id "portraits/mira.png")) "the first look"
              Expect.isFalse (File.Exists(file before.Id scarred)) "not the later look"

              let after =
                  Expect.wantOk
                      (Store.fork stories header.Id scarPage.Number 3UL DateTimeOffset.UnixEpoch)
                      "forked after"

              Expect.isTrue (File.Exists(file after.Id scarred)) "the later look too"
              Expect.isTrue (File.Exists(file after.Id "portraits/mira.png")) "and the first"
          }

          test "a fork keeps its parent's art style preset and difficulty, and an old story's none (#10, #154)" {
              use folder = new Fixture.Stories()
              let stories = folder.Root

              for id, style, difficulty in
                  [ "styled-parent", Some "ink-and-wash", Some StoryDifficulty.Gentle; "plain-parent", None, None ] do
                  let header =
                      { Fixture.story.Header with
                          Id = id
                          Style = style
                          Difficulty = difficulty }

                  Fixture.store stories header Fixture.story.Pages

                  let forked = Expect.wantOk (Store.fork stories id 0 2UL DateTimeOffset.UnixEpoch) "forked"
                  Expect.equal forked.Style style $"{id}: the parent's style"
                  Expect.equal (Expect.wantOk (Store.load stories forked.Id) "loaded").Header.Style style "stored"
                  Expect.equal forked.Difficulty difficulty $"{id}: the parent's difficulty"
          }

          testTask "POST fork copies the pages up to the chosen one with their pictures and portraits" {
              use folder = new Fixture.Stories()
              let stories = folder.Root

              let header =
                  { Fixture.story.Header with
                      Id = "fork-parent" }

              Fixture.store stories header Fixture.story.Pages

              let file (id: string) (relative: string) =
                  Path.Combine(Store.folder stories id, relative.Replace('/', Path.DirectorySeparatorChar))

              for relative in
                  [ Illustrate.pagePath 0
                    Illustrate.pagePath 1
                    Illustrate.pagePath 3
                    "portraits/mira.png"
                    "portraits/nobody.png"
                    Illustrate.coverPath ] do
                  Directory.CreateDirectory(Path.GetDirectoryName(file header.Id relative) |> string) |> ignore
                  // A whole PNG's first and last bytes: only a whole cover counts as drawn (#240).
                  File.WriteAllBytes(
                      file header.Id relative,
                      [| 0x89uy
                         0x50uy
                         0x4Euy
                         0x47uy
                         0x0Duy
                         0x0Auy
                         0x1Auy
                         0x0Auy
                         0uy
                         0uy
                         0uy
                         0uy
                         0x49uy
                         0x45uy
                         0x4Euy
                         0x44uy
                         0xAEuy
                         0x42uy
                         0x60uy
                         0x82uy |]
                  )

              let pictures =
                  [ Illustrate.pagePath 0; Illustrate.pagePath 1; Illustrate.pagePath 3 ]
                  |> List.mapi (fun index image ->
                      { Store.Number = [ 0; 1; 3 ][index]
                        Store.Image = image
                        Store.ImagePrompt = "p"
                        Store.Timings = Map.empty })

              for picture in pictures do
                  Expect.isOk (Store.appendPicture stories header.Id picture) "recorded"

              let! status, reply = post stories header.Id """{"Page":1}"""
              Expect.equal status 201 $"created: {reply}"
              Expect.stringContains reply "another telling" "the new header"

              let forked = Store.list stories |> List.find (fun other -> other.Id <> header.Id)
              Expect.equal forked.Parent (Some { Story = header.Id; Page = 1 }) "linked"
              let child = Expect.wantOk (Store.load stories forked.Id) "loads"
              Expect.equal (child.Pages |> List.map _.Number) [ 0; 1 ] "pages 0..1"
              Expect.isTrue (File.Exists(file forked.Id (Illustrate.pagePath 1))) "page 1's picture"

              Expect.isFalse (File.Exists(file forked.Id (Illustrate.pagePath 3))) "a later page's picture stays behind"

              Expect.isTrue (File.Exists(file forked.Id "portraits/mira.png")) "Mira's portrait"
              Expect.isFalse (File.Exists(file forked.Id "portraits/nobody.png")) "nobody's portrait stays behind"

              Expect.isTrue
                  (File.Exists(file forked.Id Illustrate.coverPath))
                  "the cover, which shows the opening (#38)"

              Expect.stringContains reply "\"Cover\":\"cover.png\"" "and the new header says so"

              let! missing, _ = post stories header.Id "{}"
              Expect.equal missing 400 "no page named"
              let! beyond, _ = post stories header.Id """{"Page":99}"""
              Expect.equal beyond 400 "no such page"
              let! absent, _ = post stories "no-such-story" """{"Page":0}"""
              Expect.equal absent 404 "no such story"
          } ]
