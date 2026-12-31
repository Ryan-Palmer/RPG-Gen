/// The `skirmish` cassette (#99): two wolves on the compass beach and a fight played to its end, replayed with no GPU.
/// Round pages change with any prompt or schema change of a fight's calls; re-record with
///   dotnet run --project src/RPGGen.Eval -- play --skirmish --record tests/RPGGen.Engine.Tests/cassettes/skirmish
/// (delete the old folder first).
module RPGGen.Engine.Tests.SkirmishTests

open System
open System.IO
open System.Threading
open Expecto
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

let private cassette = Path.Combine(AppContext.BaseDirectory, "cassettes", "skirmish")

/// The header `play` records with.
let private header: StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = "skirmish"
      Title = "replay"
      Seed = Samples.skirmishSeed
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

/// `inputs` played on from `pages`.
let private playOn (inputs: string list) (pages: Page list) : Threading.Tasks.Task<Page list> =
    task {
        use http = Cassette.httpClient (Cassette.Replay cassette)
        let engine = Shared.create http Llm.defaults

        return!
            TaskSeq.ofList inputs
            |> TaskSeq.foldAsync
                (fun (pages: Page list) input ->
                    task {
                        let! turn = Pipeline.turn engine header pages input ignore CancellationToken.None
                        return pages @ [ Expect.wantOk turn $"the turn '{input}' replays" ]
                    })
                pages
    }

let private playAll () : Threading.Tasks.Task<Page list> =
    task {
        use http = Cassette.httpClient (Cassette.Replay cassette)
        let engine = Shared.create http Llm.defaults
        let! opening = Pipeline.opening engine Samples.compass ignore CancellationToken.None

        let first =
            Expect.wantOk (opening |> Result.bind (Samples.withSetup Samples.skirmishSetup)) "the opening replays"

        return! playOn Samples.skirmishScript [ first ]
    }

let private roundKeys = [ "foefallbacks"; "harmdropped"; "xpdropped"; "pronedropped" ]

/// How many recorded questions have this rule. By the messages: the file escapes the "&" of "D&D".
let private recorded (rule: string) =
    Directory.GetFiles(cassette, "*.json")
    |> Array.choose (File.ReadAllText >> Json.deserialize<Cassette.Entry> >> Result.toOption)
    |> Array.filter (fun entry -> LineBreakTests.messages entry.Request |> List.exists _.Contains(rule))
    |> Array.length

