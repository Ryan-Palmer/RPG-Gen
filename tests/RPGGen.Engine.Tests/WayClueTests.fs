/// A won look tells the way to an event (#469), played as a turn with scripted models.
module RPGGen.Engine.Tests.WayClueTests

open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

/// No odds for any question, so every check behind the turn leaves the page as it was.
type private NoOdds() =
    inherit HttpMessageHandler()

    override _.SendAsync(_, _) =
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound, Content = new StringContent "no odds"))

let private cast name kind role : ArcDraft.Cast =
    { Name = name
      Pronouns = None
      Kind = kind
      Role = role
      Wants = ""
      Safety = ArcDraft.Dangerous
      Hub = ArcDraft.NotHub }

/// Every closed question answered NO, but for those that hold some of `words`.
let private saysYesTo (words: string list) =
    { new HttpMessageHandler() with
        member _.SendAsync(request, ct) =
            task {
                let! asked = (nonNull request.Content).ReadAsStringAsync ct
                let answer = if words |> List.exists asked.Contains then "YES" else "NO"

                let body =
                    """{"choices":[{"logprobs":{"content":[{"token":"NO","top_logprobs":[{"token":"NO","logprob":0.0}]}]}}]}"""
                        .Replace("NO", answer)

                return
                    new HttpResponseMessage(
                        HttpStatusCode.OK,
                        Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
                    )
            } }

let private saysNo = saysYesTo []

/// What the Resolver writes: the beat, what somebody answers, and the changes.
type private Written =
    { Beat: string
      Reply: Reply option
      Ops: Op list }

let private plain =
    { Beat = "beat"
      Reply = None
      Ops = [] }

/// The opening page of an arc whose events wait at the Drowned Mill, away from the party.
let private opening (people: ArcDraft.Cast list) =
    let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]

    let writer =
        { fake.Writer with
            Detail =
                fun agent prompt ct ->
                    task {
                        let! drafted = fake.Writer.Detail agent prompt ct

                        return
                            drafted
                            |> Result.map (fun detail ->
                                { detail with
                                    Cast = people @ [ cast "Drowned Mill" ArcDraft.Place "where it waits" ] })
                    }
            Where =
                fun question _ _ ->
                    let line = question.Split '\n' |> Array.find (fun line -> line.EndsWith ": Drowned Mill")

                    Task.FromResult(Ok(Map [ line.Split(':').[0], 1.0 ])) }

    let events, _ =
        ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None
        |> Async.AwaitTask
        |> Async.RunSynchronously
        |> Result.defaultWith (fun error -> failwithf "%A" error)

    { blank 0 with
        // Old Tam as play makes a person: with a stat block.
        Events =
            (setupEvents
             |> List.map (function
                 | CharacterCreated character when character.Id = tam ->
                     CharacterCreated
                         { character with
                             StatBlock = Some "commoner"
                             Attitude = Indifferent }
                 | event -> event))
            @ events
            @ ArcStep.openingPeople (Evolve.fold world events) }

let private look =
    { Actor = world.Party.Head
      Intent = "looks about"
      Kind = Check("to see", SkillCheck Perception, Easy, Normal, None) }

/// One turn that looks about, under the story's `seed`: the page and the Resolver's requests.
let private turnWith
    (odds: HttpMessageHandler)
    (written: Written)
    (actions: PlannedAction list)
    (opening: Page)
    (seed: uint64)
    =
    task {
        let engine = Shared.create (new HttpClient(odds, false)) Llm.defaults
        let agent name (client: Microsoft.Extensions.AI.IChatClient) = Llm.agent client name "" 0.0f

        let resolver =
            new AskPersonTests.Scripted(
                [ fun () ->
                      Json.serialize (
                          { Beat = written.Beat
                            Time = Moments 6
                            Ops = written.Ops
                            Reply = written.Reply
                            Illustration = { Shot = "shot"; Mood = "mood" }
                            Summary = "summary" }
                          : Resolution
                      ) ]
            )

        let engine =
            { engine with
                Notebook = false
                Interpreter =
                    agent
                        "interpreter"
                        (new AskPersonTests.Scripted([ fun () -> Json.serialize { Actions = actions } ]))
                Resolver = agent "resolver" resolver
                // The target question, which decides whom or what a check is made against.
                Targeter =
                    agent
                        "targeter"
                        (new AskPersonTests.Scripted(
                            [ fun () ->
                                  Json.serialize (
                                      { Target =
                                          actions
                                          |> List.tryPick (fun action ->
                                              match action.Kind with
                                              | Check(_, _, _, _, target) -> target
                                              | _ -> None)
                                          |> Option.defaultValue (ObstacleId Obstacles.noTarget) }
                                      : Shared.TargetReply
                                  ) ]
                        ))
                Narrator = agent "narrator" (new NarrationTests.StubChat([ "The tide turns." ])) }

        let! page =
            Pipeline.turn
                engine
                { PipelineTests.header with
                    Seed = seed }
                [ opening ]
                "We look about."
                ignore
                CancellationToken.None

        return Expect.wantOk page "played", resolver.Requests
    }

