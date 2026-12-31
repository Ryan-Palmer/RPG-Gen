/// Somebody whom the party ties up (docs/design/bound.md) in whole turns, with a fake model: the question answers, and the log
/// and the later pages know it.
module RPGGen.Engine.Tests.BoundStepTests

open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Answers the question about ropes with the letter of the option that holds `chosen`, and no other question at all.
type private Reader(chosen: string) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            if not (body.Contains "When the page ends, how do things stand with") then
                return raise (HttpRequestException "no other question is answered")
            else
                asked.Enqueue body

                let letter =
                    body.Split "\\n"
                    |> Array.pick (fun line -> if line.Contains $": {chosen}" then Some(line.Substring(0, 1)) else None)

                let reply =
                    Json.serialize
                        {| id = "bound"
                           ``object`` = "chat.completion"
                           created = 0
                           model = Llm.defaults.Model
                           choices =
                            [ {| index = 0
                                 finish_reason = "stop"
                                 message =
                                  {| role = "assistant"
                                     content = letter |}
                                 logprobs =
                                  {| content =
                                      [ {| token = letter
                                           logprob = 0.0
                                           top_logprobs = [ {| token = letter; logprob = 0.0 |} ] |} ] |} |} ] |}

                return
                    new HttpResponseMessage(
                        Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                    )
        }

let private rook = CharacterId "rook"

let private opening =
    let events = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
    let world = Evolve.fold Evolve.empty events

    let made =
        Decide.applyOps
            (Decide.unchecked (Rng.seeded 1UL))
            world
            [ CreateLocation
                  { Name = "Toll House"
                    Description = "a stone house on the coast road"
                    Visual = "low stone house"
                    ConnectTo = Some(Place "here")
                    WayThere = "a short walk up the shore path"
                    WayBack = "down to the beach"
                    PartyEntersNow = false }
              CreateCharacter
                  { Name = "Rook"
                    Pronouns = Some Pronouns.He
                    Concept = "a bandit"
                    Visual = "a thin man in a patched coat"
                    Description = "Beaten and sullen."
                    StatBlock = Some "bandit"
                    Attitude = Indifferent
                    Place = Place "here"
                    Carrying = [] } ]
        |> fun (_, events, _) -> events

    { NotebookPromptTests.blank 0 with
        Narration = "Rook the bandit sits in the mud, beaten."
        Events = events @ made @ [ FoesPaid [ rook ] ] }

/// One page more: `kind` is the first hero's act, `beat` the Resolver's, `chosen` how the option that the model picks begins.
let private turnIn header kind (pages: Page list) (chosen: string) (input: string) (beat: string) ops =
    task {
        let reader = new Reader(chosen)

        let planned: Interpretation =
            { Actions =
                [ { Actor = (Evolve.ofPages pages).Party.Head
                    Intent = input
                    Kind = kind } ] }

        let resolution =
            { ResolveTests.resolution with
                Beat = beat
                Ops = ops }

        let agent client name = Llm.agent client name "" 0.0f
        let answering text = CampaignTurnTests.answering (ConcurrentQueue()) text

        let engine =
            { Shared.create (new HttpClient(reader)) Llm.defaults with
                Interpreter = agent (answering (Json.serialize planned)) "interpreter"
                Resolver = agent (answering (Json.serialize resolution)) "resolver"
                Narrator = agent (new NarrationTests.StubChat([ beat ])) "narrator" }

        let! outcome = Pipeline.turn engine header pages input ignore CancellationToken.None
        let page: Page = Expect.wantOk outcome "played"
        return pages @ [ page ], reader.Asked
    }

let private turnOf kind = turnIn PipelineTests.header kind
let private turn = turnOf (NoRoll "rope")

let private isBound (pages: Page list) =
    let world = Evolve.ofPages pages
    World.isBound world world.Characters[rook]

