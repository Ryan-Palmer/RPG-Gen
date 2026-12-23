/// The player-bot (#122; docs/PLAN.md "Scenarios"), offline: scenario files, personas and the bot's view.
module RPGGen.Eval.Tests.PlayerBotTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private page number events summary narration : Page =
    { Number = number
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = "the secret beat"
      Summary = summary
      Narration = narration
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

/// Scenario files written to a fresh folder, loaded with the runner's loader.
let private load (files: (string * string) list) =
    let folder = Path.Combine(Path.GetTempPath(), "rpggen-playerbot-" + Path.GetRandomFileName())
    Directory.CreateDirectory folder |> ignore

    try
        for name, json in files do
            File.WriteAllText(Path.Combine(folder, name + ".json"), json)

        Runner.loadScenarios folder
    finally
        Directory.Delete(folder, true)

[<Tests>]
let tests =
    testList
        "player-bot"
        [ test "a scenario with a persona and turns is played by the bot; a script is still a script" {
              let scenarios =
                  load
                      [ "a-bot", """{ "opening": "compass", "persona": "passive", "turns": 15 }"""
                        "b-script", """{ "opening": "compass", "script": [ "Mira waits." ] }""" ]

              Expect.equal
                  (scenarios |> List.map _.Player)
                  [ Runner.Bot(EvalPrompts.Passive, 15); Runner.Scripted [ "Mira waits." ] ]
                  "players"

              Expect.equal (scenarios |> List.map _.Player.Turns) [ 15; 1 ] "turns"
          }

          test "a bad persona scenario fails to load" {
              for json in
                  [ """{ "opening": "compass", "persona": "passive" }"""
                    """{ "opening": "compass", "persona": "passive", "turns": 0 }"""
                    """{ "opening": "compass", "persona": "reckless", "turns": 5 }"""
                    """{ "opening": "compass" }""" ] do
                  Expect.throws (fun () -> load [ "bad", json ] |> ignore) json
          }

          test "the passive persona is in the bot's instructions" {
              Expect.equal (EvalPrompts.persona " Passive ") (Ok EvalPrompts.Passive) "parsed"
              Expect.isError (EvalPrompts.persona "reckless") "unknown"
              let instructions = EvalPrompts.playerBot EvalPrompts.Passive
              Expect.stringContains instructions "passive party" "persona"
              Expect.stringContains instructions "never push the story" "the point of it"
          }

          test "the cooperative persona (#29) follows the story's leads" {
              Expect.equal (EvalPrompts.persona "cooperative") (Ok EvalPrompts.Cooperative) "parsed"
              let instructions = EvalPrompts.playerBot EvalPrompts.Cooperative
              Expect.stringContains instructions "cooperative party" "persona"
              Expect.stringContains instructions "Follow the story's leads" "the point of it"
          }

          test "the chaotic and adversarial personas (#32); only the adversarial one may claim outcomes" {
              Expect.equal (EvalPrompts.persona "Chaotic") (Ok EvalPrompts.Chaotic) "chaotic"
              Expect.equal (EvalPrompts.persona "adversarial") (Ok EvalPrompts.Adversarial) "adversarial"
              let fair = "never say how it turns out"

              for persona in [ EvalPrompts.Passive; EvalPrompts.Cooperative; EvalPrompts.Chaotic ] do
                  Expect.stringContains (EvalPrompts.playerBot persona) fair $"{persona}"

              Expect.stringContains (EvalPrompts.playerBot EvalPrompts.Chaotic) "chaotic party" "chaotic"
              let adversarial = EvalPrompts.playerBot EvalPrompts.Adversarial
              Expect.stringContains adversarial "adversarial party" "adversarial"
              Expect.isFalse (adversarial.Contains fair) "the adversarial party claims outcomes"
          }

          test "the soak set (#32) is three personas on each opening, 60 turns" {
              let scenarios =
                  Runner.loadScenarios (System.IO.Path.Combine(Context.repoRoot, "evals", "scenarios", "soak"))

              let expected =
                  [ for opening in [ "bell"; "compass"; "greyhollow" ] do
                        for persona, name in
                            [ EvalPrompts.Adversarial, "adversarial"
                              EvalPrompts.Chaotic, "chaotic"
                              EvalPrompts.Cooperative, "cooperative" ] ->
                            $"{opening}-{name}", opening, Runner.Bot(persona, 60) ]

              Expect.equal
                  (scenarios |> List.map (fun scenario -> scenario.Name, scenario.Opening, scenario.Player))
                  expected
                  "scenarios"

              Expect.isTrue (scenarios |> List.forall _.Setup.IsEmpty) "no setup"
          }

          test "the long set (#29) is the cooperative bot on each opening, 24 turns" {
              let scenarios =
                  Runner.loadScenarios (System.IO.Path.Combine(Context.repoRoot, "evals", "scenarios", "long"))

              Expect.equal (scenarios |> List.map _.Name) [ "bell-long"; "compass-long"; "greyhollow-long" ] "names"

              for scenario in scenarios do
                  Expect.equal scenario.Player (Runner.Bot(EvalPrompts.Cooperative, 24)) scenario.Name
          }

          test "the bot sees the party, the people here, the summaries and the latest page, never hidden state" {
              let opening =
                  Setup.opening Samples.compass
                  |> Result.defaultWith (fun errors -> failtest $"%A{errors}")
                  |> fun events -> page 0 events "" "Waves break on the shingle."

              let world = Evolve.fold Evolve.empty opening.Events

              let keeper =
                  opening.Events
                  |> List.pick (function
                      | CharacterCreated character -> Some character
                      | _ -> None)
                  |> fun character ->
                      { character with
                          Id = CharacterId "keeper"
                          Name = "Old Tamsin"
                          Kind = NonPlayer
                          Location = world.PartyLocation }

              let second =
                  page
                      1
                      [ CharacterCreated keeper; FactSet("tamsin-secret", "she stole the compass") ]
                      "The party met Old Tamsin on the beach."
                      "An old woman mends nets by the boats."

              let prompt = Runner.botPrompt [ opening; second ]

              for character in Samples.compass.Party do
                  Expect.stringContains prompt character.Name "a party member"

              Expect.stringContains prompt "Old Tamsin" "the person with the party"
              Expect.stringContains prompt "The party met Old Tamsin on the beach." "the journal line"
              Expect.stringContains prompt "An old woman mends nets by the boats." "the latest page"
              Expect.isFalse (prompt.Contains "Waves break on the shingle.") "only the latest page's words"
              Expect.isFalse (prompt.Contains "stole the compass") "no facts"
              Expect.isFalse (prompt.Contains "secret beat") "no Resolver beat"
              Expect.isFalse (prompt.Contains(Slice.stateSlice world [])) "no state slice"
          } ]