let private turn action opening seed = turnWith (new NoOdds()) plain [ action ] opening seed

/// The opening page with Old Tam under `name`, made by the plan or not, and named so that the players can ask.
let private withPerson (name: string) (ofPlan: bool) =
    let page = opening []

    let events =
        page.Events
        |> List.map (function
            | CharacterCreated person when person.Id = tam -> CharacterCreated { person with Name = name }
            | event -> event)

    let made =
        events
        |> List.filter (function
            | CharacterCreated person -> ofPlan && person.Id = tam
            | _ -> false)

    { page with
        Events = events
        Narration = $"{name} waits on the shingle."
        Arced = Some made }

let private ask =
    { look with
        Intent = "asks what he has heard"
        Kind = Check("to hear it", SkillCheck Persuasion, Easy, Normal, Some(ObstacleId "old-tam")) }

let private times (part: string) (text: string) = text.Split(part).Length - 1

[<Tests>]
let tests =
    testList
        "a won look tells the way to an event (#469)"
        [ testTask "won: found by code, told to both writers and on the page; lost: nothing" {
              let opening = opening []

              let! turns = [ 1UL .. 12UL ] |> List.map (turn look opening) |> Task.WhenAll

              let won, lost =
                  turns
                  |> List.ofArray
                  |> List.partition (fun (page: Page, _: string list) ->
                      page.Rolls
                      |> List.exists (function
                          | Checked(_, _, _, _, success) -> success
                          | _ -> false))

              Expect.isNonEmpty won "a seed wins"
              Expect.isNonEmpty lost "a seed loses"

              let (page: Page), (requests: string list) = won.Head
              let words = Expect.wantSome (WayClue.told page.Events) "found"
              Expect.stringContains words "Drowned Mill" "by its name"
              Expect.stringContains requests.Head "THE PARTY FINDS THIS ON THIS PAGE" "the Resolver is told"
              Expect.stringContains page.Beat words "in the beat"
              Expect.stringContains page.Narration words "added where the storyteller left it out"

              let after = Evolve.ofPages [ opening; page ]
              let mill = after.Locations.Values |> Seq.find (fun place -> place.Name = "Drowned Mill")

              Expect.isTrue
                  ((Chart.ofPages [ opening; page ] after).Places
                   |> List.exists (fun place -> place.Id = mill.Id && place.MaySetOut))
                  "the map has its button"

              Expect.isNone (StoryArc.wayToTell (fun _ -> true) after) "one place: told once"

              let (page: Page), (requests: string list) = lost.Head
              Expect.isNone (WayClue.told page.Events) "nothing on a failed roll"
              Expect.isFalse (requests.Head.Contains "THE PARTY FINDS THIS") "and no note"
          }

          testTask "the tracks that tell the way are no place on the map" {
              let place name =
                  CreateLocation
                      { Name = name
                        Description = "It leads away from here."
                        Visual = "footprints in the mud"
                        ConnectTo = None
                        WayThere = "there"
                        WayBack = "back"
                        PartyEntersNow = false }

              let written =
                  { plain with
                      Ops = [ place "Fresh tracks"; place "The Net Loft" ] }

              let! turns =
                  [ 1UL .. 12UL ] |> List.map (turnWith (new NoOdds()) written [ look ] (opening [])) |> Task.WhenAll

              let made =
                  turns
                  |> Array.filter (fun (page: Page, _) -> (WayClue.told page.Events).IsSome)
                  |> Array.map (fun (page, _) ->
                      page.Events
                      |> List.choose (function
                          | LocationCreated place when place.Name <> "Drowned Mill" -> Some place.Name
                          | _ -> None))

              Expect.isNonEmpty made "a seed wins"
              Expect.allEqual made [ "The Net Loft" ] "a real place is made, the tracks are not"
          }

          testTask "a person of the plan who is asked says it, in their own mouth" {
              let opening = withPerson "Old Tam" true
              let! turns = [ 1UL .. 12UL ] |> List.map (turn ask opening) |> Task.WhenAll

              let told =
                  turns
                  |> Array.choose (fun (page: Page, _) ->
                      WayClue.told page.Events |> Option.map (fun words -> page, words))

              let page, words = Expect.wantSome (Array.tryHead told) "a seed wins"
              Expect.stringContains words "Old Tam" "said by the one asked"
              Expect.stringContains words "Drowned Mill" "by its name"
              Expect.stringContains page.Narration words "on the page"
          }

          testTask "their reply names the place: the news is on the page once, also for a name with The" {
              let opening = withPerson "The Ferryman" true

              let written =
                  { plain with
                      Reply =
                          Some
                              { Who = ReplierId "old-tam"
                                Says = "Lights have been moving at the Drowned Mill." } }

              let! turns =
                  [ 1UL .. 12UL ] |> List.map (turnWith (new NoOdds()) written [ ask ] opening) |> Task.WhenAll

              let told = turns |> Array.filter (fun (page: Page, _) -> (WayClue.told page.Events).IsSome)

              let page, _ = Expect.wantSome (Array.tryHead told) "a seed wins"
              Expect.stringContains page.Narration "Lights have been moving" "their words"
              Expect.equal (times "Drowned Mill" page.Narration) 1 "once"
              // The storyteller is not handed the news a second time.
              Expect.equal (times "Drowned Mill" page.Beat) 1 "their reply, and nothing of code's beside it"
          }

          testTask "a won roll on somebody outside the plan: what they hide goes first, and no way is told" {
              let opening = withPerson "Old Tam" false
              let! turns = [ 1UL .. 12UL ] |> List.map (turn ask opening) |> Task.WhenAll

              let won =
                  turns
                  |> Array.filter (fun (page: Page, _) ->
                      page.Rolls
                      |> List.exists (function
                          | Checked(_, _, _, _, success) -> success
                          | _ -> false))

              Expect.isNonEmpty won "a seed wins"
              Expect.isTrue (won |> Array.forall (fun (page, _) -> (WayClue.told page.Events).IsNone)) "held"
          }

          testTask "a person whose roll was lost does not say it, though another roll was won" {
              let opening = withPerson "Old Tam" true

              let! turns =
                  [ 1UL .. 24UL ] |> List.map (turnWith (new NoOdds()) plain [ look; ask ] opening) |> Task.WhenAll

              let split =
                  turns
                  |> Array.filter (fun (page: Page, _) ->
                      match
                          page.Rolls
                          |> List.choose (function
                              | Checked(_, SkillCheck skill, _, _, success) -> Some(skill, success)
                              | _ -> None)
                      with
                      | [ Perception, true; Persuasion, false ] -> true
                      | _ -> false)

              let page, _ = Expect.wantSome (Array.tryHead split) "a seed wins the look and loses the asking"
              let words = Expect.wantSome (WayClue.told page.Events) "seen all the same"
              Expect.isFalse (words.Contains "Old Tam") "not in their mouth"
          }

          testTask "their reply may name a place of the plan that no page has named yet" {
              let opening = withPerson "Old Tam" true

              let made =
                  opening.Events
                  |> List.filter (function
                      | CharacterCreated person -> person.Id = tam
                      | LocationCreated place -> place.Name = "Drowned Mill"
                      | _ -> false)

              // The mill is made by the plan and no page names it, as at a story's start.
              let mill =
                  LocationCreated
                      { Id = LocationId "drowned-mill"
                        Name = "Drowned Mill"
                        Description = ""
                        Visual = ""
                        Exits = []
                        Tags = Set.empty }

              let bound =
                  let arc = (Evolve.ofPages [ opening ]).Arc.Value
                  let entry = arc.Cast |> List.find (fun entry -> entry.Name = "Drowned Mill")
                  CastBound(entry.Key, EntityRef.Location(LocationId "drowned-mill"), 0)

              let opening =
                  { opening with
                      Events = opening.Events @ [ mill; bound ]
                      Arced = Some(mill :: made) }

              let written =
                  { plain with
                      Reply =
                          Some
                              { Who = ReplierId "old-tam"
                                Says = "Lights have been moving at the Drowned Mill." } }

              let! turns =
                  [ 1UL .. 12UL ] |> List.map (turnWith (new NoOdds()) written [ ask ] opening) |> Task.WhenAll

              let page, _ =
                  Expect.wantSome
                      (turns |> Array.tryFind (fun (page: Page, _) -> (WayClue.told page.Events).IsSome))
                      "a seed wins"

              Expect.stringContains page.Narration "Lights have been moving" "their words are kept"
          }

          testTask "the page that is given the turning point pays nobody, nor the plot step after it: the deed pays" {
              let opening, beat, _ = ArcStepTests.placedPages ()

              let due =
                  { opening with
                      Arced =
                          Some
                              [ for other in (Evolve.ofPages [ opening ]).Arc.Value.Beats do
                                    if other.Act = beat.Act && other.Key <> beat.Key && not other.Turn then
                                        // The turning point comes once the others have happened.
                                        BeatReached(other.Key, 0)
                                ArcEdited(MakeTurn beat.Key, BeatLost beat.Key)
                                BeatDue(beat.Key, 0) ] }

              let wait =
                  { look with
                      Kind = NoRoll "nothing to roll" }

              let! page, _ = turnWith saysNo { plain with Beat = beat.What } [ wait ] due 1UL

              Expect.isTrue (page.Events |> List.exists _.IsBeatReached) "told"

              Expect.isFalse (page.Events |> List.exists _.IsActEnded) "the act waits for a deed"
              Expect.isFalse (page.Events |> List.exists _.IsXpGained) "nobody has done anything yet"

              let! step =
                  PlotStep.stepAlone
                      (ArcStepTests.plotter (fun _ -> false) (ArcStepTests.fakeWriter []))
                      [ due; page ]
                      CancellationToken.None

              Expect.isFalse ((step: PlotStep.PlotStep).Arc |> List.exists _.IsXpGained) "the plot step adds nothing"
          }

          testTask "a deed at the moment that was told ends its act on the page that has it" {
              let opening, _, _ = ArcStepTests.placedPages ()
              let arc = (Evolve.ofPages [ opening ]).Arc.Value
              let told = (StoryArc.turnOf 1 arc).Value

              let open' =
                  { opening with
                      Arced = Some [ BeatReached(told.Key, 0) ] }

              let act =
                  { look with
                      Kind = NoRoll "nothing to roll" }

              let! page, requests = turnWith (saysYesTo [ "whether it is a deed" ]) plain [ act ] open' 1UL

              Expect.equal
                  (page.Events
                   |> List.filter (fun event -> event.IsMomentFaced || event.IsActEnded || event.IsActBegan))
                  [ MomentFaced(1, 1, Faced.Deed(act.Actor, act.Intent, None, true)); ActEnded(1, 1); ActBegan(2, 1) ]
                  "over"

              Expect.isTrue
                  (requests |> Seq.exists (fun request -> $"{request}".Contains "THIS SETTLES WHAT STANDS"))
                  "and its writer was told so"

              Expect.equal
                  (page.Events
                   |> List.choose (function
                       | XpGained(who, amount) -> Some(who, amount)
                       | _ -> None))
                  [ for hero in World.heroes (Evolve.ofPages [ open' ]) -> hero.Id, 100 ]
                  "each hero is paid, once"

              let! step =
                  PlotStep.stepAlone
                      (ArcStepTests.plotter (fun _ -> false) (ArcStepTests.fakeWriter []))
                      [ open'; page ]
                      CancellationToken.None

              Expect.isFalse ((step: PlotStep.PlotStep).Arc |> List.exists _.IsXpGained) "the plot step pays no more"

              let! looked, _ = turnWith saysNo plain [ act ] open' 1UL
              Expect.isFalse (looked.Events |> List.exists _.IsMomentFaced) "a look is none"
          }

          testTask "an event whose page leaves it out records nothing and still waits" {
              let opening, beat, _ = ArcStepTests.placedPages ()

              let due =
                  { opening with
                      Arced = Some [ BeatDue(beat.Key, 0) ] }

              let wait =
                  { look with
                      Kind = NoRoll "nothing to roll" }

              let given (beatText: string) =
                  task {
                      let! page, _ = turnWith saysNo { plain with Beat = beatText } [ wait ] due 1UL
                      let isGiven = page.Events |> List.exists _.IsBeatGiven

                      return isGiven
                  }

              let! taken = given beat.What
              let! left = given "They wait."
              Expect.isTrue taken "told: it has happened"
              Expect.isFalse left "left out: it has not"
          } ]
