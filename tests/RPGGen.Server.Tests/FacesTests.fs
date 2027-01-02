/// The character library's portraits (#634): painted in the quiet, one at a time, and never in anybody's way. No ComfyUI.
module RPGGen.Server.Tests.FacesTests

open System
open System.Collections.Concurrent
open System.IO
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Core.MusicMoods
open RPGGen.Engine
open RPGGen.Server

let private fighter = Srd.tryClass "fighter" |> Option.get

let private hero (name: string) : Creation.PcChoice =
    { Name = name
      Pronouns = Some Pronouns.They
      Concept = "a miller who hears the river talk"
      Looks = $"a stout miller called {name}"
      Class = fighter.Key
      Array = (Creation.suggested fighter.Key).Value
      Plus2 = Strength
      Plus1 = Constitution
      Skills = List.truncate fighter.SkillCount fighter.SkillChoices
      Expertise = [] }

let private kept (name: string) : CharacterLibrary.LibraryCharacter =
    { Hero = hero name
      Talk = None
      Voice = None
      Meet = None
      Portrait = None
      From = None }

/// An artist that the test drives: each sitting is announced, and ends as the test says or when it is called off.
type private Studio(answers: Result<unit, string>) =
    let sittings = Channels.Channel.CreateUnbounded<string * TaskCompletionSource<Result<unit, string>>>()
    member val Answers = answers with get, set
    member val Asked = 0 with get, set
    member _.Begun = sittings.Reader.Count

    member _.Next() : Task<string * TaskCompletionSource<Result<unit, string>>> =
        sittings.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds 10.0)

    member this.Artist: Pictures.FaceArtist =
        let fake = Pictures.fakeFace TimeSpan.Zero

        { Answers =
            fun _ ->
                this.Asked <- this.Asked + 1
                Task.FromResult this.Answers
          PaintThing = fake.PaintThing
          Paint =
            fun file character idle ct ->
                task {
                    let ending = TaskCompletionSource<Result<unit, string>>()
                    sittings.Writer.TryWrite((character.Name, ending)) |> ignore

                    try
                        match! ending.Task.WaitAsync ct with
                        | Ok() -> return! fake.Paint file character idle ct
                        | Error error -> return Error error
                    with :? OperationCanceledException ->
                        idle ()
                        return Error "cancelled"
                } }

let private withWanted (names: string list) (answers: Result<unit, string>) work : Task<unit> =
    task {
        let folder = Path.Combine(Path.GetTempPath(), $"rpggen-faces-{Guid.NewGuid():N}")

        try
            let root = CharacterStore.LibraryRoot folder

            for name in names do
                Expect.isOk (CharacterStore.create root (kept name)) "kept"

            let studio, logged = Studio answers, ConcurrentQueue<string>()
            let log = Log.text >> logged.Enqueue

            let clips = ConcurrentQueue<MusicMood>()

            let composer: NewMusic.Composer =
                fun mood _ _ ->
                    clips.Enqueue mood
                    Task.FromResult NewMusic.Made

            let wanted = ConcurrentDictionary<string, unit>()

            let maker =
                NewMusic.maker composer log
                |> NewMusic.withPainter (Faces.painter root (Voice.silent ()) studio.Artist wanted.ContainsKey log)

            do!
                work
                    { Faces.Maker = maker
                      Faces.Wanted = wanted }
                    root
                    studio
                    logged
                    clips
        finally
            Directory.Delete(folder, true)
    }

let private within names answers work =
    withWanted names answers (fun easel root studio logged clips -> work root studio easel.Maker logged clips)

let private until (what: string) (isSo: unit -> bool) =
    task {
        let deadline = DateTime.UtcNow.AddSeconds 10.0

        while not (isSo ()) && DateTime.UtcNow < deadline do
            do! Task.Delay 5

        Expect.isTrue (isSo ()) what
    }

let private faces root = (Characters.library root).Characters |> List.map (fun one -> one.Id, one.Portrait.IsSome)

