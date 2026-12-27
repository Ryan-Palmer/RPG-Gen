/// #290: a party member's death is told by code, on its page and on every later one, whatever the model wrote.
module RPGGen.Engine.Tests.DeathsTests

open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

let private page number summary events =
    { NotebookPromptTests.blank number with
        Events = events
        Summary = summary
        Narration = "The rain falls." }

let private twoFailures = { Successes = 0; Failures = 2 }

/// The opening, then a page on which Mira falls and has failed two death saves.
let private dying =
    let world = Evolve.fold Evolve.empty setup

    [ page 0 "They came to the beach." setup
      page
          1
          "Mira lies unconscious."
          (Harm.damage world.Characters[miraId] world.Characters[miraId].Hp.Current Slashing "a wolf"
           @ [ DescriptionUpdated(EntityRef.Character miraId, "unconscious, breathing shallowly")
               DeathSaveRolled(miraId, twoFailures) ]) ]

let private died = dying @ [ page 2 "Bram kneels by her." [ LifeChanged(miraId, Dead) ] ]

let private chronicled (pages: Page list) =
    let last = List.last pages

    List.truncate (pages.Length - 1) pages
    @ [ { last with
            Chronicle =
                Some
                    { From = 0
                      ThesePages = "They fought."
                      WholeStory = "Mira remained unconscious." } } ]

let private sliceOf (pages: Page list) = Slice.stateSlice (Evolve.ofPages pages) pages

/// `name`'s lines in the party's sheet.
let private sheetOf (name: string) (slice: string) =
    (slice.Replace("\r", "").Split "\n\n")
    |> Array.collect _.Split("\n- ")
    |> Array.find _.StartsWith($"{name} [")

let private agent name (client: IChatClient) = Llm.agent client name "" 0.0f

/// Answers every structured request with `reply`.
let private answering (reply: string) =
    { new IChatClient with
        member _.GetResponseAsync(_, _, _) = Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))

        member _.GetStreamingResponseAsync(_, _, _) = failwith "not streamed"
        member _.GetService(_, _) = null
        member _.Dispose() = () }

let private resolution ops : Resolution =
    { Beat = "Mira's breath is shallow."
      Time = Moments 6
      Ops = ops
      Reply = None
      Illustration = { Shot = "Bram kneels"; Mood = "grim" }
      Summary = "Bram watches over the unconscious Mira." }

/// A turn on `dying` with the story seed `seed`, told in the words `told`: the page and what the turn told its watchers.
let private turnTold (told: string) (seed: uint64) ops =
    task {
        // Every side question fails (no server there), which keeps its default.
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))

        let engine = Shared.create http Llm.defaults
        let events = ResizeArray<Shared.TurnEvent>()

        let engine =
            { engine with
                Notebook = false
                Interpreter =
                    agent
                        "interpreter"
                        (answering (
                            Json.serialize
                                { Actions =
                                    [ { Actor = bramId
                                        Intent = "watch over her"
                                        Kind = NoRoll "watching" } ] }
                        ))
                Resolver = agent "resolver" (answering (Json.serialize (resolution ops)))
                Narrator = agent "narrator" (new NarrationTests.StubChat([ told ])) }

        let header =
            { PipelineTests.header with
                Seed = seed }

        let! page = Pipeline.turn engine header dying "Bram watches over her." events.Add CancellationToken.None
        return Expect.wantOk page "played", List.ofSeq events
    }

let private turn = turnTold "The rain falls on them both."

/// A story seed whose death save on page 2 ends with `wanted` for Mira.
let private seedWhere wanted =
    let world = Evolve.ofPages dying

    Seq.initInfinite uint64
    |> Seq.find (fun seed ->
        let _, events = Harm.pageDeathSaves seed 2 world world
        (Evolve.fold world events).Characters[miraId].Life = wanted)

let private times (part: string) (text: string) = text.Split(part).Length - 1

/// What the DM's steps and the Interpreter read of a guard, `life`, in a place the party is not in.
let private deadElsewhere life =
    let world = Evolve.fold Evolve.empty setup

    let away =
        { world.Locations[world.PartyLocation] with
            Id = LocationId "away"
            Name = "Away" }

    let guard =
        { world.Characters[bramId] with
            Id = CharacterId "guard"
            Name = "Guard"
            Kind = NonPlayer
            Location = away.Id }

    let events = setup @ [ LocationCreated away; CharacterCreated guard; LifeChanged(guard.Id, life) ]

    let pages =
        [ { page 0 "They came to the beach." events with
              Narration = "A guard stands watch." } ]

    let world = Evolve.ofPages pages
    [ Slice.stateSlice world pages; Slice.playersSlice (PlayersView.seen pages "" world) pages ]

