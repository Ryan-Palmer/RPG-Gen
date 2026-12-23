/// The committed canned story (tests/fixtures/silver-compass): nine pages of a real smoke run, used by the fake
/// engine and the Playwright tests.
module RPGGen.Server.Tests.Fixture

open System.IO
open RPGGen.Engine
open RPGGen.Server

let folder = Path.Combine(Program.repoRoot, "tests", "fixtures", "silver-compass")

let story: Store.Story =
    match FakeEngine.load folder with
    | Ok story -> story
    | Error error -> failwith error

/// A DM's notebook (#30) whose every line of text holds `mark`, with those lines: the leak tests look for them.
let hiddenNotebook (mark: string) : RPGGen.Core.DmNotebook * string list =
    let line (name: string) = $"{mark}-{name}"
    let who = story.World.Party.Head

    { Secrets =
        [ { Truth = line "truth"
            Clues =
              [ { Text = line "clue"
                  Site = RPGGen.Core.Anywhere(line "site")
                  FoundOn = None } ]
            EarnedOn = None } ]
      Agendas = Map [ who, line "agenda" ]
      Clocks =
        [ { Name = line "clock"
            Owner = None
            Steps = [ line "step" ]
            Comes =
              Some(
                  RPGGen.Core.Arrival.NewFoe
                      { Name = line "comes"
                        Look = line "comes-look"
                        Kind = RPGGen.Core.FoeKind "wolf" }
              )
            Filled = 0
            Every = 2
            Waited = 0
            Stopped = false } ]
      Scene =
        Some
            { Question = line "question"
              Endings = [ line "ending" ]
              Began = 0 }
      Pending =
        [ RPGGen.Core.Meanwhile(line "meanwhile")
          RPGGen.Core.Complication(Some(line "complication"))
          RPGGen.Core.SceneOver(line "over") ]
      Danger =
        Some
            { Foe = who
              Stage = RPGGen.Core.DangerStage.Coming(line "threat", 0, None) } },
    [ "truth"
      "clue"
      "site"
      "agenda"
      "clock"
      "step"
      "question"
      "ending"
      "meanwhile"
      "complication"
      "over"
      "threat"
      "comes"
      "comes-look" ]
    |> List.map line
