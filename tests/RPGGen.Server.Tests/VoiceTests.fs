/// The narration read aloud (#14), through pageThenPicture with a speaker that records what it is asked: sentences
/// spoken in order once the page is stored, each in its own voice (#46), the audio saved and recorded, nothing said of a
/// page that was not stored, the voice parked before every picture and never speaking while one is drawn.
module RPGGen.Server.Tests.VoiceTests

open System
open System.Collections.Concurrent
open System.IO
open System.Threading
open System.Threading.Tasks
open Expecto
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private before = Fixture.story.Pages |> List.take 1

let private written =
    { (List.item 1 Fixture.story.Pages) with
        Image = None
        ImagePrompt = None
        Audio = None }

/// A writer that streams the page's narration in small deltas, then gives the page (or fails).
let private writer (outcome: Result<Page, string>) (emit: Backend.Emit) (_: CancellationToken) =
    FakeEngine.deltas written.Narration |> List.iter (Shared.NarrationDelta >> emit)
    outcome |> Result.iter (Shared.PageReady >> emit)
    Task.FromResult outcome

/// Nobody outside the party speaks.
let private nobody: Voice.Who = fun _ _ -> Task.FromResult []

/// A speaker that notes each call in `order` and answers 0.1 s of silence a sentence. A clip is noted by its bytes; a
/// designed clip is its description.
let private recording (order: ConcurrentQueue<string>) : Speech.Speaker =
    { Speak =
        fun text clip first _ ->
            match clip with
            | Some clip -> order.Enqueue $"say as [{Text.Encoding.UTF8.GetString clip.Wav}]: {text}"
            | None -> order.Enqueue(if first then $"say first: {text}" else $"say: {text}")

            Task.FromResult(
                Ok
                    { Speech.Speech.Rate = 48_000
                      Speech.Speech.Pcm = TaskSeq.singleton (Array.zeroCreate<byte> 9_600) }
            )
      Design =
        fun description _ _ ->
            order.Enqueue $"design: {description}"
            Task.FromResult(Ok(Text.Encoding.UTF8.GetBytes description))
      Park =
        fun _ ->
            order.Enqueue "park"
            Task.FromResult(Ok()) }

/// A page on which the Chapel Keeper speaks once.
let private quoting =
    { written with
        Narration = "The Keeper looks up. \"The bell is gone.\" he mutters." }

let private keeper =
    { (Fixture.story.World.Characters.Values |> Seq.head) with
        Id = CharacterId "chapel-keeper"
        Name = "Chapel Keeper"
        Pronouns = Some Pronouns.He
        Visual = "stooped, grey robe" }

/// A second of a buzzing voice, as the sidecar writes a clip.
let private tone (hertz: float) =
    let pcm =
        Array.init 48_000 (fun index ->
            let at = 2.0 * Math.PI * hertz * float index / 48_000.0
            BitConverter.GetBytes(int16 (4_000.0 * (sin at + sin (2.0 * at) / 2.0))))
        |> Array.concat

    Array.append (Speech.wavHeader 48_000 pcm.Length) pcm

/// Every quote is this person's.
let private speaks (person: Character) : Voice.Who =
    fun pages _ ->
        Speakers.quotes (List.last pages).Narration
        |> List.map (fun quote -> quote, person)
        |> Task.FromResult

let private withStory (test: Store.StoriesRoot -> StoryHeader -> Task<'result>) : Task<'result> =
    task {
        use folder = new Fixture.Stories()
        let stories = folder.Root

        let header =
            { Fixture.story.Header with
                Id = "spoken" }

        Fixture.store stories header before

        return! test stories header
    }

/// What a turn left: its result, the speaker's and illustrator's calls in order, the story as a reload sees it, page
/// 1's WAV and whether voice.jsonl exists.
type private Outcome =
    { Result: Result<Page, string>
      Order: string list
      Loaded: Store.Story
      Wav: byte array option
      Lines: bool }

/// One turn through pageThenPicture with the recording speaker, and an illustrator that notes its drawing;
/// `after` runs on the story folder before the outcome is read.
let private turnThen (after: Store.StoriesRoot -> StoryHeader -> unit) (drawn: bool) (outcome: Result<Page, string>) =
    withStory (fun stories header ->
        task {
            let order = ConcurrentQueue<string>()
            let voice = Voice.start (recording order) nobody stories ignore

            let illustrator: Pictures.Illustrator =
                fun story number ct ->
                    order.Enqueue "draw"
                    Pictures.fake stories TimeSpan.Zero story number ct

            let engraver =
                (if drawn then Pictures.engraver illustrator ignore else Pictures.none ())
                |> Pictures.withVoice voice

            let! result =
                Pictures.pageThenPicture
                    engraver
                    stories
                    header
                    before
                    (writer outcome)
                    ignore
                    ignore
                    CancellationToken.None

            do! Pictures.settled engraver
            after stories header
            let folder = Store.folder stories header.Id
            let wav = Path.Combine(folder, "voice", "1.wav")

            return
                { Result = result
                  Order = List.ofSeq order
                  Loaded = Expect.wantOk (Store.load stories header.Id) "loads"
                  Wav = if File.Exists wav then Some(File.ReadAllBytes wav) else None
                  Lines = File.Exists(Path.Combine(folder, "voice.jsonl")) }
        })

let private turn = turnThen (fun _ _ -> ())

/// A drawn and spoken page in a page's run, for the metrics' tests (#463).
let pageOf (story: string) : Task = DmScreen.underPage story 1 None (fun () -> turn true (Ok written))

/// A page written through `engraver` in a page's run, for the tests of the spans (#463).
let pageWith (engraver: Pictures.Engraver) : Task =
    withStory (fun stories header ->
        DmScreen.underPage header.Id 1 None (fun () ->
            Pictures.pageThenPicture
                engraver
                stories
                header
                before
                (writer (Ok written))
                ignore
                ignore
                CancellationToken.None))

let private spoken (order: string list) =
    order
    |> List.filter _.StartsWith("say")
    |> List.map (fun line -> line.Substring(line.IndexOf ':' + 2))

/// A page these people come in on, where the party is at its end.
let private bringing (people: Character list) =
    let place = (Evolve.ofPages (before @ [ quoting ])).PartyLocation

    { quoting with
        Events =
            quoting.Events
            @ (people
               |> List.map (fun person ->
                   CharacterCreated
                       { person with
                           Location = place
                           Kind = NonPlayer })) }

/// Someone new, by this name, with a look of their own.
let private called (name: string) =
    { keeper with
        Id = CharacterId(Slug.ofName name)
        Name = name
        Visual = $"the look of {name}" }

/// Store this page and take its last steps, with `plotter`.
let private storedTelling emit voice plotter stories header page =
    let engraver = Pictures.none () |> Pictures.withPlotter plotter |> Pictures.withVoice voice

    engraver,
    Pictures.pageThenPicture engraver stories header before (writer (Ok page)) ignore emit CancellationToken.None

let private storedWith voice = storedTelling ignore voice

/// What a browser hears until something other than a sentence is said: that, and the sounds, newest first.
let rec private untilOver (heard: Channels.ChannelReader<Voice.Message>) (sounds: byte array list) =
    task {
        let! message = heard.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds 10.0)

        match message with
        | Voice.Pcm sound -> return! untilOver heard (sound :: sounds)
        | Voice.Said said when said.Contains "\"sentence\"" -> return! untilOver heard sounds
        | Voice.Said said -> return said, sounds
    }

