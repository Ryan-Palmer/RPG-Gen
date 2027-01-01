/// The voices of the character form (#656, #655): made or recorded takes, kept only by a save, then read in every story.
/// No sidecar.
module RPGGen.Server.Tests.VoiceTakesTests

open System
open System.Collections.Concurrent
open System.IO
open System.Text
open System.Threading
open System.Threading.Tasks
open Expecto
open FSharp.Control
open Giraffe
open RPGGen.Core
open RPGGen.Core.CharacterLibrary
open RPGGen.Engine
open RPGGen.Server

let private fighter = Srd.tryClass "fighter" |> Option.get

let private hero: Creation.PcChoice =
    { Name = "Ada"
      Pronouns = Some Pronouns.She
      Concept = "a miller"
      Looks = "a thin woman"
      Class = fighter.Key
      Array = (Creation.suggested fighter.Key).Value
      Plus2 = Strength
      Plus1 = Constitution
      Skills = List.truncate fighter.SkillCount fighter.SkillChoices
      Expertise = [] }

let private request: Characters.CharacterRequest =
    { Hero = hero
      Talk = None
      Voice = Some "droll and slow"
      Meet = None
      Take = None
      DropVoice = None }

/// A recording as the page writes it: `seconds` of a square wave at `level` between two silences of one second.
let private recording (seconds: int) (level: int16) =
    let samples =
        Array.init (48_000 * seconds) (fun index ->
            if index < 48_000 || index >= 48_000 * (seconds - 1) then 0s
            elif index / 100 % 2 = 0 then level
            else -level)

    let pcm = samples |> Array.collect BitConverter.GetBytes
    Array.append (Speech.wavHeader 48_000 pcm.Length) pcm

/// A speaker that says what it was given: the clip it designs is the description, and a line spoken notes its clip.
let private speaker (heard: ConcurrentQueue<string>) : Speech.Speaker =
    { Speak =
        fun text clip _ _ ->
            let said = clip |> Option.map (_.Wav >> Encoding.UTF8.GetString) |> Option.defaultValue "narrator"
            heard.Enqueue $"say as [{said}]: {text}"

            Task.FromResult(
                Ok
                    { Speech.Speech.Rate = 48_000
                      Speech.Speech.Pcm = TaskSeq.singleton (Array.zeroCreate<byte> 100) }
            )
      Design =
        fun description _ _ ->
            heard.Enqueue $"design: {description}"
            Task.FromResult(Ok(Encoding.UTF8.GetBytes description))
      Park = fun _ -> Task.FromResult(Ok()) }

type private Studio =
    { Desk: VoiceTakes.Desk
      Root: CharacterStore.LibraryRoot
      Folder: string
      Heard: ConcurrentQueue<string> }

let private within (voiceOf: ConcurrentQueue<string> -> Voice.Voice) (work: Studio -> Task<unit>) : Task<unit> =
    task {
        let folder = Directory.CreateTempSubdirectory "rpggen-voices-test-"

        try
            let heard = ConcurrentQueue<string>()

            do!
                work
                    { Desk =
                        { Folder = Path.Combine(folder.FullName, "takes")
                          Voice = voiceOf heard
                          Log = ignore }
                      Root = CharacterStore.LibraryRoot(Path.Combine(folder.FullName, "characters"))
                      Folder = Path.Combine(folder.FullName, "characters")
                      Heard = heard }
        finally
            folder.Delete true
    }

let private on heard = Voice.start (speaker heard) (Voice.fakeWho (fun _ -> false)) (Store.StoriesRoot "unused") ignore

let private studio work = within on work

/// The status and reply of `handler` for a body of bytes.
let private post (handler: HttpHandler) (body: byte array) =
    task {
        let context = Http.request "POST" ""
        context.Request.Body <- new MemoryStream(body)
        let! _ = handler Http.finish context
        return context.Response.StatusCode, Http.answer context
    }

let private asBody (request: Characters.CharacterRequest) = Encoding.UTF8.GetBytes(Json.serialize request)

type private Made = { Id: string; File: string }