[<Tests>]
let tests =
    testList
        "skirmish (cassette)"
        [ testTask "whom a blow is at that finds nobody is answered on the recording" {
              // A miss reads as "no odds" and changes nothing, so a question with no recording would go unseen here.
              let! (pages: Page list) = playAll ()

              Expect.isGreaterThanOrEqual
                  (float (recorded WhomPrompts.rule))
                  (pages.Tail |> List.sumBy (fun page -> page.Timings["whomasked"]))
                  "re-record skirmish after a change to the question"
          }

          testTask "no companion question is asked on the recording (#224)" {
              // A miss reads as "no odds" and changes nothing, so an asked question would go unseen here.
              let! (pages: Page list) = playAll ()

              Expect.equal
                  (pages.Tail |> List.sumBy (fun page -> page.Timings["companionasked"]))
                  0.0
                  "re-record skirmish once one is asked"
          }

          testTask "no fist question is asked on the recording (#543)" {
              // A miss reads as "no odds" and leaves the fist, so an asked question would go unseen here.
              let! (pages: Page list) = playAll ()

              Expect.equal
                  (pages.Tail |> List.sumBy (fun page -> page.Timings["fistasked"]))
                  0.0
                  "re-record skirmish once one is asked"
          }

          testTask "five pages torn out of the stored story and played with the same words are the same pages (#582)" {
              let! (pages: Page list) = playAll ()
              let folder = CassetteTests.tempFolder ()
              let root = Store.StoriesRoot folder
              Expect.wantOk (Store.create root header) "created"

              for page in pages do
                  Expect.wantOk (Store.append root header.Id page) "stored"

              for _ in 1..5 do
                  Expect.wantOk (Store.tearOut root header.Id) "torn out"

              let torn = Expect.wantOk (Store.load root header.Id) "loads"
              Directory.Delete(folder, true)
              let before = List.truncate (pages.Length - 5) pages
              Expect.isNonEmpty before.Tail "a turn page is left"
              Expect.equal torn.World (Evolve.ofPages before) "the world of the page before them"

              let! (again: Page list) = playOn (pages |> List.skip before.Length |> List.map _.Input) torn.Pages
              let untimed (page: Page) = { page with Timings = Map.empty }
              Expect.equal (again |> List.map untimed) (pages |> List.map untimed) "the same dice, events and words"
          }

          testTask "the strike question is answered on the recording (#509)" {
              // A miss reads as "no odds" and keeps the attack, so a question with no recording would go unseen here.
              let! (pages: Page list) = playAll ()
              let asked = pages.Tail |> List.sumBy (fun page -> page.Timings["strikeasked"])

              Expect.isGreaterThan (recorded QuestionPrompts.settingRule) 0 "a recorded question is found by its rule"
              Expect.isGreaterThan asked 0.0 "a party attack outside a fight is asked about"

              Expect.isGreaterThanOrEqual
                  (float (recorded QuestionPrompts.strikeRule))
                  asked
                  "re-record skirmish after a change to the strike question"
          }

          testTask "the spare question is answered on the recording (#546)" {
              // A miss reads as "no odds" and the foe dies, so a question with no recording would go unseen here.
              let! (pages: Page list) = playAll ()

              Expect.isGreaterThanOrEqual
                  (float (recorded QuestionPrompts.spareRule))
                  (pages.Tail |> List.sumBy (fun page -> page.Timings["spareasked"]))
                  "re-record skirmish: a hero's melee blow kills in it"
          }

          testTask "every turn page carries the picture cast choice (#183: the cast question replays)" {
              // A cassette miss reads as "no odds" (Llm.firstWordOdds), which would leave Cast None silently.
              let! (all: Page list) = playAll ()

              Expect.isTrue
                  (all |> List.skip 1 |> List.forall _.Cast.IsSome)
                  "Cast is Some on every turn page: re-record skirmish after a cast prompt change"
          }

          testTask "the picture's setting is answered on the recording (#373: the setting questions replay)" {
              // A cassette miss reads as "no odds", which would leave Setting None silently. An unclear answer is None too,
              // so not every page is held to it.
              let! (pages: Page list) = playAll ()
              let answered = pages |> List.filter _.Setting.IsSome |> List.length

              Expect.isGreaterThan
                  (2 * answered)
                  pages.Length
                  "most pages have a Setting: re-record skirmish after a change to the setting questions"
          }

          testTask "a party attack starts a fight that plays to its end" {
              let! all = playAll ()

              // The party's fight: up to the page it ends on, and the page after. The script's later lines may meet a
              // new foe the Resolver brings in (since #27's Sneak Attack the fight ends by round 3, and the 10 Dec
              // recording's leftover "We keep fighting." met a Shadow Wolf): that is another fight.
              let ended = all |> List.findIndex (fun page -> page.Events |> List.exists _.IsFightEnded)
              Expect.isLessThan ended (all.Length - 1) "the fight ends before the script does"
              let pages = all |> List.take (ended + 2)
              let events = pages |> List.collect _.Events
              let rounds = pages |> List.filter _.Round.IsSome
              Expect.equal (events |> List.filter _.IsFightBegan |> List.length) 1 "one fight began"
              Expect.equal (events |> List.filter _.IsFightEnded |> List.length) 1 "and ended"
              Expect.isGreaterThanOrEqual rounds.Length 2 "at least two round pages"
              Expect.equal pages[1].Round (Some 1) "the attack's page is round 1"
              Expect.equal (rounds |> List.choose _.Round) [ 1 .. rounds.Length ] "rounds in order"
              Expect.isNone (Evolve.ofPages pages).Combat "no fight runs after it"
              Expect.isNone (List.last pages).Round "the next page is after the fight"

              // The orders call's checks are traced on a round page played from orders (#259).
              let ordered =
                  List.zip
                      (pages
                       |> List.scan (fun before page -> Evolve.fold before page.Events) Evolve.empty
                       |> List.take pages.Length)
                      pages
                  |> List.filter (fun (before, page) -> before.Combat.IsSome && page.Round.IsSome)
                  |> List.choose (fun (_, page) -> page.Interpreted)

              Expect.isNonEmpty ordered "round pages from orders carry a trace"

              for trace in ordered do
                  let guards = trace.Guards |> List.map _.Guard
                  Expect.contains guards "dropForTheFallen" "the fallen check"
                  Expect.contains guards "settleTrivial" "and settleTrivial, last of the order checks"
          }

          testTask
              "words that give nobody an act: the DM asks about everyone who can act, and nothing is written (#297)" {
              let! all = playAll ()
              let http = Cassette.httpClient (Cassette.Replay cassette)
              let engine = Shared.create http Llm.defaults
              let events = Collections.Concurrent.ConcurrentQueue<Shared.TurnEvent>()

              let! turned =
                  Pipeline.turnOrAsk
                      engine
                      header
                      (List.take 2 all)
                      (Shared.PlayerTurn.first Samples.skirmishScript[1])
                      events.Enqueue
                      CancellationToken.None

              http.Dispose()
              Expect.equal turned (Ok(Shared.DmAsks("What do Mira and Bram do?", None))) "both, by name"
              Expect.isTrue (events |> Seq.forall _.IsStage) "no dice, no page"

              // Answered with nothing more, the page is written: code's defaults for both, no orders of the model's.
              let page = all[2]
              Expect.equal page.Timings["actnone"] 1.0 "read as giving nobody an act"
              Expect.isNone page.Interpreted "no orders call"
              Expect.equal (page.Defaulted |> Option.map List.length) (Some 2) "both on code's default"
          }

          testTask "a command that leaves a hero out: the DM asks about them, with no model call (#297)" {
              // Only the opening is replayed; a request the recording does not hold would fail the turn.
              let http = Cassette.httpClient (Cassette.Replay cassette)
              let engine = Shared.create http Llm.defaults
              let! opening = Pipeline.opening engine Samples.compass ignore CancellationToken.None

              let first =
                  Expect.wantOk (opening |> Result.bind (Samples.withSetup Samples.skirmishSetup)) "the opening replays"

              let world = Evolve.ofPages [ first ]

              let foe =
                  World.present world
                  |> List.find (fun character -> character.Kind = NonPlayer && character.Life = Alive)

              let combatant id side zone =
                  { Id = id
                    Side = side
                    Initiative = 10
                    Zone = zone }

              let fight =
                  FightBegan
                      { Round = 1
                        Order =
                          (world.Party |> List.map (fun id -> combatant id PartySide None))
                          @ [ combatant foe.Id FoeSide (Some Close) ]
                        Timers = []
                        StartedOnPage = 0
                        Fled = None
                        Edges = None }

              let page =
                  { first with
                      Events = first.Events @ [ fight ] }

              let ask input =
                  Pipeline.turnOrAsk
                      engine
                      header
                      [ page ]
                      (Shared.PlayerTurn.first input)
                      ignore
                      CancellationToken.None

              let! alone = ask $"/attack {Id.character foe.Id}"
              Expect.equal alone (Ok(Shared.DmAsks("What does Bram do?", None))) "Mira attacks, Bram has nothing"

              let! refused = ask "/attack nobody-here"
              http.Dispose()
              Expect.isError refused "a command that does not fit is refused, not asked about"
          }

          testTask "round pages keep every invariant, carry their counts, and take no harm or XP from the Resolver" {
              let! pages = playAll ()
              let worlds = pages |> List.scan (fun before page -> Evolve.fold before page.Events) Evolve.empty

              for (before, after), page in List.zip (List.pairwise worlds) pages do
                  Expect.equal (Invariants.check before after) [] $"page {page.Number}"
                  Expect.equal (Invariants.checkPage before page) [] $"page {page.Number} turns"

                  match before.Combat, page.Round with
                  | _, Some _ ->
                      for key in roundKeys do
                          Expect.isTrue (page.Timings.ContainsKey key) $"page {page.Number} records {key}"

                      // A foe who was not Hostile turns so before the fight begins.
                      let fight =
                          page.Events
                          |> List.tryPick (function
                              | FightBegan combat -> Some combat
                              | _ -> None)
                          |> Option.orElse before.Combat
                          |> Option.get

                      let inFight id = fight.Order |> List.exists (fun combatant -> combatant.Id = id)

                      let losers =
                          page.Rolls
                          |> List.choose (function
                              | Contested(_, _, opponent, _, true) -> Some opponent
                              | _ -> None)

                      for op in page.Requested do
                          match op with
                          | Damage(who, _, _, _) ->
                              Expect.isFalse (inFight who) $"page {page.Number}: no Resolver harm to {who}"
                          | AwardXp _ -> failtestf "page %d: the Resolver's AwardXp was kept" page.Number
                          | AddCondition(who, Prone, _) when inFight who ->
                              Expect.contains losers who $"page {page.Number}: Prone only for a contest's loser (#117)"
                          | _ -> ()
                  | _, None ->
                      for key in roundKeys do
                          Expect.isFalse (page.Timings.ContainsKey key) $"page {page.Number} has no {key}"
          }

          testTask "fight XP comes from code, once, when the fight is won" {
              let! pages = playAll ()

              let ending =
                  pages
                  |> List.collect _.Events
                  |> List.pick (function
                      | FightEnded how -> Some how
                      | _ -> None)

              // The first fight's XP only: the play may start a second, smaller fight later (#238's recording did).
              let fightXp =
                  pages
                  |> List.filter _.Round.IsSome
                  |> List.find (fun page -> page.Events |> List.exists _.IsFightEnded)
                  |> _.Events
                  |> List.filter _.IsXpGained

              if ending = FightEnd.Won then
                  Expect.isNonEmpty fightXp "XP for the won fight"
                  // Two wolves at 50 XP each, shared between Mira and Bram (if both live).
                  Expect.isTrue
                      (fightXp
                       |> List.forall (function
                           | XpGained(_, amount) -> amount >= 50
                           | _ -> false))
                      "the stat-block XP"
          } ]
