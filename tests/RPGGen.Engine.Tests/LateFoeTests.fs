/// A blow or a spell at a foe whom the page's own answer makes (docs/design/real-monsters.md, section 7), through whole turns.
module RPGGen.Engine.Tests.LateFoeTests

open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

let private start = Evolve.fold Evolve.empty setup
let private mira = CharacterId "mira"
let private wolf = CharacterId "marsh-wolf"
let private slots = Spellcasting.slotPool 1

let private tam =
    { start.Characters[mira] with
        Id = CharacterId "old-tam"
        Name = "Old Tam"
        Kind = NonPlayer
        Attitude = Indifferent
        Concept = "a fisherman" }

/// The story so far: Mira is a wizard here, with one spell and two slots for it.
let private pages =
    [ { NotebookPromptTests.blank 0 with
          Events =
              setup
              @ [ CharacterCreated tam
                  CharacterCreated
                      { start.Characters[mira] with
                          Class = Some "wizard"
                          Equipped = Set.empty }
                  SpellsSet(mira, Set [ "burning-hands" ])
                  ResourceGranted(
                      mira,
                      slots,
                      { Current = 2
                        Max = 2
                        Recharge = OnLongRest }
                  ) ]
          Narration = "The tide went out, and the sand lay wet and empty. Old Tam mended a net." } ]

/// An agent whose replies come one after another, the last again and again; None breaks the call.
let private inTurn name (replies: string option list) =
    let asked = ref 0

    let next () =
        let index = Interlocked.Increment asked - 1

        match replies[min index (replies.Length - 1)] with
        | Some reply -> reply
        | None -> raise (HttpRequestException "the model has stopped")

    let client =
        { new IChatClient with
            member _.GetResponseAsync(_, _, _) = Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, next ())))

            member _.GetStreamingResponseAsync(messages, _, _) =
                (new NarrationTests.StubChat([ next () ]) :> IChatClient).GetStreamingResponseAsync(messages)

            member _.GetService(_, _) = null
            member _.Dispose() = () }

    Llm.agent client name "" 0.0f, asked

let private creature name =
    CreateCharacter
        { Name = name
          Pronouns = Some Pronouns.It
          Concept = "a wolf"
          Visual = "a gaunt grey wolf"
          Description = "a gaunt grey wolf"
          StatBlock = Some "wolf"
          Attitude = Hostile
          Place = Place "here"
          Carrying = [] }

let private shot: Shot =
    { Shot = "Mira on the sand"
      Mood = "grim" }

let private plain (ops: Op list) =
    let resolution: Resolution =
        { Beat = "A wolf comes out of the reeds."
          Reply = None
          Time = Moments 6
          Ops = ops
          Illustration = shot
          Summary = "A wolf came." }

    Some(Json.serialize resolution)

let private round =
    let resolution: RoundResolution =
        { Turns = []
          Reply = None
          Ops = []
          Illustration = shot
          Summary = "Mira fought the wolf." }

    Some(Json.serialize resolution)

let private act intent kind : PlannedAction =
    { Actor = mira
      Intent = intent
      Kind = kind }

type private Played =
    { Page: Result<Page, string>
      Told: TurnEvent list
      Answers: int }

/// One whole turn; every side question goes unanswered but the cast question.
let private turn (input: string) (acts: PlannedAction list) caster (answers: string option list) =
    task {
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))
        let resolver, asked = inTurn "resolver" answers
        let told = ConcurrentQueue<TurnEvent>()

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = DrawnInTests.agent "interpreter" (Json.serialize { Actions = acts })
                Caster = fst (inTurn "caster" caster)
                Resolver = resolver
                Narrator = DrawnInTests.agent "narrator" "Something moves on the wet sand." }

        let! page =
            task {
                try
                    return! Pipeline.turn engine PipelineTests.header pages input told.Enqueue CancellationToken.None
                with :? HttpRequestException as broken ->
                    return Error broken.Message
            }

        return
            { Page = page
              Told = List.ofSeq told
              Answers = asked.Value }
    }

let private stab = act "Mira stabs the marsh wolf" (Attack(tam.Id, None))
let private stabbed = turn "Mira stabs the marsh wolf" [ stab ] [ None ]

let private made (page: Page) =
    page.Events
    |> List.choose (function
        | CharacterCreated one -> Some one.Id
        | _ -> None)

let private refusals (page: Page) = page.Rolls |> List.filter _.IsRefused

let private dice (played: Played) =
    played.Told
    |> List.choose (function
        | Rolled text -> Some text
        | _ -> None)