[<Tests>]
let tests =
    testList
        "the character library's portraits (#634)"
        [ testTask "each who has none is painted, one at a time, and one who comes later too" {
              do!
                  within [ "Ada"; "Bo" ] (Ok()) (fun root studio maker logged _ ->
                      task {
                          Expect.isFalse (NewMusic.isPainting maker && studio.Begun > 0) "nothing before it is asked"
                          NewMusic.seekFaces maker
                          let! first, (ending: TaskCompletionSource<_>) = studio.Next()
                          NewMusic.seekFaces maker
                          do! Task.Delay 50
                          Expect.equal (first, studio.Begun) ("Ada", 0) "one at a time"
                          ending.SetResult(Ok())
                          let! second, (ending: TaskCompletionSource<_>) = studio.Next()
                          Expect.equal second "Bo" "the next"
                          Expect.equal (faces root) [ "ada", true; "bo", false ] "the first has hers"
                          Expect.isTrue (NewMusic.isPainting maker) "on its way"
                          ending.SetResult(Ok())
                          do! until "done" (fun () -> not (NewMusic.isPainting maker))
                          Expect.isOk (CharacterStore.create root (kept "Cy")) "made"
                          NewMusic.seekFaces maker
                          let! third, (ending: TaskCompletionSource<_>) = studio.Next()
                          Expect.equal third "Cy" "only the new one"
                          ending.SetResult(Ok())
                          do! until "done" (fun () -> not (NewMusic.isPainting maker))
                          Expect.isEmpty logged "nothing to tell"
                      })
          }

          testTask "heroes to play come first, and of the people to meet only the one who was wanted (#635)" {
              do!
                  withWanted [] (Ok()) (fun easel root studio _ _ ->
                      task {
                          for name in [ "Ada"; "Bo"; "Cy" ] do
                              let one =
                                  { kept name with
                                      Meet = Some true
                                      Hero = { hero name with Class = "" } }

                              Expect.isOk (CharacterStore.create root one) "kept"

                          Expect.isOk (CharacterStore.create root (kept "Zed")) "kept"
                          easel.Wanted.TryAdd("bo", ()) |> ignore
                          NewMusic.seekFaces easel.Maker

                          for name in [ "Zed"; "Bo" ] do
                              let! next, (ending: TaskCompletionSource<_>) = studio.Next()
                              Expect.equal next name "in this order"
                              ending.SetResult(Ok())

                          do! until "done" (fun () -> not (NewMusic.isPainting easel.Maker))

                          Expect.equal
                              (faces root)
                              [ "ada", false; "bo", true; "cy", false; "zed", true ]
                              "never the whole list"
                      })
          }

          testTask "a request stops the painting and goes first; it is begun again when the request is over" {
              do!
                  within [ "Ada" ] (Ok()) (fun root studio maker logged _ ->
                      task {
                          NewMusic.seekFaces maker
                          let! _ = studio.Next()
                          let over = TaskCompletionSource()
                          let begun = TaskCompletionSource()

                          let page =
                              NewMusic.during maker (fun () ->
                                  begun.SetResult()
                                  over.Task)

                          do! begun.Task.WaitAsync(TimeSpan.FromSeconds 5.0)
                          NewMusic.seekFaces maker
                          do! Task.Delay 50
                          Expect.equal (studio.Begun, faces root) (0, [ "ada", false ]) "nothing beside the page"
                          over.SetResult()
                          do! page
                          let! _, (ending: TaskCompletionSource<_>) = studio.Next()
                          ending.SetResult(Ok())
                          do! until "painted" (fun () -> faces root = [ "ada", true ])
                          Expect.isEmpty logged "a stop is no failure"
                      })
          }

          testTask "a new tune goes before a portrait, also one that is being painted" {
              do!
                  within [ "Ada" ] (Ok()) (fun _ studio maker _ clips ->
                      task {
                          NewMusic.seekFaces maker
                          let! _ = studio.Next()
                          NewMusic.want Calm maker
                          let! _, (ending: TaskCompletionSource<_>) = studio.Next()
                          Expect.equal (List.ofSeq clips) [ Calm ] "the tune came between"
                          ending.SetResult(Ok())
                          do! until "done" (fun () -> not (NewMusic.isPainting maker))
                      })
          }

          testTask "with ComfyUI off nothing happens and nobody is told; it is tried after the next request" {
              do!
                  within [ "Ada" ] (Error "off") (fun root studio maker logged _ ->
                      task {
                          NewMusic.seekFaces maker
                          do! until "asked" (fun () -> studio.Asked = 1 && not (NewMusic.isPainting maker))
                          do! Task.Delay 50
                          Expect.equal studio.Asked 1 "once"
                          studio.Answers <- Ok()
                          do! NewMusic.during maker (fun () -> Task.CompletedTask)
                          let! _, (ending: TaskCompletionSource<_>) = studio.Next()
                          ending.SetResult(Ok())
                          do! until "painted" (fun () -> faces root = [ "ada", true ])
                          Expect.isEmpty logged "nobody is told"
                      })
          }

          testTask
              "one that fails is told once without a name and let be, and the others are painted; a new look is tried" {
              do!
                  within [ "Ada"; "Bo" ] (Ok()) (fun root studio maker logged _ ->
                      task {
                          NewMusic.seekFaces maker
                          let! _, (ending: TaskCompletionSource<_>) = studio.Next()
                          ending.SetResult(Error "the workflow broke")
                          let! second, (ending: TaskCompletionSource<_>) = studio.Next()
                          Expect.equal second "Bo" "the next"
                          ending.SetResult(Ok())
                          do! until "done" (fun () -> not (NewMusic.isPainting maker))
                          NewMusic.seekFaces maker
                          do! until "done" (fun () -> not (NewMusic.isPainting maker))
                          Expect.equal studio.Begun 0 "not in a loop"

                          Expect.equal (List.ofSeq logged) [ "no picture between turns (the workflow broke)" ] "once"

                          let ada = kept "Ada"

                          Expect.isOk
                              (CharacterStore.save
                                  root
                                  "ada"
                                  { ada with
                                      Hero =
                                          { ada.Hero with
                                              Looks = "a thin miller" } })
                              "changed"

                          NewMusic.seekFaces maker
                          let! _, (ending: TaskCompletionSource<_>) = studio.Next()

                          // Changed again while it is painted: that picture is nobody's, and the newest look is painted.
                          Expect.isOk (CharacterStore.save root "ada" ada) "back"

                          Expect.isOk
                              (CharacterStore.save
                                  root
                                  "ada"
                                  { ada with
                                      Hero =
                                          { ada.Hero with
                                              Looks = "a tall miller" } })
                              "changed"

                          ending.SetResult(Ok())
                          let! _, (ending: TaskCompletionSource<_>) = studio.Next()
                          Expect.equal (faces root) [ "ada", false; "bo", true ] "not the old look's"
                          ending.SetResult(Ok())
                          do! until "painted" (fun () -> faces root = [ "ada", true; "bo", true ])
                      })
          }

          testTask "whoever a story paints first keeps that portrait in the library (#680)" {
              do!
                  within [ "Ada"; "Bo"; "Cy" ] (Ok()) (fun root studio _ logged _ ->
                      task {
                          let folder = Path.Combine(Path.GetTempPath(), $"rpggen-first-{Guid.NewGuid():N}")
                          let stories = Store.StoriesRoot folder

                          /// A story where Ada looks as her card says and Bo does not, painted in `style`.
                          let storyIn (style: string) : Store.Story =
                              let opening =
                                  Expect.wantOk
                                      (Setup.opening
                                          { Samples.compass with
                                              Bible =
                                                  { Samples.compass.Bible with
                                                      ArtStyle = style } })
                                      "an opening"

                              let sitter name =
                                  let one =
                                      CharacterStore.list root
                                      |> fst
                                      |> List.find (fun one -> one.Character.Hero.Name = name)

                                  (CharacterStore.sitter one).Value

                              let people =
                                  [ sitter "Ada"
                                    { sitter "Bo" with
                                        Visual = "a thin stranger" }
                                    sitter "Cy" ]

                              let blank =
                                  """{"Number":0,"Input":"","Actions":[],"Rolls":[],"Requested":[],"Rejected":[],"Repaired":false,"Events":[],"Beat":"","Summary":"","Narration":"","Timings":{}}"""
                                  |> Json.deserialize<Page>

                              let header =
                                  """{"Id":"first","Title":"First","LogVersion":1,"Seed":1,"Created":"2027-01-02T12:00:00+00:00"}"""
                                  |> Json.deserialize
                                  |> fun read -> Expect.wantOk read "a header"

                              { Header = header
                                Pages =
                                  [ { Expect.wantOk blank "a page" with
                                        Events = opening @ List.map CharacterCreated people } ] }

                          let pathOf id = Portraits.original (CharacterId id)

                          /// Each is painted alone, as at a counter.
                          let engraver =
                              Pictures.none ()
                              |> Pictures.withPortraits (fun story who ct ->
                                  let file = Path.Combine(folder, story.Header.Id, Portraits.original who)

                                  (Pictures.fakeFace TimeSpan.Zero).Paint
                                      file
                                      (Evolve.ofPages story.Pages).Characters[who]
                                      ignore
                                      ct)
                              |> Pictures.withPainted (Faces.keepFirst root stories (Log.text >> logged.Enqueue))

                          let paint story =
                              task {
                                  for who in [ "ada"; "bo" ] do
                                      let! _ =
                                          Pictures.paintPortrait
                                              engraver
                                              stories
                                              (fun () -> Ok story)
                                              (fun () -> Task.FromResult false)
                                              (CharacterId who)
                                              CancellationToken.None

                                      ()
                              }

                          try
                              do! paint (storyIn "watercolour")

                              Expect.equal
                                  (faces root)
                                  [ "ada", false; "bo", false; "cy", false ]
                                  "not in another style"

                              do! paint (storyIn Illustrate.defaultStyle.Prompt)

                              Expect.equal
                                  (faces root)
                                  [ "ada", true; "bo", false; "cy", false ]
                                  "hers; not one who looks otherwise, nor one who was not painted"

                              Expect.equal studio.Begun 0 "and not painted again"
                              Expect.isEmpty logged "no trouble"
                              let (CharacterStore.LibraryRoot library) = root
                              File.WriteAllBytes(Path.Combine(folder, "first", pathOf "ada"), [| 1uy |])

                              Faces.keepFirst
                                  root
                                  stories
                                  (Log.text >> logged.Enqueue)
                                  (storyIn Illustrate.defaultStyle.Prompt)
                                  [ pathOf "ada" ]

                              Expect.isTrue
                                  (Store.isWholePng (Path.Combine(library, "ada.png")))
                                  "a later one is not put over it"
                          finally
                              if Directory.Exists folder then
                                  Directory.Delete(folder, true)
                      })
          } ]