let private noPlot: Plots.Plotter = fun _ _ _ -> Task.FromResult()

[<Tests>]
let tests =
    testList
        "Voice"
        [ testTask "sentences are spoken in order, the first trimmed, and the page's audio saved and recorded" {
              let! outcome = turn false (Ok written)
              Expect.isOk outcome.Result "the page"

              let expected =
                  let state, said =
                      FakeEngine.deltas written.Narration
                      |> List.fold
                          (fun (state, said) delta ->
                              let state, chunks = Speech.feed state delta
                              state, said @ chunks)
                          (Speech.chunker, [])

                  said @ Speech.flush state

              Expect.equal (spoken outcome.Order) expected "every sentence, as the stream was cut"
              Expect.stringStarts outcome.Order.Head "say first:" "the first sentence is trimmed"

              Expect.isTrue
                  (outcome.Order.Tail |> List.forall (fun line -> not (line.StartsWith "say first")))
                  "only the first"

              let page = List.last outcome.Loaded.Pages
              Expect.equal page.Audio (Some "voice/1.wav") "the page's audio on reload"
              Expect.isTrue (page.Timings.ContainsKey "voice") "the voice's timing"
              let wav = Expect.wantSome outcome.Wav "the WAV"
              Expect.equal wav.Length (44 + 9_600 * outcome.Order.Length) "a header and every sentence's sound"
          }

          testTask "a page that was not stored keeps no audio" {
              let! outcome = turn false (Error "the storyteller wrote nothing")
              Expect.isError outcome.Result "no page"
              Expect.isEmpty outcome.Order "nothing said"
              Expect.isNone outcome.Wav "no file"
              Expect.isFalse outcome.Lines "no line"
          }

          testTask "the page is read after its picture, with the voice parked for the drawing" {
              let! outcome = turn true (Ok written)
              Expect.isOk outcome.Result "the page"
              Expect.equal (outcome.Order |> List.take 2) [ "park"; "draw" ] "the picture first"
              Expect.isTrue (outcome.Order |> List.skip 2 |> List.forall _.StartsWith("say")) "then the reading"
              Expect.equal (List.last outcome.Loaded.Pages).Audio (Some "voice/1.wav") "saved"
          }

          testTask "a tear-out forgets the torn page's audio" {
              let tearOutAndWriteAgain (stories: Store.StoriesRoot) (header: StoryHeader) =
                  Expect.isOk (Store.tearOut stories header.Id) "torn out"
                  Expect.isOk (Store.append stories header.Id written) "written again"

              let! outcome = turnThen tearOutAndWriteAgain false (Ok written)
              Expect.isNone (List.last outcome.Loaded.Pages).Audio "the new page is not read in the torn page's words"
          }

          testTask "a fork keeps the audio of the pages it copies" {
              let forkAndCheck (stories: Store.StoriesRoot) (header: StoryHeader) =
                  let forked = Expect.wantOk (Store.fork stories header.Id 1 7UL DateTimeOffset.UtcNow) "forked"
                  let loaded = Expect.wantOk (Store.load stories forked.Id) "the fork loads"
                  Expect.equal (List.last loaded.Pages).Audio (Some "voice/1.wav") "the page's audio"

                  Expect.isTrue
                      (File.Exists(Path.Combine(Store.folder stories forked.Id, "voice", "1.wav")))
                      "the file copied"

              let! outcome = turnThen forkAndCheck false (Ok written)
              Expect.isOk outcome.Result "the page"
          }

          testTask "a voice that cannot speak leaves the page silent, never failing it" {
              let failing: Speech.Speaker =
                  { Speak = fun _ _ _ _ -> Task.FromResult(Error "the voice is not answering")
                    Design = fun _ _ _ -> Task.FromResult(Error "none")
                    Park = fun _ -> Task.FromResult(Error "the voice is not answering") }

              do!
                  withStory (fun stories header ->
                      task {
                          let logged = ConcurrentQueue<string>()
                          let voice = Voice.start failing nobody stories (RPGGen.Engine.Log.text >> logged.Enqueue)
                          let engraver = Pictures.none () |> Pictures.withVoice voice

                          let! result =
                              Pictures.pageThenPicture
                                  engraver
                                  stories
                                  header
                                  before
                                  (writer (Ok written))
                                  ignore
                                  ignore
                                  CancellationToken.None

                          do! Pictures.settled engraver
                          Expect.isOk result "the page is stored"
                          let loaded = Expect.wantOk (Store.load stories header.Id) "loads"
                          Expect.isNone (List.last loaded.Pages).Audio "silent"
                          Expect.exists logged (fun line -> line.Contains "no audio") "the reason is logged"
                      })
          }

          testTask "the DM's question is said by the narrator, live only: no file and no voice line (#224)" {
              do!
                  withStory (fun stories header ->
                      task {
                          let order = ConcurrentQueue<string>()
                          let voice = Voice.start (recording order) nobody stories ignore
                          do! Voice.sayLine voice header.Id "What does Bram do?"
                          Expect.equal (List.ofSeq order) [ "say first: What does Bram do?" ] "said once"

                          let folder = Store.folder stories header.Id
                          Expect.isFalse (File.Exists(Path.Combine(folder, "voice.jsonl"))) "not recorded"
                          Expect.isFalse (Directory.Exists(Path.Combine(folder, "voice"))) "not saved"
                      })
          }

          testTask "a reading that throws lets the next page be read (#241)" {
              do!
                  withStory (fun stories header ->
                      task {
                          let order = ConcurrentQueue<string>()
                          let faults = ConcurrentQueue [ "the voice is away" ]
                          let speaker = recording order

                          // The first sentence fails, and so does the log that hears why the page is silent.
                          let faulty: Speech.Speaker =
                              { speaker with
                                  Speak =
                                      fun text clip first ct ->
                                          match faults.TryDequeue() with
                                          | true, fault -> Task.FromResult(Error fault)
                                          | _ -> speaker.Speak text clip first ct }

                          let voice = Voice.start faulty nobody stories (fun _ -> failwith "the log broke")
                          let! first = Task.WhenAny(Voice.readPage voice header.Id [ quoting ])
                          Expect.isTrue first.IsFaulted "thrown to the caller, who logs it"

                          do! (Voice.readPage voice header.Id [ quoting ]).WaitAsync(TimeSpan.FromSeconds 10.0)

                          Expect.isNonEmpty order "the next is read"
                      })
          }

          testTask "the speakers are asked inside the page's run, so the DM screen has the questions (#46)" {
              let run = (new Diagnostics.Activity(DmScreen.rootName)).Start()

              let seen = ConcurrentQueue<string option>()

              let who: Voice.Who =
                  fun _ _ ->
                      Diagnostics.Activity.Current |> Option.ofObj |> Option.map _.SpanId.ToHexString() |> seen.Enqueue

                      Task.FromResult []

              do!
                  withStory (fun stories header ->
                      Voice.readPage
                          (Voice.start (recording (ConcurrentQueue())) who stories ignore)
                          header.Id
                          [ quoting ])

              run.Stop()
              Expect.equal (List.ofSeq seen) [ Some(run.SpanId.ToHexString()) ] "under the page's span"
          }

          testTask "a voice that breaks while speaking, or never answers, costs only the voice, and its clip goes (#46)" {
              // Sound, then a fault; or nothing until its deadline ends it.
              let breaking =
                  taskSeq {
                      yield Array.zeroCreate<byte> 100
                      failwith "the stream broke"
                  }

              let late =
                  taskSeq {
                      do! Task.FromCanceled(CancellationToken true)
                      yield Array.zeroCreate<byte> 100
                  }

              for fault in [ breaking; late ] do
                  do!
                      withStory (fun stories header ->
                          task {
                              let order, tokens = ConcurrentQueue<string>(), ConcurrentQueue<CancellationToken>()
                              let speaker = recording order

                              let voice =
                                  Voice.start
                                      { speaker with
                                          Speak =
                                              fun text clip first ct ->
                                                  tokens.Enqueue ct

                                                  if clip.IsSome then
                                                      order.Enqueue "tried"

                                                      Task.FromResult(
                                                          Ok
                                                              { Speech.Speech.Rate = 48_000
                                                                Speech.Speech.Pcm = fault }
                                                      )
                                                  else
                                                      speaker.Speak text clip first ct }
                                      (speaks keeper)
                                      stories
                                      ignore

                              let twice =
                                  { quoting with
                                      Narration =
                                          "The Keeper looks up. \"The bell is gone.\" He sits. \"Go home now.\"" }

                              do! Voice.readPage voice header.Id [ twice ]
                              let folder = Store.folder stories header.Id

                              Expect.equal
                                  (List.ofSeq order)
                                  [ "design: A man, stooped, grey robe"
                                    "say first: The Keeper looks up."
                                    "tried"
                                    "say: \"The bell is gone.\""
                                    "say: He sits."
                                    "say: \"Go home now.\"" ]
                                  "the narrator says it, and is not tried again"

                              Expect.equal
                                  (tokens |> Seq.distinct |> Seq.length)
                                  tokens.Count
                                  "a deadline for each try"

                              Expect.isFalse (File.Exists(Path.Combine(folder, Clips.path keeper))) "the clip is gone"
                              let audio = File.ReadAllBytes(Path.Combine(folder, "voice", $"{twice.Number}.wav"))
                              Expect.equal audio.Length (44 + 4 * 9_600) "nothing of the broken voice is kept"
                          })
          }

          testTask "a speaker that is away costs no one their clip (#46)" {
              do!
                  withStory (fun stories header ->
                      task {
                          let clip = Path.Combine(Store.folder stories header.Id, Clips.path keeper)
                          Store.writeWhole clip [| 1uy |]

                          let away: Speech.Speaker =
                              { recording (ConcurrentQueue()) with
                                  Speak = fun _ _ _ _ -> Task.FromResult(Error "the voice is not answering") }

                          do! Voice.readPage (Voice.start away (speaks keeper) stories ignore) header.Id [ quoting ]
                          Expect.isTrue (File.Exists clip) "kept"
                      })
          }

          testTask "a person outside the party speaks in one voice, designed once from their look and kept (#46)" {
              let! first, again, clip =
                  withStory (fun stories header ->
                      task {
                          let read () =
                              task {
                                  let order = ConcurrentQueue<string>()
                                  let voice = Voice.start (recording order) (speaks keeper) stories ignore
                                  do! Voice.readPage voice header.Id [ quoting ]
                                  return List.ofSeq order
                              }

                          let! first = read ()
                          let! again = read ()
                          let clip = Path.Combine(Store.folder stories header.Id, "clips", "chapel-keeper-he.wav")
                          return first, again, File.ReadAllText clip
                      })

              let reading =
                  [ "say first: The Keeper looks up."
                    "say as [A man, stooped, grey robe]: \"The bell is gone.\""
                    "say: he mutters." ]

              Expect.equal first ("design: A man, stooped, grey robe" :: reading) "designed, then spoken"
              Expect.equal again reading "the kept clip, no new design"
              Expect.equal clip "A man, stooped, grey robe" "kept in the story folder"
          }

          testTask "a voice of the character library is made once beside the card, and never deleted by a story (#654)" {
              let! first, again, kept, inStory =
                  withStory (fun stories header ->
                      task {
                          let card = Path.Combine(Store.folder stories header.Id, "keeper.voice-1.wav")
                          let own _ = Some(card, Some "droll")

                          let read breaks =
                              task {
                                  let order = ConcurrentQueue<string>()
                                  let speaker = recording order

                                  let speaker =
                                      { speaker with
                                          Speak =
                                              fun text clip first ct ->
                                                  if breaks && clip.IsSome then
                                                      Task.FromResult(Error "broken")
                                                  else
                                                      speaker.Speak text clip first ct }

                                  let voice = Voice.start speaker (speaks keeper) stories ignore |> Voice.withOwn own
                                  do! Voice.readPage voice header.Id [ quoting ]
                                  return List.ofSeq order
                              }

                          let! first = read false
                          let! _ = read true
                          let! again = read false
                          let inStory = Path.Combine(Store.folder stories header.Id, "clips", "chapel-keeper-he.wav")
                          return first, again, File.ReadAllText card, File.Exists inStory
                      })

              let reading =
                  [ "say first: The Keeper looks up."; "say as [droll]: \"The bell is gone.\""; "say: he mutters." ]

              Expect.equal first ("design: droll" :: reading) "designed from the card's words"
              Expect.equal again reading "the same voice after a page on which it broke"
              Expect.equal kept "droll" "kept beside the card"
              Expect.isFalse inStory "none of the story's own"
          }

          testTask "a he and a she of one name have a voice each on one page (#345)" {
              do!
                  withStory (fun stories header ->
                      task {
                          let she =
                              { keeper with
                                  Id = CharacterId "chapel-keeper-2"
                                  Name = "Chapel Keeper 2"
                                  Pronouns = Some Pronouns.She }

                          let both: Voice.Who =
                              fun pages _ ->
                                  List.zip (Speakers.quotes (List.last pages).Narration) [ keeper; she ]
                                  |> Task.FromResult

                          let page =
                              { quoting with
                                  Narration = "\"The bell is gone.\" he mutters.\n\"Then we go home.\" she says." }

                          let order = ConcurrentQueue<string>()
                          do! Voice.readPage (Voice.start (recording order) both stories ignore) header.Id [ page ]

                          Expect.equal
                              (order
                               |> Seq.filter (fun line -> line.Contains "[" || line.StartsWith "design")
                               |> List.ofSeq)
                              [ "design: A man, stooped, grey robe"
                                "design: A woman, stooped, grey robe"
                                "say as [A man, stooped, grey robe]: \"The bell is gone.\""
                                "say as [A woman, stooped, grey robe]: \"Then we go home.\"" ]
                              "each their own"
                      })
          }

          testTask "a child's clip is the highest of three takes, a failed one skipped; a grown-up has one (#345)" {
              let child = { keeper with Visual = "a skinny boy" }
              let low, high = tone 130.0, tone 280.0

              for who, takes, designs, kept, why in
                  [ child, [ Ok low; Ok high; Ok low ], 3, Some high, "the highest"
                    child, [ Error "silent"; Ok low; Ok high ], 3, Some high, "the first failed"
                    child, [ Ok low; Error "silent"; Error "silent" ], 3, Some low, "one came out"
                    child, List.replicate 3 (Error "silent"), 3, None, "none came out"
                    keeper, [ Ok low; Ok high; Ok high ], 1, Some low, "a grown-up" ] do
                  do!
                      withStory (fun stories header ->
                          task {
                              let asked = ConcurrentQueue takes

                              let speaker =
                                  { recording (ConcurrentQueue()) with
                                      Design =
                                          fun _ _ _ ->
                                              match asked.TryDequeue() with
                                              | true, take -> Task.FromResult take
                                              | _ -> failwith "asked too often" }

                              let voice = Voice.start speaker (speaks who) stories ignore
                              do! Voice.readPage voice header.Id [ quoting ]
                              let clip = Path.Combine(Store.folder stories header.Id, Clips.path who)
                              Expect.equal (3 - asked.Count) designs $"{why}: takes"

                              Expect.equal
                                  (if File.Exists clip then Some(File.ReadAllBytes clip) else None)
                                  kept
                                  $"{why}: kept"

                              // Whoever has a voice keeps it: no take is made again.
                              if kept.IsSome then
                                  asked.Clear()
                                  do! Voice.readPage voice header.Id [ quoting ]
                                  Expect.equal (File.ReadAllBytes clip) kept.Value $"{why}: still"
                          })
          }

          testTask "a player who goes on does not wait for the reading, and no more sound of it is made (#14)" {
              // The player comes while the second sentence is said, then the third, which is the page's last; the speaker
              // stops when told to, or does not hear of it.
              for during, stops in List.allPairs [ 2; 3 ] [ true; false ] do
                  do!
                      withStory (fun stories header ->
                          task {
                              let order, logged = ConcurrentQueue<string>(), ConcurrentQueue<Log.Note>()
                              let begun, finish = TaskCompletionSource(), TaskCompletionSource()
                              let speaker = recording order

                              // One sentence of two sounds, and the player comes between them.
                              let slow =
                                  { speaker with
                                      Speak =
                                          fun text clip first ct ->
                                              task {
                                                  let! speech = speaker.Speak text clip first ct

                                                  if order.Count <> during then
                                                      return speech
                                                  else
                                                      return
                                                          speech
                                                          |> Result.map (fun speech ->
                                                              { speech with
                                                                  Pcm =
                                                                      taskSeq {
                                                                          yield [| 1uy; 1uy |]
                                                                          begun.TrySetResult() |> ignore

                                                                          do!
                                                                              if stops then
                                                                                  finish.Task.WaitAsync ct
                                                                              else
                                                                                  finish.Task

                                                                          yield [| 2uy; 2uy |]
                                                                      } })
                                              } }

                              let voice = Voice.start slow nobody stories logged.Enqueue
                              let _, heard = Voice.listen (Voice.relayOf voice)
                              let noted = ConcurrentQueue<string>()
                              let plotter: Plots.Plotter = fun _ _ _ -> task { noted.Enqueue "plot" }

                              let page =
                                  { written with
                                      Narration =
                                          "The tide is out. The boats lie on their sides. A gull walks the sand." }

                              let engraver, turn = storedWith voice plotter stories header page
                              do! begun.Task.WaitAsync(TimeSpan.FromSeconds 10.0)

                              // The sentence is not over, and the player's turn begins. A speaker that stops needs no telling.
                              do! (Pictures.settled engraver).WaitAsync(TimeSpan.FromSeconds 10.0)
                              let! _ = turn
                              Expect.equal (List.ofSeq noted) [ "plot" ] "the page's other steps are done first"

                              if not stops then
                                  finish.SetResult()

                              let! last, sounds = untilOver heard []
                              Expect.stringContains last "unread" "told as unread, which is no fault"
                              Expect.equal sounds.Head [| 1uy; 1uy |] "nothing is heard of what came later"
                              Expect.equal order.Count during "and no other sentence"
                              Expect.isEmpty logged "nothing to log"
                              let stored = Expect.wantOk (Store.load stories header.Id) "loads"
                              Expect.isNone (List.last stored.Pages).Audio "nothing is saved"

                              // The reader asks for it later.
                              do! (Voice.readPage voice header.Id [ page ]).WaitAsync(TimeSpan.FromSeconds 10.0)
                              let stored = Expect.wantOk (Store.load stories header.Id) "loads"
                              Expect.isSome (List.last stored.Pages).Audio "read whole when asked for"
                          })
          }

          testTask "a page is not begun to be read once a player waits to go on" {
              do!
                  withStory (fun stories header ->
                      task {
                          let order = ConcurrentQueue<string>()
                          let voice = Voice.start (recording order) (speaks keeper) stories ignore
                          let goOn = TaskCompletionSource()
                          let waiting = Voice.hurried voice goOn.Task
                          do! (Voice.readPage voice header.Id [ quoting ]).WaitAsync(TimeSpan.FromSeconds 10.0)
                          Expect.isEmpty order "nothing said, and no voice made"
                          goOn.SetResult()
                          do! waiting
                          do! Voice.readPage voice header.Id [ quoting ]
                          Expect.isNonEmpty order "once nobody waits it is"
                      })
          }

          testTask "a line of the DM's that is never said does not hold a player who goes on (#594)" {
              let stuck: Speech.Speaker =
                  { recording (ConcurrentQueue()) with
                      Speak =
                          fun _ _ _ ct ->
                              task {
                                  do! Task.Delay(Timeout.Infinite, ct)
                                  return Error "never"
                              } }

              do!
                  withStory (fun stories header ->
                      task {
                          let logged = ConcurrentQueue<string>()
                          let voice = Voice.start stuck nobody stories (RPGGen.Engine.Log.text >> logged.Enqueue)
                          let line = Voice.sayLine voice header.Id "What does Bram do?"
                          do! Voice.hurried voice Task.CompletedTask
                          do! line.WaitAsync(TimeSpan.FromSeconds 5.0)
                          Expect.isEmpty logged "no fault to log"
                      })
          }

          testTask "a new page is read unless every open page is muted; one that is asked for is always read" {
              do!
                  withStory (fun stories header ->
                      task {
                          let order = ConcurrentQueue<string>()
                          let voice = Voice.start (recording order) (speaks keeper) stories ignore
                          let relay = Voice.relayOf voice

                          let isRead (read: Voice.Voice -> string -> Page list -> Task<unit>) =
                              task {
                                  order.Clear()
                                  do! read voice header.Id [ quoting ]
                                  return not order.IsEmpty
                              }

                          let readNew why expected =
                              task {
                                  let! read = isRead Voice.readNew
                                  Expect.equal read expected why
                              }

                          do! readNew "no page is open: it is saved for whoever comes" true
                          let first, messages = Voice.listen relay
                          do! readNew "one hears" true

                          while fst (messages.TryRead()) do
                              ()

                          Voice.mute relay first true
                          do! readNew "the only one is muted" false
                          let! told = messages.ReadAsync()

                          match told with
                          | Voice.Said said -> Expect.stringContains said "unread" "the page is told"
                          | Voice.Pcm _ -> failtest "a sound"

                          do! Voice.sayLine voice header.Id "What does Bram do?"
                          Expect.isEmpty order "nor is the DM's question said"
                          let! asked = isRead Voice.readPage
                          Expect.isTrue asked "the reader asked"
                          let second, _ = Voice.listen relay
                          do! readNew "another hears" true
                          Voice.leave relay second
                          do! readNew "that one has left" false
                          Voice.mute relay first false
                          do! readNew "the sound is on again" true
                      })
          }

          testTask "while muted, nobody's voice is made ahead" {
              do!
                  withStory (fun stories header ->
                      task {
                          let order = ConcurrentQueue<string>()
                          let voice = Voice.start (recording order) nobody stories ignore
                          let relay = Voice.relayOf voice
                          let listener, _ = Voice.listen relay
                          Voice.mute relay listener true
                          let _, turn = storedWith voice noPlot stories header (bringing [ called "Anna" ])
                          let! _ = turn
                          Expect.isEmpty order "no work for the voice"
                      })
          }

          testTask "a player who goes on ends a voice being made for the page, and nothing of it is kept (#345)" {
              for comesDuring in [ 1; 2 ] do
                  do!
                      withStory (fun stories header ->
                          task {
                              let child = { keeper with Visual = "a skinny boy" }
                              let started = TaskCompletionSource()
                              let order, designs = ConcurrentQueue<string>(), ConcurrentQueue<unit>()

                              let speaker =
                                  { recording order with
                                      Design =
                                          fun _ _ stop ->
                                              task {
                                                  designs.Enqueue()

                                                  if designs.Count = comesDuring then
                                                      started.SetResult()
                                                      do! Task.Delay(Timeout.Infinite, stop)

                                                  return Ok(tone 130.0)
                                              } }

                              let voice = Voice.start speaker (speaks child) stories ignore
                              let engraver, turn = storedWith voice noPlot stories header quoting
                              do! started.Task.WaitAsync(TimeSpan.FromSeconds 10.0)
                              do! (Pictures.settled engraver).WaitAsync(TimeSpan.FromSeconds 10.0)
                              let! _ = turn
                              Expect.equal designs.Count comesDuring "no other take"
                              Expect.isEmpty order "and the page is not read"

                              Expect.isFalse
                                  (File.Exists(Path.Combine(Store.folder stories header.Id, Clips.path child)))
                                  "no voice from fewer takes"
                          })
          }

          testTask
              "the narrator speaks for a person with no look yet, or whose clip is refused, or when nobody knows (#46)" {
              let plain =
                  { keeper with
                      Visual = PlayersView.publicLook }

              let refusing (order: ConcurrentQueue<string>) =
                  let speaker = recording order

                  { speaker with
                      Speak =
                          fun text clip first ct ->
                              match clip with
                              | Some _ -> Task.FromResult(Error "that voice cannot be used")
                              | None -> speaker.Speak text None first ct }

              let broken: Voice.Who = fun _ _ -> Task.FromException<_>(exn "the model is away")

              for speaker, who, reason in
                  [ recording, speaks plain, "no look"
                    refusing, speaks keeper, "cannot be used"
                    recording, broken, "the model is away" ] do
                  do!
                      withStory (fun stories header ->
                          task {
                              let order, logged = ConcurrentQueue<string>(), ConcurrentQueue<string>()

                              let voice =
                                  Voice.start (speaker order) who stories (RPGGen.Engine.Log.text >> logged.Enqueue)

                              do! Voice.readPage voice header.Id [ quoting ]

                              let audio =
                                  Path.Combine(Store.folder stories header.Id, "voice", $"{quoting.Number}.wav")

                              Expect.isTrue (File.Exists audio) $"{reason}: the page is read"
                              Expect.isFalse (order |> Seq.exists _.StartsWith("say as")) $"{reason}: by the narrator"
                              Expect.exists logged (fun line -> line.Contains reason) $"{reason}: logged"
                          })
          }

          testTask "a fork copies the clips of its people (#46)" {
              do!
                  withStory (fun stories header ->
                      task {
                          let person = (Evolve.ofPages before).Characters.Values |> Seq.head

                          let write name =
                              Store.writeWhole (Path.Combine(Store.folder stories header.Id, name)) [| 1uy |]

                          write (Clips.path person)
                          write "clips/a-stranger.wav"

                          let forked =
                              Expect.wantOk (Store.fork stories header.Id 0 7UL DateTimeOffset.UtcNow) "forked"

                          let has name = File.Exists(Path.Combine(Store.folder stories forked.Id, name))
                          Expect.isTrue (has (Clips.path person)) "a person of its pages"
                          Expect.isFalse (has "clips/a-stranger.wav") "nobody else"
                      })
          }

          testTask "after a tear-out only the clips of people still in the story are kept (#46)" {
              do!
                  withStory (fun stories header ->
                      task {
                          let story = Expect.wantOk (Store.load stories header.Id) "loads"
                          let person = story.World.Characters.Values |> Seq.head
                          let file name = Path.Combine(Store.folder stories header.Id, name)
                          Store.writeWhole (file (Clips.path person)) [| 1uy |]
                          Store.writeWhole (file "clips/a-stranger.wav") [| 1uy |]
                          Expect.isOk (Voice.pruneClips stories story) "pruned"
                          Expect.isTrue (File.Exists(file (Clips.path person))) "a person of the story"
                          Expect.isFalse (File.Exists(file "clips/a-stranger.wav")) "nobody else"
                      })
          }

          testTask "after a page's last step everybody here without a voice gets one, once (#445)" {
              do!
                  withStory (fun stories header ->
                      task {
                          let anna, bert = called "Anna", called "Bert"

                          let page =
                              bringing
                                  [ anna
                                    bert
                                    { called "Dead" with Life = Life.Dead }
                                    { called "Hidden" with
                                        Tags = Set [ "hidden" ] }
                                    { called "Plain" with
                                        Visual = PlayersView.publicLook }
                                    { called "Older" with Pronouns = None } ]

                          let order = ConcurrentQueue<string>()
                          let voice = Voice.start (recording order) nobody stories ignore
                          let plotter: Plots.Plotter = fun _ _ _ -> task { order.Enqueue "plot" }

                          let tell (event: Shared.TurnEvent) =
                              match event with
                              | Shared.Stage stage -> order.Enqueue stage
                              | _ -> ()

                          let _, turn = storedTelling tell voice plotter stories header page
                          let! _ = turn

                          Expect.equal
                              (order |> Seq.skipWhile ((<>) "plot") |> List.ofSeq)
                              [ "plot"; "noted"; "design: A man, the look of Anna"; "design: A man, the look of Bert" ]
                              "after the plot step, whose news the page hears first (#479), one at a time, and nobody else"

                          order.Clear()
                          let stored = Expect.wantOk (Store.load stories header.Id) "loads"
                          do! Voice.makeAhead voice header.Id stored.Pages
                          Expect.isEmpty order "none is made again"

                          do!
                              Voice.readPage
                                  (Voice.start (recording order) (speaks anna) stories ignore)
                                  header.Id
                                  [ quoting ]

                          Expect.isFalse (order |> Seq.exists _.StartsWith("design")) "nor before their first line"
                          Expect.exists order _.StartsWith("say as [A man, the look of Anna]") "which is in it"
                      })
          }

          testTask
              "someone whose look the page's own plot step writes has a voice after that page; a page finished later makes none (#445)" {
              do!
                  withStory (fun stories header ->
                      task {
                          let anna = called "Anna"

                          let page =
                              bringing
                                  [ { anna with
                                        Visual = PlayersView.publicLook } ]

                          let order = ConcurrentQueue<string>()
                          let voice = Voice.start (recording order) nobody stories ignore

                          // The look is only on disk, as Plots.recorder leaves it.
                          let plotter: Plots.Plotter =
                              fun header pages _ ->
                                  task {
                                      order.Enqueue "plot"
                                      let look = LookWritten(EntityRef.Character anna.Id, anna.Visual, "someone new")

                                      Expect.isOk
                                          (Store.appendPlot
                                              stories
                                              header.Id
                                              (List.last pages).Number
                                              (Evolve.ofPages pages).Notebook
                                              [ look ])
                                          "recorded"
                                  }

                          let engraver, turn = storedWith voice plotter stories header page
                          let! _ = turn

                          Expect.equal
                              (order |> Seq.skipWhile ((<>) "plot") |> List.ofSeq)
                              [ "plot"; "design: A man, the look of Anna" ]
                              "from the look just written"

                          // The server stopped before the plot step; it runs before the next turn, which must not wait for voices.
                          File.Delete(Path.Combine(Store.folder stories header.Id, Clips.path anna))
                          File.Delete(Path.Combine(Store.folder stories header.Id, "notebook.jsonl"))
                          order.Clear()
                          let stored = Expect.wantOk (Store.load stories header.Id) "loads"
                          let! _ = Pictures.finishLastPage engraver stories header stored.Pages ignore
                          Expect.equal (List.ofSeq order) [ "plot" ] "the plot step alone"
                      })
          }

          testTask "a player who goes on stops the voice made ahead: nothing of it is kept, and no other begins (#445)" {
              // Stopped during a first take, and during a child's second.
              for first, takes in
                  [ called "Anna", 1
                    { called "Abe" with
                        Visual = "a skinny boy" },
                    2 ] do
                  do!
                      withStory (fun stories header ->
                          task {
                              let started = TaskCompletionSource()
                              let designs = ConcurrentQueue<unit>()

                              let slow =
                                  { recording (ConcurrentQueue()) with
                                      Design =
                                          fun _ _ stop ->
                                              task {
                                                  designs.Enqueue()

                                                  if designs.Count = takes then
                                                      started.SetResult()
                                                      do! Task.Delay(Timeout.Infinite, stop)

                                                  return Ok(tone 200.0)
                                              } }

                              let logged = ConcurrentQueue<Log.Note>()
                              let people = [ first; called "Bert" ]
                              let clip person = Path.Combine(Store.folder stories header.Id, Clips.path person)
                              let voice = Voice.start slow nobody stories logged.Enqueue
                              let engraver, turn = storedWith voice noPlot stories header (bringing people)
                              do! started.Task.WaitAsync(TimeSpan.FromSeconds 5.0)
                              do! (Pictures.settled engraver).WaitAsync(TimeSpan.FromSeconds 5.0)
                              let! _ = turn
                              Expect.equal designs.Count takes "no other began"
                              Expect.isEmpty logged "it is no fault"
                              Expect.isFalse (people |> List.exists (clip >> File.Exists)) "nothing is kept"

                              let stored = Expect.wantOk (Store.load stories header.Id) "loads"

                              let quick =
                                  { slow with
                                      Design = fun _ _ _ -> Task.FromResult(Ok(tone 200.0)) }

                              do! Voice.makeAhead (Voice.start quick nobody stories ignore) header.Id stored.Pages
                              Expect.all people (clip >> File.Exists) "the next page makes them"
                          })
          }

          testTask "a voice that cannot be made ahead costs nobody else theirs (#445)" {
              do!
                  withStory (fun stories header ->
                      task {
                          let failing =
                              { recording (ConcurrentQueue()) with
                                  Design =
                                      fun description _ _ ->
                                          Task.FromResult(
                                              if description.Contains "Anna" then Error "silent" else Ok [| 1uy |]
                                          ) }

                          let logged = ConcurrentQueue<Log.Note>()
                          let voice = Voice.start failing nobody stories logged.Enqueue

                          let _, turn =
                              storedWith voice noPlot stories header (bringing [ called "Anna"; called "Bert" ])

                          let! result = turn
                          Expect.isOk result "the page"
                          let clip name = Path.Combine(Store.folder stories header.Id, Clips.path (called name))
                          Expect.isFalse (File.Exists(clip "Anna")) "none for her"
                          Expect.isTrue (File.Exists(clip "Bert")) "one for him"

                          Expect.exists
                              logged
                              (fun note -> note.What.Contains "anna" && note.Why = Some "silent")
                              "the reason is logged"
                      })
          }

          testTask "a park that never answers does not hold up the picture" {
              let stalled: Speech.Speaker =
                  { Speak =
                      fun _ _ _ _ ->
                          Task.FromResult(
                              Ok
                                  { Speech.Speech.Rate = 48_000
                                    Speech.Speech.Pcm = TaskSeq.singleton (Array.zeroCreate<byte> 2) }
                          )
                    Design = fun _ _ _ -> Task.FromResult(Error "none")
                    Park =
                      fun _ ->
                          task {
                              do! Task.Delay Timeout.Infinite
                              return Ok()
                          } }

              do!
                  withStory (fun stories header ->
                      task {
                          let logged = ConcurrentQueue<string>()

                          let voice = Voice.start stalled nobody stories (RPGGen.Engine.Log.text >> logged.Enqueue)

                          let engraver =
                              Pictures.engraver
                                  (Pictures.fake stories TimeSpan.Zero)
                                  (RPGGen.Engine.Log.text >> logged.Enqueue)
                              |> Pictures.withVoice voice

                          let turn =
                              Pictures.pageThenPicture
                                  engraver
                                  stories
                                  header
                                  before
                                  (writer (Ok written))
                                  ignore
                                  ignore
                                  CancellationToken.None

                          let! first = Task.WhenAny(turn, Task.Delay(TimeSpan.FromSeconds 10.0))
                          Expect.isTrue (obj.ReferenceEquals(first, turn)) "the page and its picture are done"
                          let loaded = Expect.wantOk (Store.load stories header.Id) "loads"
                          Expect.equal (List.last loaded.Pages).Image (Some "pages/1.png") "the picture was drawn"
                          Expect.exists logged (fun line -> line.Contains "could not be parked") "the stall is logged"
                      })
          } ]