[<Tests>]
let tests =
    testList
        "somebody tied up in a turn"
        [ testTask "tied up, then freed" {
              let! (tied: Page list), (asked: string list) =
                  turn [ opening ] "tied up:" "We tie Rook's hands." "They tie Rook's hands behind his back." []

              Expect.isTrue (isBound tied) "tied up"
              Expect.equal asked.Length 2 "both orders"
              Expect.equal (List.last tied).Timings["boundset"] 1.0 "counted"

              let state = Slice.resolversState false (Evolve.ofPages tied) tied
              Expect.stringContains state "tied up, the party's prisoner" "the Resolver reads it"

              let! (freed: Page list), _ = turn tied "loose" "We cut Rook loose." "They cut the ropes off Rook." []
              Expect.isFalse (isBound freed) "free"
          }

          testTask "a typed walk with a hand-over in it, and a move of one let go" {
              let! (tied: Page list), _ =
                  turn [ opening ] "tied up:" "We tie Rook's hands." "They tie Rook's hands." []

              let place = (Evolve.ofPages tied).Locations[(Evolve.ofPages tied).PartyLocation]
              let away = Place(Id.location place.Exits.Head.To)

              let! (freed: Page list), _ =
                  turn
                      tied
                      "loose"
                      "We cut Rook loose."
                      "They cut Rook loose and he runs."
                      [ MoveCharacter(rook, away) ]

              let world = Evolve.ofPages freed
              Expect.isFalse (isBound freed) "free"
              Expect.equal world.Characters[rook].Location place.Exits.Head.To "and off"

              let input = $"We walk to {World.placeName world place.Exits.Head.To} and let Rook go there."
              let! (walked: Page list), (asked: string list) = turn tied "loose" input "They let Rook go." []
              Expect.isNonEmpty asked "asked, though the walk came first"
              Expect.isFalse (isBound walked) "free"
          }

          testTask "nothing is asked on a page that does not touch the one man here, tied up or not" {
              let! (_: Page list), (free: string list) =
                  turn [ opening ] "tied up:" "Mira sings a song." "Mira sings to the sea." []

              Expect.isEmpty free "beaten, and nobody speaks of him"
              let! (tied: Page list), _ = turn [ opening ] "tied up:" "We tie him up." "They tie Rook's hands." []
              Expect.isTrue (isBound tied) "the beat names him"

              let! (_: Page list), (asked: string list) =
                  turn tied "loose" "Mira sings a song." "Mira sings to the sea." []

              Expect.isEmpty asked "a prisoner, and nobody speaks of him"
          }

          testTask "tied up, taken or left in a line that walks to a place near by" {
              let toll = LocationId "toll-house"
              let standing (pages: Page list) = (Evolve.ofPages pages).Characters[rook].Location, isBound pages
              let here = (Evolve.ofPages [ opening ]).PartyLocation
              let! (tied: Page list), _ = turn [ opening ] "tied up:" "We tie Rook up." "They tie Rook's hands." []

              let! (left: Page list), _ =
                  turn
                      tied
                      "tied up and left:"
                      "We leave Rook tied up here and walk to the Toll House."
                      "They leave Rook and walk."
                      [ MoveParty toll ]

              Expect.equal (Evolve.ofPages left).PartyLocation toll "there"
              Expect.equal (standing left) (here, true) "left"

              let! (taken: Page list), _ =
                  turn
                      tied
                      "tied up:"
                      "We take Rook with us to the Toll House."
                      "They lead Rook up the path."
                      [ MoveParty toll ]

              Expect.equal (standing taken) (toll, true) "taken"

              let! (both: Page list), _ =
                  turn
                      [ opening ]
                      "tied up:"
                      "We tie Rook up and walk to the Toll House."
                      "They tie Rook up and walk."
                      [ MoveParty toll ]

              Expect.equal (standing both) (toll, true) "tied up and taken"

              for chosen in [ "loose"; "handed over" ] do
                  let playing input = turn tied chosen input "They go, and Rook is theirs no more." [ MoveParty toll ]

                  let! (there: Page list), _ = playing "We take Rook to the Toll House and let him go there."
                  Expect.equal (standing there) (toll, false) $"{chosen}, there"
                  let! (behind: Page list), _ = playing "We let Rook go and walk to the Toll House."
                  Expect.equal (standing behind) (here, false) $"{chosen}, here"

              let! (walked: Page list), _ =
                  turn
                      tied
                      "tied up and left:"
                      "We walk to the Toll House and tie him to the gate there."
                      "They leave Rook in the yard."
                      []

              Expect.equal (standing walked) (toll, true) "left where the walk ends"

              let! (behind: Page list), _ =
                  turn
                      tied
                      "tied up and left:"
                      "We walk to the Toll House and leave him behind."
                      "They walk up the path."
                      []

              Expect.equal (standing behind) (here, true) "left where the walk began"
          }

          testTask
              "a line that does something and then sets out over a road of days is played, and the party is still here" {
              let toll = LocationId "toll-house"
              let here = (Evolve.ofPages [ opening ]).PartyLocation

              let far =
                  { opening with
                      Events =
                          opening.Events
                          @ [ WayMeasured
                                  { One = here
                                    Other = toll
                                    Miles = 40
                                    Terrain = Terrain.Open } ] }

              let playing line = turn [ far ] "" line "Mira packs. They set out." [ MoveParty toll ]

              let! (stayed: Page list), _ =
                  playing "Mira takes the slippers along, in case we meet him. Then we go on to the Toll House."

              let page = List.last stayed
              Expect.isFalse (page.Events |> List.exists _.IsRoadTaken) "no journey yet"
              Expect.equal (Evolve.ofPages stayed).PartyLocation here "they are here"
              Expect.stringContains page.Summary "They have not set out for Toll House yet" "and the page says so"

              let! (gone: Page list), _ = playing "We go on to the Toll House."
              Expect.isTrue ((List.last gone).Events |> List.exists _.IsRoadTaken) "the going alone is the journey"
          }

          testTask "tied up on the page that sets out over a road of days: the journey keeps it" {
              let toll = LocationId "toll-house"
              let here = (Evolve.ofPages [ opening ]).PartyLocation

              let far =
                  { opening with
                      Events =
                          opening.Events
                          @ [ WayMeasured
                                  { One = here
                                    Other = toll
                                    Miles = 40
                                    Terrain = Terrain.Open } ] }

              let playing chosen =
                  turn [ far ] chosen "We tie Rook up." "They tie Rook up and set out." [ MoveParty toll ]

              let! (along: Page list), _ = playing "tied up:"
              let after = Evolve.ofPages along
              Expect.isTrue ((List.last along).Events |> List.exists _.IsRoadTaken) "a journey"
              Expect.isTrue (isBound along) "tied up"
              Expect.equal after.Characters[rook].Location after.PartyLocation "led along"

              let! (freed: Page list), _ = turn along "loose" "We cut Rook loose." "They cut Rook loose." []

              Expect.isFalse (isBound freed) "let go on the way"

              // The road may stop them first, so nothing of where it ends is settled yet.
              let! (tied: Page list), _ = turn [ far ] "tied up:" "We tie Rook up." "They tie Rook up." []

              let! (going: Page list), _ =
                  turn tied "loose" "We take Rook to the Toll House and let Rook go." "They set out." [ MoveParty toll ]

              Expect.isTrue ((List.last going).Events |> List.exists _.IsRoadTaken) "a journey"
              Expect.isTrue (isBound going) "theirs until they are there"

              let! (left: Page list), _ = playing "tied up and left:"
              Expect.isTrue (isBound left) "tied up"
              Expect.equal (Evolve.ofPages left).Characters[rook].Location here "left behind"
          }

          testTask "a blow at a prisoner is no fight, and talk goes on" {
              let! (tied: Page list), _ = turn [ opening ] "tied up:" "We tie Rook up." "They tie Rook up." []
              let! (struck: Page list), _ = turnOf (Attack(rook, None)) tied "tied up:" "Strike Rook." "He is hit." []
              Expect.isNone (Evolve.ofPages struck).Combat "no fight"
              Expect.isNone (List.last struck).Round "no round"
              Expect.isNonEmpty (List.last struck).Rolls "the dice are rolled"
              Expect.isTrue (isBound struck) "tied up"
          }

          testTask "an enemy wrestled down and tied is paid for once, though only the ropes make him yield" {
              let up =
                  { opening with
                      Events = opening.Events @ [ AttitudeChanged(rook, Hostile) ] }

              // As if nobody had beaten him before.
              let fresh =
                  { up with
                      Events = up.Events |> List.filter (_.IsFoesPaid >> not) }

              let hold = Contest(SkillCheck Athletics, rook, SkillCheck Athletics)
              let line = "Wrestle Rook down and tie him up."

              for seed in 1UL .. 6UL do
                  let header =
                      { PipelineTests.header with
                          Seed = seed }

                  let! (tied: Page list), _ = turnIn header hold [ fresh ] "tied up:" line "They tie Rook up." []
                  let page = List.last tied

                  let isWon =
                      page.Rolls
                      |> List.exists (function
                          | Contested(_, _, _, _, won) -> won
                          | _ -> false)

                  let paid = page.Events |> List.filter _.IsFoesPaid
                  Expect.equal (isBound tied) isWon $"seed {seed}: tied when the hold is won"
                  Expect.equal paid.Length (if isWon then 1 else 0) $"seed {seed}: paid"

                  if isWon then
                      let! (again: Page list), _ = turnIn header hold tied "tied up:" line "They tie Rook up." []
                      Expect.isEmpty ((List.last again).Events |> List.filter _.IsXpGained) $"seed {seed}: once"
          }

          testTask "one tied up elsewhere is freed on the page that comes to him" {
              let toll = LocationId "toll-house"
              let! (tied: Page list), _ = turn [ opening ] "tied up:" "We tie Rook up." "They tie Rook up." []

              let! (away: Page list), _ =
                  turn
                      tied
                      "tied up and left:"
                      "We leave Rook here and walk to the Toll House."
                      "They leave Rook."
                      [ MoveParty toll ]

              let here = (Evolve.ofPages tied).PartyLocation

              let! (freed: Page list), (asked: string list) =
                  turn away "loose" "We climb down again and untie Rook." "They cut Rook loose." [ MoveParty here ]

              Expect.isNonEmpty asked "asked"
              Expect.isFalse (isBound freed) "free"
          }

          testTask "an enemy tied in his sleep is led over a long road" {
              let toll = LocationId "toll-house"
              let here = (Evolve.ofPages [ opening ]).PartyLocation

              let asleep =
                  { opening with
                      Events =
                          opening.Events
                          @ [ WayMeasured
                                  { One = here
                                    Other = toll
                                    Miles = 40
                                    Terrain = Terrain.Open }
                              AttitudeChanged(rook, Hostile)
                              ConditionAdded(rook, Unconscious, None) ] }

              let! (gone: Page list), _ =
                  turn
                      [ asleep ]
                      "tied up:"
                      "We tie Rook up and take him along."
                      "They drag Rook off."
                      [ MoveParty toll ]

              let after = Evolve.ofPages gone
              Expect.isTrue ((List.last gone).Events |> List.exists _.IsRoadTaken) "a journey"
              Expect.equal after.Characters[rook].Location after.PartyLocation "with the party"
              Expect.equal after.Characters[rook].Attitude Indifferent "no enemy on his feet"
          }

          testTask "one let go may turn on them, in whichever order the answer says it" {
              let! (tied: Page list), _ = turn [ opening ] "tied up:" "We tie Rook up." "They tie Rook up." []
              let turns, frees = SetAttitude(rook, Hostile), RemoveCondition(rook, Restrained)

              for ops in [ [ turns ]; [ frees; turns ]; [ turns; frees ] ] do
                  let! (freed: Page list), _ =
                      turn tied "loose" "We cut Rook loose." "They cut Rook loose; he goes for them." ops

                  Expect.isFalse (isBound freed) $"free {ops}"
                  Expect.equal (Evolve.ofPages freed).Characters[rook].Attitude Hostile $"hostile {ops}"

                  Expect.hasLength ((List.last freed).Events |> List.filter _.IsAttitudeChanged) 1 $"once {ops}"

              let! (still: Page list), _ = turn tied "tied up:" "We jeer at Rook." "Rook spits." [ turns ]
              Expect.equal (Evolve.ofPages still).Characters[rook].Attitude Indifferent "tied up, he cannot"
          }

          testTask "words that walk by themselves leave him where they left him" {
              let toll = LocationId "toll-house"
              let here = (Evolve.ofPages [ opening ]).PartyLocation

              let guarded =
                  let world = Evolve.ofPages [ opening ]

                  let _, made, _ =
                      Decide.applyOps
                          (Decide.unchecked (Rng.seeded 1UL))
                          world
                          [ CreateCharacter
                                { Name = "Hob"
                                  Pronouns = Some Pronouns.They
                                  Concept = "a guard"
                                  Visual = "a guard in grey"
                                  Description = "Bored."
                                  StatBlock = Some "guard"
                                  Attitude = Friendly
                                  Place = Place "here"
                                  Carrying = [] } ]

                  { opening with
                      Events = opening.Events @ made }

              let! (tied: Page list), _ = turn [ guarded ] "tied up:" "We tie Rook up." "They tie Rook up." []
              let standing (pages: Page list) = (Evolve.ofPages pages).Characters[rook].Location
              let line = "Hob, stay here and watch Rook. We walk to the Toll House."
              let! (left: Page list), _ = turn tied "tied up and left:" line "Hob stays with Rook." []
              Expect.equal (Evolve.ofPages left).PartyLocation toll "they walk"
              Expect.equal (standing left) here "he does not"

              for chosen, line in
                  [ "tied up and left:", "We walk to the Toll House and tie him to the gate there."
                    "handed over", "We take Rook to the Toll House and hand him to the guards." ] do
                  let! (there: Page list), _ = turn tied chosen line "It is done." [ MoveParty toll ]
                  Expect.equal (standing there) toll line
          }

          testTask "said and not done, and not sure: nothing changes" {
              let! (pages: Page list), _ =
                  turn [ opening ] "not tied up" "We talk of tying Rook up." "They argue about the rope." []

              Expect.isFalse (isBound pages) "free"
              // No option begins so: the model gives no answer.
              let! (pages: Page list), _ = turn [ opening ] "none such" "We tie Rook up." "They try." []
              Expect.isFalse (isBound pages) "still free"
          }

          testTask "a page about something else asks nothing of a man who stands free" {
              let world = Evolve.ofPages [ opening ]

              let away =
                  { opening with
                      Events = opening.Events @ [ AttitudeChanged(rook, Hostile) ] }

              let name = World.characterName world world.Party.Head
              let! (_: Page list), (asked: string list) = turn [ away ] "tied up:" $"{name} sings." $"{name} sings." []
              Expect.isEmpty asked "not asked"
          } ]
