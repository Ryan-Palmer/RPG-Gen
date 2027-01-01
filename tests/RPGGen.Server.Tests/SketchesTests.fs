/// The sketches of the character form: painted outside the library, and kept only by a save with that look. No ComfyUI.
module RPGGen.Server.Tests.SketchesTests

open System
open System.IO
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Core.CharacterLibrary
open RPGGen.Engine
open RPGGen.Server

/// Somebody half written: no name, class or skills yet.
let private unfinished (looks: string) : LibraryCharacter =
    { Hero =
        { Name = ""
          Pronouns = None
          Concept = ""
          Looks = looks
          Class = ""
          Array = (Creation.suggested "fighter").Value
          Plus2 = Strength
          Plus1 = Constitution
          Skills = []
          Expertise = [] }
      Talk = None
      Voice = None
      Meet = None
      Portrait = None
      From = None }

let private ada (looks: string) : LibraryCharacter =
    let fighter = Srd.tryClass "fighter" |> Option.get

    { unfinished looks with
        Hero =
            { (unfinished looks).Hero with
                Name = "Ada"
                Pronouns = Some Pronouns.She
                Class = fighter.Key
                Skills = List.truncate fighter.SkillCount fighter.SkillChoices } }

/// A desk with an artist that counts its sittings, and waits for `ready` before it paints.
let private within (ready: Task) work : Task<unit> =
    task {
        let folder = Directory.CreateTempSubdirectory "rpggen-sketches-test-"

        try
            let sittings = ref 0
            let fake = Pictures.fakeFace TimeSpan.Zero

            let artist: Pictures.FaceArtist =
                { fake with
                    Paint =
                        fun file character idle ct ->
                            task {
                                Interlocked.Increment(&sittings.contents) |> ignore
                                do! ready.WaitAsync ct
                                return! fake.Paint file character idle ct
                            } }

            let desk: Sketches.Desk =
                { Folder = Path.Combine(folder.FullName, "sketches")
                  Artist = artist
                  Engraver = Pictures.none ()
                  Log = ignore }

            do! work desk (CharacterStore.LibraryRoot(Path.Combine(folder.FullName, "characters"))) sittings
        finally
            folder.Delete true
    }

let private painted desk character =
    task {
        match! Sketches.paint desk character CancellationToken.None with
        | Ok name -> return name
        | Error error -> return failtest error
    }

let private portraitOf root id =
    CharacterStore.load root id |> Result.map (CharacterStore.portrait root) |> Result.defaultValue None

[<Tests>]
let tests =
    testList
        "the sketches of the character form"
        [ testTask "somebody not yet whole is sketched, outside the library, and once for one look" {
              do!
                  within Task.CompletedTask (fun desk root sittings ->
                      task {
                          let! first = painted desk (unfinished "a stout miller")
                          let! again = painted desk (unfinished "a stout miller")
                          Expect.equal (again, sittings.Value) (first, 1) "the one there is"
                          Expect.isSome (Sketches.file desk first) "served"
                          Expect.isNone (Sketches.file desk "../secret.png") "only a sketch's name"
                          Expect.equal (CharacterStore.list root) ([], []) "nobody in the library"
                          let (CharacterStore.LibraryRoot library) = root
                          Expect.isFalse (Directory.Exists library) "not even its folder"
                          let! empty = Sketches.paint desk (unfinished "  ") CancellationToken.None
                          Expect.isError empty "no looks"
                      })
          }

          testTask "only the newest few are kept" {
              do!
                  within Task.CompletedTask (fun desk _ _ ->
                      task {
                          for number in 1..9 do
                              let! _ = painted desk (unfinished $"miller number {number}")
                              ()

                          Expect.equal (Directory.GetFiles desk.Folder).Length 6 "six"
                      })
          }

          testTask "a save with that look keeps the sketch, and the painter paints no other" {
              do!
                  within Task.CompletedTask (fun desk root sittings ->
                      task {
                          let character = ada "a thin miller"
                          let! name = painted desk character
                          let id = CharacterStore.create root character |> Result.defaultValue ""
                          Sketches.adopt desk root id character
                          Expect.equal (portraitOf root id) (Some "ada.png") "hers"

                          let (CharacterStore.LibraryRoot library) = root

                          Expect.equal
                              (File.ReadAllBytes(Path.Combine(library, "ada.png")))
                              (File.ReadAllBytes(Path.Combine(desk.Folder, name)))
                              "that picture"

                          Expect.isEmpty (CharacterStore.faceless root (fun _ -> true)) "nothing for the painter"
                          Expect.equal sittings.Value 1 "one sitting"
                      })
          }

          testTask "a changed look takes the place of the old portrait; one of that look or put there by hand stays" {
              do!
                  within Task.CompletedTask (fun desk root _ ->
                      task {
                          let (CharacterStore.LibraryRoot library) = root
                          let picture = Path.Combine(library, "ada.png")
                          let long = DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                          let thin, tall = ada "a thin miller", ada "a tall miller"
                          let! _ = painted desk thin
                          let! _ = painted desk tall
                          let id = CharacterStore.create root thin |> Result.defaultValue ""
                          Sketches.adopt desk root id thin

                          Expect.isOk (CharacterStore.save root id tall) "changed"
                          File.SetLastWriteTimeUtc(picture, long)
                          Sketches.adopt desk root id tall
                          Expect.equal (portraitOf root id) (Some "ada.png") "the new look's"
                          Expect.notEqual (File.GetLastWriteTimeUtc picture) long "written"
                          Expect.isEmpty (CharacterStore.faceless root (fun _ -> true)) "nothing for the painter"

                          File.SetLastWriteTimeUtc(picture, long)
                          Sketches.adopt desk root id tall
                          Expect.equal (File.GetLastWriteTimeUtc picture) long "one of this look stays"

                          let other = CharacterStore.create root thin |> Result.defaultValue ""
                          let hand = Path.Combine(library, other + ".png")
                          File.WriteAllText(hand, "a hand's own")
                          Sketches.adopt desk root other thin
                          Expect.equal (File.ReadAllText hand) "a hand's own" "not written over"
                      })
          }

          testTask "a save with another look or other pronouns leaves the sketch" {
              do!
                  within Task.CompletedTask (fun desk root _ ->
                      task {
                          let! _ = painted desk (ada "a thin miller")

                          for other in
                              [ ada "a tall miller"
                                { ada "a thin miller" with
                                    Hero =
                                        { (ada "a thin miller").Hero with
                                            Pronouns = Some Pronouns.He } } ] do
                              let id = CharacterStore.create root other |> Result.defaultValue ""
                              Sketches.adopt desk root id other
                              Expect.isNone (portraitOf root id) "no portrait"
                      })
          }

          testTask "a sketch that is called off is not there, and does not hold up the next" {
              let ready = TaskCompletionSource()

              do!
                  within ready.Task (fun desk _ sittings ->
                      task {
                          use stop = new CancellationTokenSource()
                          let first = Sketches.paint desk (unfinished "a stout miller") stop.Token

                          let deadline = DateTime.UtcNow.AddSeconds 10.0

                          while sittings.Value < 1 && DateTime.UtcNow < deadline do
                              do! Task.Delay 5

                          Expect.equal sittings.Value 1 "it began"
                          stop.Cancel()

                          try
                              let! _ = first
                              failtest "not called off"
                          with :? OperationCanceledException ->
                              ()

                          Expect.isFalse (Directory.Exists desk.Folder) "nothing left"
                          ready.SetResult()
                          let! _ = painted desk (unfinished "a thin miller")
                          Expect.equal sittings.Value 2 "the next"
                      })
          } ]