let private made (studio: Studio) (handler: HttpHandler) (body: byte array) =
    task {
        let! status, reply = post handler body
        Expect.equal status 200 reply
        let made = Json.deserialize<Made> reply |> Result.defaultWith failtest
        Expect.equal made.File $"/api/characters/voices/{made.Id}" "its address"
        Expect.isSome (VoiceTakes.find studio.Desk made.Id) "there"
        return made.Id
    }

let private saved (studio: Studio) (id: string option) (request: Characters.CharacterRequest) =
    task {
        let save character =
            match id with
            | Some id -> CharacterStore.save studio.Root id character |> Result.map (fun () -> id)
            | None -> CharacterStore.create studio.Root character

        let! status, reply = post (Characters.write studio.Desk studio.Root 500 save) (asBody request)
        Expect.equal status 200 reply
        return (Json.deserialize<{| Id: string |}> reply |> Result.defaultWith failtest).Id
    }

let private files (studio: Studio) = CharacterStore.voiceFiles studio.Root |> Set.toList

[<Tests>]
let tests =
    testList
        "the voices of the character form"
        [ testTask "a take is made from the words and pronouns, says the line, and is nobody's until a save" {
              do!
                  studio (fun studio ->
                      task {
                          let make = Characters.newVoice studio.Desk
                          let! first = made studio make (asBody request)
                          let! second = made studio make (asBody request)
                          Expect.stringStarts first "made-" "made"
                          Expect.notEqual second first "never an old one again"

                          Expect.equal
                              (List.ofSeq studio.Heard |> List.truncate 2)
                              [ "design: A woman, droll and slow"
                                $"say as [A woman, droll and slow]: {VoiceTakes.line}" ]
                              "designed, then the line"

                          let! status, _ = Http.send (Characters.heardVoice studio.Desk first) "GET" ""
                          Expect.equal status 200 "heard"
                          Expect.equal (files studio) [] "not in the library"

                          let! unknown, _ =
                              Http.send (Characters.heardVoice studio.Desk "made-0000000000000000") "GET" ""

                          let! path, _ = Http.send (Characters.heardVoice studio.Desk "../../secret") "GET" ""
                          Expect.equal (unknown, path) (404, 404) "only a take"
                      })
          }

          testTask "somebody not yet whole has a voice too, and words are asked for" {
              do!
                  studio (fun studio ->
                      task {
                          let half =
                              { request with
                                  Hero =
                                      { hero with
                                          Name = ""
                                          Looks = ""
                                          Class = ""
                                          Pronouns = None } }

                          let! _ = made studio (Characters.newVoice studio.Desk) (asBody half)

                          for words in [ None; Some "  "; Some(String('a', Creation.maxLine + 1)) ] do
                              let! status, _ =
                                  post (Characters.newVoice studio.Desk) (asBody { request with Voice = words })

                              Expect.equal status 400 "refused"

                          let! status, _ = post (Characters.newVoice studio.Desk) (Encoding.UTF8.GetBytes "{")
                          Expect.equal status 400 "unreadable"
                      })
          }

          testTask "a half-filled sheet keeps the pronouns" {
              do!
                  studio (fun studio ->
                      task {
                          let half =
                              { request with
                                  Hero = { hero with Skills = [] } }

                          let! _ = made studio (Characters.newVoice studio.Desk) (asBody half)
                          Expect.contains studio.Heard "design: A woman, droll and slow" "a woman still"
                      })
          }

          testTask "the fake engine's voice makes a take that sounds" {
              let fake _ =
                  Voice.start (Voice.fake 0.0) (Voice.fakeWho (fun _ -> false)) (Store.StoriesRoot "unused") ignore

              do!
                  within fake (fun studio ->
                      task {
                          let! id = made studio (Characters.newVoice studio.Desk) (asBody request)
                          let context = Http.request "GET" ""
                          let! _ = Characters.heardVoice studio.Desk id Http.finish context
                          let wav = (context.Response.Body :?> MemoryStream).ToArray()

                          Expect.equal
                              (Array.truncate 44 wav)
                              (Speech.wavHeader 48_000 (wav.Length - 44))
                              "a whole WAV"

                          Expect.isTrue (wav |> Array.skip 44 |> Array.exists ((<>) 0uy)) "with sound"
                      })
          }

          testTask "no voice, or a voice that fails, is a 503 and leaves nothing" {
              let failing _ =
                  Voice.start
                      { speaker (ConcurrentQueue()) with
                          Speak = fun _ _ _ _ -> Task.FromResult(Error "away") }
                      (Voice.fakeWho (fun _ -> false))
                      (Store.StoriesRoot "unused")
                      ignore

              for voice in [ failing; fun _ -> Voice.silent () ] do
                  do!
                      within voice (fun studio ->
                          task {
                              let! status, _ = post (Characters.newVoice studio.Desk) (asBody request)
                              let! recorded, _ = post (Characters.recordedVoice studio.Desk) (recording 12 3_000s)
                              Expect.equal (status, recorded) (503, 503) "not now"
                              Expect.isFalse (Directory.Exists studio.Desk.Folder) "nothing left"
                          })
          }

          test "a recording loses its silence and is brought to one loudness" {
              let cleaned = Expect.wantOk (VoiceTakes.cleaned (recording 12 300s)) "taken"
              let samples = (cleaned.Length - 44) / 2
              Expect.floatClose Accuracy.medium (float samples / 48_000.0) 10.4 "ten seconds and 0.2 at each end"

              let peak =
                  Seq.init samples (fun index -> int (BitConverter.ToInt16(cleaned, 44 + 2 * index))) |> Seq.max
              // -27 dBFS is 1464; the quiet ends take a little of the rms.
              Expect.isTrue (peak > 1_400 && peak < 1_600) $"louder: {peak}"
              let loud = Expect.wantOk (VoiceTakes.cleaned (recording 12 30_000s)) "taken"
              Expect.isLessThan (abs (int (BitConverter.ToInt16(loud, loud.Length / 2)))) 2_000 "quieter"
          }

          testTask "a recording that is not one, too short, too long or silent is refused with a reason" {
              do!
                  studio (fun studio ->
                      task {
                          let other = Speech.wavHeader 16_000 0

                          for body in
                              [ Encoding.ASCII.GetBytes "not a recording"
                                other
                                recording 9 3_000s
                                recording 42 3_000s
                                recording 12 0s
                                recording 12 50s ] do
                              let! status, reply = post (Characters.recordedVoice studio.Desk) body
                              Expect.equal status 400 reply
                              Expect.stringContains reply "error" "told"

                          Expect.isEmpty studio.Heard "no model asked"
                      })
          }

          testTask "only the newest twelve takes are kept" {
              do!
                  studio (fun studio ->
                      task {
                          for _ in 1..14 do
                              let! _ = made studio (Characters.newVoice studio.Desk) (asBody request)
                              ()

                          Expect.equal (Directory.GetFiles studio.Desk.Folder).Length 24 "two files each"
                      })
          }

          testTask "a save keeps the take chosen, a story reads with it, and it can be taken back" {
              do!
                  studio (fun studio ->
                      task {
                          let! take = made studio (Characters.recordedVoice studio.Desk) (recording 12 3_000s)
                          Expect.stringStarts take "recorded-" "recorded"

                          let! made = made studio (Characters.newVoice studio.Desk) (asBody request)
                          let! id = saved studio None { request with Take = Some made }
                          Expect.equal (files studio) [ "ada.voice-kept.wav" ] "the made one"

                          let! _ = saved studio (Some id) { request with Take = Some take }
                          Expect.equal (files studio) [ "ada.voice-recorded.wav" ] "the recording in its place"
                          let clip = Path.Combine(studio.Folder, "ada.voice-recorded.wav")
                          Expect.equal (CharacterStore.wordsIn clip) Clips.script "with the words that were read"
                          File.Delete(Clips.wordsFile clip)

                          Expect.equal
                              (CharacterStore.wordsIn clip)
                              Clips.words
                              "the first recordings read a clip's words"

                          let one = (Characters.library studio.Root).Characters.Head
                          Expect.equal (one.VoiceFile, one.VoiceRecorded) (Some "ada.voice-recorded.wav", true) "told"
                          Expect.equal (Characters.library studio.Root).VoiceScript Clips.script "the script"

                          let! _ =
                              saved
                                  studio
                                  (Some id)
                                  { request with
                                      Take = Some "made-0000000000000000" }

                          Expect.equal (files studio) [ "ada.voice-recorded.wav" ] "an unknown take loses nothing"

                          // A story's reading: the hero of that name speaks with the recording, and nothing is designed.
                          use stories = new Fixture.Stories()

                          let header =
                              { Fixture.story.Header with
                                  Id = "spoken" }

                          let first = List.head Fixture.story.Pages
                          Fixture.store stories.Root header [ first ]

                          let person =
                              { (Fixture.story.World.Characters.Values |> Seq.head) with
                                  Name = "Ada" }

                          let page =
                              { first with
                                  Narration = "Ada turns. \"Go home now.\""
                                  Audio = None }

                          let who: Voice.Who =
                              fun pages _ ->
                                  Speakers.quotes (List.last pages).Narration
                                  |> List.map (fun quote -> quote, person)
                                  |> Task.FromResult

                          let heard = ConcurrentQueue<string>()

                          let voice =
                              Voice.start (speaker heard) who stories.Root ignore
                              |> Voice.withOwn (CharacterStore.voice studio.Root)

                          do! Voice.readPage voice header.Id [ page ]

                          let (CharacterStore.LibraryRoot library) = studio.Root
                          let clip = File.ReadAllBytes(Path.Combine(library, "ada.voice-recorded.wav"))

                          Expect.contains
                              heard
                              $"say as [{Encoding.UTF8.GetString clip}]: \"Go home now.\""
                              "the recording"

                          Expect.isFalse (heard |> Seq.exists _.StartsWith("design:")) "nothing designed"

                          let! _ = saved studio (Some id) { request with DropVoice = Some true }
                          Expect.equal (files studio) [] "taken back"
                          Expect.isNone (Characters.library studio.Root).Characters.Head.VoiceFile "none now"
                      })
          }

          testTask "a voice made from the card's words stays theirs when the words or pronouns change" {
              do!
                  studio (fun studio ->
                      task {
                          let (CharacterStore.LibraryRoot folder) = studio.Root

                          let card: LibraryCharacter =
                              { Hero = hero
                                Talk = None
                                Voice = Some "droll"
                                Meet = None
                                Portrait = None
                                From = None }

                          let id = Expect.wantOk (CharacterStore.create studio.Root card) "written"
                          let person = Sketches.sitterOf card |> Option.get
                          let path, _ = CharacterStore.voice studio.Root person |> Option.get
                          File.WriteAllText(path, "their clip")
                          let now () = CharacterStore.voice studio.Root person |> Option.get |> fst
                          Expect.wantOk (Characters.saved studio.Root id card) "nothing changed"
                          Expect.equal (now ()) path "the same file"

                          Expect.wantOk
                              (Characters.saved studio.Root id { card with Voice = Some "gruff" })
                              "other words"

                          Expect.equal (Path.GetFileName(now ())) $"{id}.voice-kept.wav" "kept"
                          Expect.equal (File.ReadAllText(now ())) "their clip" "the same voice"

                          Expect.isTrue
                              (File.Exists(Path.Combine(folder, Path.GetFileName path)))
                              "the first is not touched"
                      })
          }

          testTask "the library tells of the voice that a story designed from the card's words" {
              do!
                  studio (fun studio ->
                      task {
                          let! _ = saved studio None request
                          let character = Expect.wantOk (Characters.requested (Json.serialize request)) "fine"
                          let person = (Sketches.sitterOf character).Value
                          let path, _ = (CharacterStore.voice studio.Root person).Value
                          Expect.isNone (Characters.library studio.Root).Characters.Head.VoiceFile "not made yet"
                          File.WriteAllText(path, "a clip")

                          let one = (Characters.library studio.Root).Characters.Head

                          Expect.equal
                              (one.VoiceFile, one.VoiceRecorded)
                              (Some(string (Path.GetFileName path)), false)
                              "that file"
                      })
          } ]
