/// The server's settings: with nothing configured it is the live app as before (5080, the repo's stories, the
/// real pipeline). Assumes no RPGGEN_* variables are set in the test's environment.
module RPGGen.Server.Tests.SettingsTests

open System.Collections.Generic
open System.IO
open Expecto
open Microsoft.Extensions.Configuration
open RPGGen.Server

let private configuration (pairs: (string * string) list) =
    ConfigurationBuilder()
        .AddInMemoryCollection(pairs |> List.map (fun (key, value) -> KeyValuePair<string, string | null>(key, value)))
        .Build()

[<Tests>]
let tests =
    testList
        "settings"
        [ test "nothing configured: port 5080, the repo's stories folder, the real engine" {
              let settings = Program.settings [||] (configuration [])
              Expect.equal settings.Urls "http://127.0.0.1:5080" "the live app's address"
              Expect.equal settings.StoriesFolder (Path.Combine(Program.repoRoot, "stories")) "the repo's stories folder"
              Expect.isNone settings.Fake "the real pipeline"
          }

          test "--fake alone keeps its pages out of the real library" {
              let settings = Program.settings [| "--fake" |] (configuration [])
              Expect.equal settings.StoriesFolder (Path.Combine(Program.repoRoot, ".run", "fake-stories")) "a scratch folder"
              Expect.isSome settings.Fake "the fake engine"
          }

          test "--fake with a port and a stories folder" {
              let settings =
                  Program.settings
                      [| "--fake" |]
                      (configuration [ "urls", "http://127.0.0.1:5081"; "stories", "some-stories"; "fake-pace", "0.5" ])

              Expect.equal settings.Urls "http://127.0.0.1:5081" "the configured address"
              Expect.equal settings.StoriesFolder (Path.GetFullPath "some-stories") "made absolute"
              Expect.equal settings.Fake (Some(Path.Combine(Program.repoRoot, "tests", "fixtures", "silver-compass"))) "the committed canned story"
              Expect.equal settings.FakePace 0.5 "the pace"
          } ]