[<Tests>]
let tests =
    testList
        "a party member's death is told (#290)"
        [ test "somebody dead in another place is marked there, and the living are not (#537)" {
              for slice in deadElsewhere Dead do
                  Expect.stringContains slice "people: Guard [guard] (dead)" "marked"

              for slice in deadElsewhere Alive do
                  Expect.isTrue
                      (slice.Contains "people: Guard [guard]" && not (slice.Contains "(dead)"))
                      "alive: as before"
          }

          testTask "the save that kills comes after the Resolver: the page, its watchers and the next page all say so" {
              let! (page: Page), (events: Shared.TurnEvent list) = turn (seedWhere Dead) []

              Expect.equal page.Summary "Bram watches over the unconscious Mira. Mira is dead." "the summary"
              Expect.equal page.Beat "Mira's breath is shallow. Mira is dead." "the beat"

              let shown =
                  events
                  |> List.choose (function
                      | Shared.Resolved(_, summary, _, _) -> Some summary
                      | _ -> None)

              Expect.equal shown [ page.Summary ] "what the open page shows is what is kept"

              Expect.stringContains
                  (sliceOf (dying @ [ page ]))
                  "2. Bram watches over the unconscious Mira. Mira is dead."
                  "later"
          }

          testTask
              "a page that tells the death only as an image ends with one plain sentence, live as it is kept (#296)" {
              let told = "Mira lay still. The light had left her eyes."
              let! (page: Page), (events: Shared.TurnEvent list) = turnTold told (seedWhere Dead) []

              let shown =
                  events
                  |> List.choose (function
                      | Shared.NarrationDelta text -> Some text
                      | _ -> None)
                  |> String.concat ""

              let paragraphs = page.Narration.Split "\n\n"
              Expect.equal paragraphs[0] told "the storyteller's words, untouched"
              Expect.equal paragraphs.Length 2 "and one paragraph more"
              Expect.stringContains paragraphs[1] "Mira" "her name"
              Expect.equal shown page.Narration "what the open page shows is what is kept"
              Expect.equal (List.last (Speech.sentences page.Narration)) paragraphs[1] "and the voice reads it, last"
          }

          testTask "a page that says it plainly, or on which nobody dies, is left as it is (#296)" {
              let plain = "Mira lay still. Her breathing had ceased."
              let! (page: Page), _ = turnTold plain (seedWhere Dead) []
              Expect.equal page.Narration plain "told already"

              for life in [ Down; Alive ] do
                  let! (page: Page), _ = turn (seedWhere life) []
                  Expect.equal page.Narration "The rain falls on them both." $"{life}"
          }

          test "what says a death plainly, and what does not (#296)" {
              let mira = (Evolve.ofPages died).Characters[miraId]

              for text in
                  [ "Mira was dead."
                    "Mira lay still. Then she was gone."
                    "Mira fell. The rain came down. Her breathing had simply ceased."
                    "The silence of the dead lay where Mira had stood."
                    "Mira drew back, but her life had already departed." ] do
                  Expect.isTrue (Deaths.isPlain text mira) text

              for text in
                  [ "The light left Mira's eyes."
                    "Mira lay still, her life slipping away."
                    "Mira plunged into the void."
                    // Somebody else's death, on her sentence.
                    "Mira struck once more, and the wolf died."
                    "Mira drove the blade in. The goblin was dead."
                    "Mira fell. The beast's breathing had ceased."
                    // Spoken: a friend may be wrong.
                    "Mira lay still. \"She was dead before I came,\" said Bram."
                    "Nobody saw. Bram was dead." ] do
                  Expect.isFalse (Deaths.isPlain text mira) text

              let bandit = "Mira lunged. He was dead before he hit the ground."

              Expect.isFalse
                  (Deaths.isPlain
                      bandit
                      { mira with
                          Pronouns = Some Pronouns.She })
                  "not hers (#479)"

              Expect.isTrue
                  (Deaths.isPlain
                      bandit
                      { mira with
                          Pronouns = Some Pronouns.He })
                  "his"
          }

          test "two deaths in a story are not told in the same words, nor any of the first six (#296)" {
              let mira = (Evolve.ofPages died).Characters[miraId]
              let bram = (Evolve.ofPages died).Characters[bramId]
              let first seed = Deaths.lastWord seed dying [ mira ] "The rain falls."
              let second seed = Deaths.lastWord seed died [ { bram with Name = "Mira" } ] "The rain falls."

              for seed in [ 0UL .. 11UL ] do
                  Expect.isSome (first seed) "told"
                  Expect.notEqual (first seed) (second seed) $"seed {seed}"

              let six = [ 0UL .. 5UL ] |> List.map first |> List.distinct
              Expect.equal six.Length 6 "six ways"

              // Each must itself be plain, or a reader is no better off.
              let both =
                  [ 0UL .. 5UL ] |> List.map (fun seed -> Deaths.lastWord seed dying [ mira; bram ] "It rains.")

              for sentence in List.choose id both do
                  Expect.stringContains sentence "Mira and Bram" sentence
                  Expect.isFalse (sentence.Contains "Bram was") $"two are not one: {sentence}"
          }

          test "only those the page leaves in doubt are named (#296)" {
              let characters = (Evolve.ofPages died).Characters
              let party = [ characters[miraId]; characters[bramId] ]
              let sentence = Deaths.lastWord 0UL dying party "Mira was dead. Bram tumbled into the dark."
              Expect.equal sentence (Some "Bram did not live through it.") "Bram alone"
              Expect.isNone (Deaths.lastWord 0UL dying [] "The rain falls.") "nobody died"
          }

          testTask "nobody who lives is called dead: a save that holds, a natural 20" {
              for life in [ Down; Alive ] do
                  let! (page: Page), _ = turn (seedWhere life) []
                  Expect.equal page.Summary "Bram watches over the unconscious Mira." $"{life}: as written"
                  Expect.equal page.Beat "Mira's breath is shallow." $"{life}: as written"
          }

          testTask "a member healed on the page does not die on it, whatever the die would have said" {
              let heal = Heal(miraId, "a healing potion", HealSize.Light)
              let! (page: Page), _ = turn (seedWhere Dead) [ heal ]
              let after = Evolve.ofPages (dying @ [ page ])
              Expect.equal after.Characters[miraId].Life Alive "awake"
              Expect.isFalse (page.Summary.Contains "is dead") "not told as dead"
              Expect.isFalse ((sliceOf (dying @ [ page ])).Contains "DEAD") "nor later"
          }

          test "the dead are told once each, and only on their own page" {
              let before, after = Evolve.ofPages dying, Evolve.ofPages died
              Expect.equal (Deaths.between before after |> List.map _.Name) [ "Mira" ] "Mira, on page 2"
              Expect.isEmpty (Deaths.between after after) "not again on page 3"
              Expect.isEmpty (Deaths.between before before) "nobody"
              Expect.equal (Deaths.toldAfter [] "As written.") "As written." "unchanged"

              let both = Deaths.toldAfter [ after.Characters[miraId]; after.Characters[bramId] ] "They fall."

              Expect.equal both "They fall. Mira is dead. Bram is dead." "one sentence each"
          }

          test "a dead member's sheet says only dead; the living and the downed keep theirs" {
              let downed = sheetOf "Mira" (sliceOf dying)
              Expect.stringContains downed "DOWN at 0 HP" "down"
              Expect.stringContains downed "Unconscious" "with her conditions"
              Expect.stringContains downed "Now: unconscious, breathing shallowly" "and description"

              let dead = sheetOf "Mira" (sliceOf died)
              Expect.stringContains dead "conditions: DEAD" "dead"
              Expect.stringContains dead "Now: dead." "now"

              for word in [ "Unconscious"; "Prone"; "breathing" ] do
                  Expect.isFalse (dead.Contains word) word

              let bram slice = sheetOf "Bram" slice
              Expect.equal (bram (sliceOf died)) (bram (sliceOf dying)) "Bram's is as it was"
          }

          test "the chronicle cannot lose a death, and one after its last page is told by the page's own summary" {
              let line = "Mira died on page 2."
              Expect.equal (times line (sliceOf (chronicled died))) 1 "under the chronicle"
              Expect.isFalse ((sliceOf died).Contains line) "not where the pages speak for themselves"
              let since = chronicled dying @ [ List.last died ]
              Expect.isFalse ((sliceOf since).Contains line) "nor for a page the chronicle does not cover"
          }

          test "tearing out the page takes the death with it" {
              let torn = died |> List.truncate 2
              Expect.isEmpty (Deaths.ofPages torn) "nobody is dead"
              Expect.isFalse ((sliceOf (chronicled torn)).Contains "died on page") "no line"
              Expect.isFalse ((sliceOf torn).Contains "DEAD") "she is down again"
          }

          test "a story saved before this: its summary has no line, but the sheet and the chronicle's line say it" {
              // `died` is such a story: its page 2 says only "Bram kneels by her."
              let reread = died |> List.map (Json.serialize >> Json.deserialize<Page> >> Result.defaultWith failwith)

              Expect.equal (Deaths.ofPages reread |> List.map snd) [ 2 ] "read from the log"
              Expect.stringContains (sliceOf reread) "conditions: DEAD" "the sheet"
              Expect.stringContains (sliceOf (chronicled reread)) "Mira died on page 2." "the chronicle"
          }

          test "an order to the dead is refused as such; to the downed as before" {
              let refusal pages =
                  let action =
                      { Actor = miraId
                        Intent = "stand"
                        Kind = NoRoll "standing" }

                  (Mechanics.run (Rng.fixedRolls []) (Evolve.ofPages pages) [ action ]).Rolls

              Expect.equal (refusal died) [ Refused(miraId, "Mira is dead") ] "dead"
              Expect.equal (refusal dying) [ Refused(miraId, "Mira cannot act right now") ] "down"
          } ]