[<Tests>]
let tests =
    testList
        "a foe whom the page's own answer makes"
        [ testTask "a blow at them is rolled: the foe comes first, and the first try leaves nothing on the page" {
              let! played = stabbed [ plain [ creature "Marsh Wolf" ]; round ]
              let page = Expect.wantOk played.Page "played"
              Expect.equal (made page) [ wolf ] "made once"
              Expect.isTrue page.Events.Head.IsCharacterCreated "first"
              Expect.isSome page.Round "a round"
              Expect.isEmpty (refusals page) "no refusal stays"

              Expect.isTrue
                  (page.Rolls
                   |> List.exists (function
                       | Attacked(who, whom, _, _, _, _, _, _) -> who = mira && whom = wolf
                       | _ -> false))
                  "the blow has its die"

              Expect.equal page.Timings["latefoe"] 1.0 "counted"
              Expect.equal played.Answers 2 "the storyteller answers twice, and no more"
          }

          testTask "the reader is told of one page, and the first dice are taken back before the second" {
              let! played = stabbed [ plain [ creature "Marsh Wolf" ]; round ]

              match dice played with
              | [ first; ""; second ] ->
                  Expect.stringContains first "no wolf here" "the refusal"
                  Expect.isFalse (second.Contains "no wolf here") "gone"
              | other -> failtestf "%A" other

              let count test = played.Told |> List.filter test |> List.length
              Expect.equal (count _.IsResolved, count _.IsPageReady) (1, 1) "one answer and one page"
          }

          testTask "a spell at them spends one slot" {
              let cast = act "Mira casts Burning Hands at the marsh wolf" (Cast(SpellId "burning-hands", [ tam.Id ]))

              let! played =
                  turn
                      "Mira casts Burning Hands at the marsh wolf"
                      [ cast ]
                      [ None ]
                      [ plain [ creature "Marsh Wolf" ]; round ]

              let page = Expect.wantOk played.Page "played"
              Expect.equal (refusals page) [] "cast"

              Expect.equal
                  (page.Events
                   |> List.choose (function
                       | ResourceSet(who, pool, left) when who = mira && pool = slots -> Some left
                       | _ -> None))
                  [ 1 ]
                  "one of two"
          }

          testTask "a spell that the words name and that was read as a blow is cast" {

              let onWolf =
                  Json.serialize
                      {| Answer = "OnPeople"
                         People = [ "marsh-wolf" ] |}

              let blow = act "Mira sends a cone of flames at the marsh wolf" (Attack(tam.Id, None))

              let! played =
                  turn
                      "Mira casts Burning Hands at the marsh wolf"
                      [ blow ]
                      [ Some onWolf ]
                      [ plain [ creature "Marsh Wolf" ]; round ]

              let page = Expect.wantOk played.Page "played"

              Expect.isTrue
                  (page.Actions |> List.exists (fun one -> one.Kind = Cast(SpellId "burning-hands", [ wolf ])))
                  $"%A{page.Actions}"
          }

          testTask "an act whose words name somebody else, or two new foes, leave the page as it was" {
              for ops in [ [ creature "Tall Stranger" ]; [ creature "Marsh Wolf"; creature "Black Marsh Wolf" ] ] do
                  let! (played: Played) = stabbed [ plain ops; round ]
                  let page = Expect.wantOk played.Page "played"
                  Expect.isNone page.Round "no round"
                  Expect.equal page.Timings["latefoe"] 0.0 "not counted"
                  Expect.equal (dice played).Length 1 "one set of dice"
          }

          testTask "a band that the answer makes is several on the page that is played again" {
              let gang =
                  match creature "The Toll-Takers" with
                  | CreateCharacter spec ->
                      CreateCharacter
                          { spec with
                              Pronouns = None
                              Concept = "a gang who take a toll"
                              Visual = "rough men in leather aprons"
                              Description = "rough men in leather aprons"
                              StatBlock = Some "bandit" }
                  | other -> other

              let input = "Mira stabs the nearest of the toll-takers"
              let! played = turn input [ act input (Attack(tam.Id, None)) ] [ None ] [ plain [ gang ]; round ]
              let page = Expect.wantOk played.Page "played"
              let after = Evolve.ofPages (pages @ [ page ])
              let others = (Expect.wantSome (List.tryHead after.Bands) "a band").Others
              Expect.isNonEmpty others "with others"
              Expect.equal page.Timings["band"] (float others.Length) "each came once"
              Expect.equal page.Timings["latefoe"] 1.0 "played again once"
          }

          testTask "a turn that breaks between the two tries writes nothing, and sent again it is one page" {
              let! broken = stabbed [ plain [ creature "Marsh Wolf" ]; None ]
              Expect.isError broken.Page "it failed"
              Expect.isFalse (broken.Told |> List.exists _.IsPageReady) "no page"
              Expect.equal (dice broken |> List.tryItem 1) (Some "") "nor the first dice"

              let! again = stabbed [ plain [ creature "Marsh Wolf" ]; round ]
              let! whole = stabbed [ plain [ creature "Marsh Wolf" ]; round ]
              let events (played: Played) = (Expect.wantOk played.Page "played").Events
              Expect.equal (events again) (events whole) "the same dice, the same page"
          } ]
