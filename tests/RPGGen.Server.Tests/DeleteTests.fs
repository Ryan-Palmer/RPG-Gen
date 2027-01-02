/// Deleting a story from the shelf: its whole folder and nothing else.
module RPGGen.Server.Tests.DeleteTests

open System
open System.Diagnostics
open System.IO
open System.Threading.Tasks
open Expecto
open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

/// A stored story with a file of each kind beside its pages.
let private stored (stories: Store.StoriesRoot) =
    let id = Fixture.storeCanned stories

    for relative in [ "pages/1.png"; "voice/1.wav"; "portraits/mira.png"; "things/lamp.1.png"; "cover.png" ] do
        Store.writeWhole (Path.Combine(Store.folder stories id, relative)) [| 1uy |]

    id

let private path (Store.StoriesRoot root) (name: string) = Path.Combine(root, name)

let private listed (stories: Store.StoriesRoot) = Store.list stories |> List.map _.Id |> List.sort

let private delete (services: Program.Services) (id: string) =
    Http.send (Program.deleteStory services ignore id) "POST" ""

/// A link to a folder: a junction on Windows, which needs no rights; a symbolic link elsewhere.
let private linkTo (link: string) (target: string) =
    if OperatingSystem.IsWindows() then
        let start = ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
        start.RedirectStandardOutput <- true

        match Process.Start start with
        | null -> failwith "cmd did not start"
        | made ->
            use made = made
            made.WaitForExit()
    else
        Directory.CreateSymbolicLink(link, target) |> ignore

    Expect.isTrue (Directory.Exists link) "the link is made"

/// A folder outside the stories with one file, and that file.
let private outside () =
    let folder = Directory.CreateTempSubdirectory "rpggen-outside-"
    let file = Path.Combine(folder.FullName, "kept.txt")
    File.WriteAllText(file, "kept")
    folder, file