/// A packer that keeps the samples behind FLAC's four bytes.
let private asFlac: Voice.Pack = fun wav _ -> Task.FromResult(Ok(Array.append "fLaC"B wav[44..]))

/// A page's audio files, by name.
let private audioFiles (stories: Store.StoriesRoot) (header: StoryHeader) =
    Directory.GetFiles(Path.Combine(Store.folder stories header.Id, "voice"))
    |> Array.map (Path.GetFileName >> string)
    |> Array.sort
    |> List.ofArray

let private audioOf (stories: Store.StoriesRoot) (id: string) =
    (List.last (Expect.wantOk (Store.load stories id) "loads").Pages).Audio

/// A voice whose pages are packed by `pack`, if there is one.
let private packing (pack: Voice.Pack option) (log: ConcurrentQueue<string>) stories =
    let voice =
        Voice.start (recording (ConcurrentQueue())) nobody stories (RPGGen.Engine.Log.text >> log.Enqueue)

    pack
    |> Option.map (fun pack -> Voice.withPack (TimeSpan.FromMilliseconds 200.0) pack voice)
    |> Option.defaultValue voice

[<Tests>]
let flacTests =
    testList
        "Voice saved as FLAC"
        [ testTask "a page is saved as FLAC when it can be packed, and its line says so" {
              do!
                  withStory (fun stories header ->
                      task {
                          Expect.isOk (Store.append stories header.Id written) "stored"
                          let log = ConcurrentQueue<string>()
                          let voice = packing (Some asFlac) log stories
                          let _, heard = Voice.listen (Voice.relayOf voice)
                          do! Voice.readPage voice header.Id (before @ [ written ])
                          let! said, _ = untilOver heard []
                          Expect.stringContains said "voice/1.flac" "the browsers are told the file"
                          Expect.equal (audioOf stories header.Id) (Some "voice/1.flac") "the line"
                          Expect.equal (audioFiles stories header) [ "1.flac" ] "one file"
                          Expect.isEmpty log "nothing to tell"
                      })
          }

          testTask "a page that cannot be packed is saved as a WAV" {
              let failures: (string * Voice.Pack) list =
                  [ "an older sidecar", (fun _ _ -> Task.FromResult(Error "the voice answered 404: Not Found"))
                    "a fault", (fun _ _ -> failwith "broken")
                    "no answer, whatever the token says", (fun _ _ -> TaskCompletionSource<_>().Task)
                    "no FLAC", (fun wav _ -> Task.FromResult(Ok wav)) ]

              for name, pack in failures do
                  do!
                      withStory (fun stories header ->
                          task {
                              Expect.isOk (Store.append stories header.Id written) "stored"
                              let log = ConcurrentQueue<string>()

                              let reading =
                                  Voice.readPage (packing (Some pack) log stories) header.Id (before @ [ written ])

                              do! reading.WaitAsync(TimeSpan.FromSeconds 10.0)
                              Expect.equal (audioOf stories header.Id) (Some "voice/1.wav") name
                              Expect.equal (audioFiles stories header) [ "1.wav" ] name
                              Expect.exists log (fun line -> line.Contains "kept as a WAV") name
                          })
          }

          testTask "a player who goes on while a page is packed does not wait: it is saved as a WAV" {
              do!
                  withStory (fun stories header ->
                      task {
                          Expect.isOk (Store.append stories header.Id written) "stored"
                          let asked = TaskCompletionSource TaskCreationOptions.RunContinuationsAsynchronously

                          let slow: Voice.Pack =
                              fun wav ct ->
                                  task {
                                      asked.TrySetResult() |> ignore
                                      do! Task.Delay(Timeout.InfiniteTimeSpan, ct)
                                      return Ok wav
                                  }

                          let log = ConcurrentQueue<string>()

                          let voice = packing None log stories |> Voice.withPack (TimeSpan.FromMinutes 5.0) slow

                          let reading = Voice.readPage voice header.Id (before @ [ written ])
                          do! asked.Task.WaitAsync(TimeSpan.FromSeconds 10.0)
                          do! (Voice.hurried voice reading).WaitAsync(TimeSpan.FromSeconds 10.0)
                          Expect.equal (audioOf stories header.Id) (Some "voice/1.wav") "saved"
                          Expect.isEmpty log "no fault"
                      })
          }

          testTask "a page read again leaves one file, of either kind" {
              for first, second, left in [ None, Some asFlac, "1.flac"; Some asFlac, None, "1.wav" ] do
                  do!
                      withStory (fun stories header ->
                          task {
                              Expect.isOk (Store.append stories header.Id written) "stored"
                              let log = ConcurrentQueue<string>()
                              do! Voice.readPage (packing first log stories) header.Id (before @ [ written ])
                              do! Voice.readPage (packing second log stories) header.Id (before @ [ written ])
                              Expect.equal (audioFiles stories header) [ left ] "the older file is gone"
                              Expect.equal (audioOf stories header.Id) (Some $"voice/{left}") "the newer line"
                          })
          }

          testTask "the older file stays when the new one's line cannot be written" {
              do!
                  withStory (fun stories header ->
                      task {
                          Expect.isOk (Store.append stories header.Id written) "stored"
                          let log = ConcurrentQueue<string>()
                          do! Voice.readPage (packing None log stories) header.Id (before @ [ written ])
                          let lines = Path.Combine(Store.folder stories header.Id, "voice.jsonl")
                          File.Delete lines
                          Directory.CreateDirectory lines |> ignore
                          do! Voice.readPage (packing (Some asFlac) log stories) header.Id (before @ [ written ])
                          Expect.contains (audioFiles stories header) "1.wav" "not lost"
                          Expect.exists log (fun line -> line.Contains "no audio") "told"
                      })
          }

          testTask "a fork copies the audio and a tear-out deletes it, of either kind" {
              for pack, file in [ None, "1.wav"; Some asFlac, "1.flac" ] do
                  do!
                      withStory (fun stories header ->
                          task {
                              Expect.isOk (Store.append stories header.Id written) "stored"
                              let log = ConcurrentQueue<string>()
                              do! Voice.readPage (packing pack log stories) header.Id (before @ [ written ])

                              let forked =
                                  Expect.wantOk (Store.fork stories header.Id 1 7UL DateTimeOffset.UtcNow) "forked"

                              Expect.equal (audioOf stories forked.Id) (Some $"voice/{file}") "the page's audio"
                              Expect.equal (audioFiles stories forked) [ file ] "the file copied"

                              Expect.isOk (Store.tearOut stories header.Id) "torn out"
                              Expect.isOk (Voice.deleteAudio stories header.Id 1) "deleted"
                              Expect.isEmpty (audioFiles stories header) "gone"
                              Expect.equal (audioFiles stories forked) [ file ] "the fork keeps its own"
                          })
          } ]
