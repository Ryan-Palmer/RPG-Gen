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
              Expect.equal settings.Pictures (Some(System.Uri "http://127.0.0.1:8188")) "pictures from the local ComfyUI"
          }

          test "comfy off: no pictures; an address: pictures from there, even for the fake engine" {
              Expect.isNone (Program.settings [||] (configuration [ "comfy", "off" ])).Pictures "turned off"
              Expect.isNone (Program.settings [| "--fake" |] (configuration [])).Pictures "the fake engine has none by default"

              Expect.equal
                  (Program.settings [| "--fake" |] (configuration [ "comfy", "http://127.0.0.1:8190" ])).Pictures
                  (Some(System.Uri "http://127.0.0.1:8190"))
                  "the given address"

              Expect.throws (fun () -> Program.settings [||] (configuration [ "comfy", "nowhere" ]) |> ignore) "not an address"

              for other in [ "file:///I:/ComfyUI"; "ftp://127.0.0.1:8188" ] do
                  Expect.throws (fun () -> Program.settings [||] (configuration [ "comfy", other ]) |> ignore) $"{other}: only http(s)"

              Expect.equal
                  (Program.settings [||] (configuration [ "comfy", "https://comfy.example:8443" ])).Pictures
                  (Some(System.Uri "https://comfy.example:8443"))
                  "https is fine"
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