[<Tests>]
let tests =
    testList
        "delete a story"
        [ testTask "the whole folder goes, and the other stories stay" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let gone, kept = stored stories, stored stories

              let! status, _ = delete (Fixture.services stories Fixture.unused) gone

              Expect.equal status 200 "deleted"
              Expect.isFalse (Directory.Exists(Store.folder stories gone)) "its folder is gone"
              Expect.isFalse (Directory.Exists(path stories $"{gone}.deleted")) "and what it was renamed to"
              Expect.equal (listed stories) [ kept ] "the other stays on the shelf"
              Expect.isTrue (File.Exists(Path.Combine(Store.folder stories kept, "voice", "1.wav"))) "with its files"

              let! again, _ = delete (Fixture.services stories Fixture.unused) gone
              Expect.equal again 404 "there is no such story any more"
          }

          test "only a plain story id with a story.json directly in the stories root" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let kept = stored stories
              let bare = path stories "no-title-page"
              Directory.CreateDirectory bare |> ignore

              let refused =
                  [ ""
                    "."
                    ".."
                    $"../{kept}"
                    $"{kept}/pages"
                    $"{kept}\\pages"
                    kept.ToUpperInvariant()
                    $"{kept}."
                    Store.folder stories kept
                    "no-title-page" ]

              for id in refused do
                  Expect.isError (Store.delete stories id) $"'{id}' is refused"

              Expect.isTrue (Directory.Exists bare) "a folder with no story.json stays"
              Expect.equal (listed stories) [ kept ] "the story stays"
          }

          testTask "refused while the pen is taken or somebody holds the story" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let id = stored stories
              let services = Fixture.services stories Fixture.unused
              let scribe = Scribe.forStory id
              let! claimed = Scribe.claim scribe
              let claim = Expect.wantOk claimed "the pen"

              let! status, answer = delete services id
              Expect.equal status 409 "a page is being written"
              Expect.stringContains answer "was not deleted" "said in words"
              Scribe.release scribe claim

              let held = Expect.wantSome (Holds.hold id) "held"
              let! status, _ = delete services id
              Expect.equal status 409 "a portrait or a thing is being painted"
              Expect.isTrue (Directory.Exists(Store.folder stories id)) "nothing went"
              held.Dispose()

              let! status, _ = delete services id
              Expect.equal status 200 "deleted once it is free"
          }

          test "nobody takes hold of a story while it is deleted" {
              let id = $"held-{Guid.NewGuid():N}"
              let during = Holds.alone id (fun () -> Holds.hold id |> Option.isNone)
              Expect.equal during (Some true) "refused meanwhile"
              Expect.isSome (Holds.hold id) "free again after"
          }

          testTask "refused while its opening is being written" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let written = TaskCompletionSource<Result<Page, string>>()

              let backend =
                  { Fixture.unused with
                      Tales =
                          [ { Key = "tale"
                              Title = "A Tale"
                              Genre = ""
                              Party = []
                              World = None } ]
                      Opening = fun _ _ _ _ _ -> written.Task }

              let services = Fixture.services stories backend
              let context = Http.request "POST" ""
              let opening = Program.createStory services Http.finish context
              // The request runs as far as the writer that has not answered.
              let id = context.Response.Headers["X-Story-Id"].ToString()
              Expect.isTrue (Store.exists stories id) "the story is begun"

              let! status, _ = delete services id
              Expect.equal status 409 "its opening is being written"

              written.SetResult(Error "no page")
              let! _ = opening
              ()
          }

          test "a link is never followed out of the story" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let id = stored stories
              let target, file = outside ()

              try
                  linkTo (Path.Combine(Store.folder stories id, "away")) target.FullName

                  Expect.equal (Store.delete stories id) (Ok None) "deleted"
                  Expect.isFalse (Directory.Exists(Store.folder stories id)) "the story is gone"
                  Expect.isTrue (File.Exists file) "what the link pointed to stays"
              finally
                  target.Delete true
          }

          test "a story folder that is itself a link is kept" {
              use folder = new Fixture.Stories()
              use elsewhere = new Fixture.Stories()
              let id = stored elsewhere.Root
              let stories = folder.Root
              let (Store.StoriesRoot root) = stories
              Directory.CreateDirectory root |> ignore
              linkTo (Store.folder stories id) (Store.folder elsewhere.Root id)

              try
                  Expect.isError (Store.delete stories id) "refused"
                  Expect.isTrue (File.Exists(Path.Combine(Store.folder elsewhere.Root id, "story.json"))) "untouched"
              finally
                  // The link alone, so that the folder's own end does not go through it.
                  Directory.Delete(Store.folder stories id)
          }

          test "a file held open in another program leaves the whole story" {
              // Only Windows refuses to move a folder with an open file in it.
              if OperatingSystem.IsWindows() then
                  use folder = new Fixture.Stories()
                  let stories = folder.Root
                  let id = stored stories

                  do
                      use _open =
                          File.Open(
                              Path.Combine(Store.folder stories id, "voice", "1.wav"),
                              FileMode.Open,
                              FileAccess.Read,
                              FileShare.None
                          )

                      Expect.isError (Store.delete stories id) "refused"
                      Expect.equal (listed stories) [ id ] "still on the shelf"
                      Expect.isTrue (File.Exists(Path.Combine(Store.folder stories id, "cover.png"))) "nothing went"

                  Expect.equal (Store.delete stories id) (Ok None) "deleted once it is closed"
          }

          test "what a delete left is off the shelf, and goes at the next start" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let kept, half, twice = stored stories, stored stories, stored stories
              Directory.Move(Store.folder stories half, path stories $"{half}.deleted")
              Directory.Move(Store.folder stories twice, path stories $"{twice}.deleted.2")
              let other = path stories "notes.deleted.bak"
              Directory.CreateDirectory other |> ignore

              Expect.equal (listed stories) [ kept ] "the shelf leaves them out"
              Expect.isEmpty (Store.unlisted stories) "and says nothing of them"
              Expect.isEmpty (Store.finishDeletes stories) "removed"
              Expect.isFalse (Directory.Exists(path stories $"{half}.deleted")) "the first"
              Expect.isFalse (Directory.Exists(path stories $"{twice}.deleted.2")) "the second"
              Expect.isTrue (Directory.Exists other) "a folder of another name stays"
              Expect.equal (listed stories) [ kept ] "the story stays"
          }

          test "another telling and the next book stay whole when the first story goes" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let first = stored stories

              Expect.isOk
                  (Store.appendPicture
                      stories
                      first
                      { Number = 1
                        Image = "pages/1.png"
                        ImagePrompt = ""
                        Timings = Map.empty })
                  "a picture"

              let fork = Expect.wantOk (Store.fork stories first 2 7UL DateTimeOffset.UtcNow) "forked"

              let next =
                  { Fixture.story.Header with
                      Id = $"next-{Guid.NewGuid():N}"
                      Follows = Some { Story = first; Book = 2 } }

              Fixture.store stories next Fixture.story.Pages
              let earlier = Expect.wantOk (Store.load stories first) "loads"

              let setup =
                  earlier.World.Party
                  |> List.truncate 1
                  |> List.map (fun id -> CharacterCreated earlier.World.Characters[id])

              Store.writeWhole
                  (Path.Combine(Store.folder stories first, Portraits.original earlier.World.Party.Head))
                  [| 2uy |]

              Store.carryPeople ignore stories earlier next setup

              Expect.equal (Store.delete stories first) (Ok None) "deleted"

              let told = Expect.wantOk (Store.load stories fork.Id) "the other telling loads"
              Expect.equal told.Pages.Length 3 "with its pages"
              Expect.equal told.Pages[1].Image (Some "pages/1.png") "and its picture's line"
              Expect.isTrue (File.Exists(Path.Combine(Store.folder stories fork.Id, "pages", "1.png"))) "and the file"
              Expect.isTrue (File.Exists(Path.Combine(Store.folder stories fork.Id, "cover.png"))) "and the cover"

              Expect.isOk (Store.load stories next.Id) "the next book loads"

              Expect.isTrue
                  (File.Exists(Path.Combine(Store.folder stories next.Id, Portraits.original earlier.World.Party.Head)))
                  "with the face carried to it"

              Expect.equal (listed stories) (List.sort [ fork.Id; next.Id ]) "both on the shelf"
          } ]
