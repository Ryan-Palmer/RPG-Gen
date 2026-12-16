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

              Expect.equal
                  settings.StoriesFolder
                  (Path.Combine(Program.repoRoot, "stories"))
                  "the repo's stories folder"

              Expect.isNone settings.Fake "the real pipeline"

              Expect.equal
                  settings.Pictures
                  (Program.ComfyAt(System.Uri "http://127.0.0.1:8188"))
                  "pictures from the local ComfyUI"
          }

          test "comfy off: no pictures; an address: pictures from there, even for the fake engine" {
              Expect.equal
                  (Program.settings [||] (configuration [ "comfy", "off" ])).Pictures
                  Program.NoPictures
                  "turned off"

              Expect.equal
                  (Program.settings [| "--fake" |] (configuration [])).Pictures
                  Program.FakePlates
                  "the fake engine's own plate by default"

              Expect.equal
                  (Program.settings [| "--fake" |] (configuration [ "comfy", "off" ])).Pictures
                  Program.NoPictures
                  "or none"

              Expect.equal
                  (Program.settings [| "--fake" |] (configuration [ "comfy", "http://127.0.0.1:8190" ])).Pictures
                  (Program.ComfyAt(System.Uri "http://127.0.0.1:8190"))
                  "the given address"

              Expect.throws
                  (fun () -> Program.settings [||] (configuration [ "comfy", "nowhere" ]) |> ignore)
                  "not an address"

              for other in [ "file:///I:/ComfyUI"; "ftp://127.0.0.1:8188" ] do
                  Expect.throws
                      (fun () -> Program.settings [||] (configuration [ "comfy", other ]) |> ignore)
                      $"{other}: only http(s)"

              Expect.equal
                  (Program.settings [||] (configuration [ "comfy", "https://comfy.example:8443" ])).Pictures
                  (Program.ComfyAt(System.Uri "https://comfy.example:8443"))
                  "https is fine"
          }

          test "--fake alone keeps its pages out of the real library" {
              let settings = Program.settings [| "--fake" |] (configuration [])

              Expect.equal
                  settings.StoriesFolder
                  (Path.Combine(Program.repoRoot, ".run", "fake-stories"))
                  "a scratch folder"

              Expect.isSome settings.Fake "the fake engine"
          }

          test "--fake with a port and a stories folder" {
              let settings =
                  Program.settings
                      [| "--fake" |]
                      (configuration [ "urls", "http://127.0.0.1:5081"; "stories", "some-stories"; "fake-pace", "0.5" ])

              Expect.equal settings.Urls "http://127.0.0.1:5081" "the configured address"
              Expect.equal settings.StoriesFolder (Path.GetFullPath "some-stories") "made absolute"

              Expect.equal
                  settings.Fake
                  (Some(Path.Combine(Program.repoRoot, "tests", "fixtures", "silver-compass")))
                  "the committed canned story"

              Expect.equal settings.FakePace 0.5 "the pace"
          } ]

[<Tests>]
let pacingTests =
    testList
        "settings: pacing"
        [ test "pacing is on unless turned off, and only on or off is accepted" {
              Expect.isTrue (Program.settings [||] (configuration [])).Pacing "on by default (Ryan, 12 Dec)"
              Expect.isTrue (Program.settings [||] (configuration [ "pacing", "on" ])).Pacing "on"
              Expect.isFalse (Program.settings [||] (configuration [ "pacing", "OFF" ])).Pacing "off, in any case"

              Expect.throws
                  (fun () -> Program.settings [||] (configuration [ "pacing", "maybe" ]) |> ignore)
                  "anything else is refused"
          }

          test "the no-magic question is on unless turned off (#129; Ryan, 16 Dec)" {
              Expect.isTrue (Program.settings [||] (configuration [])).MagicQuestion "on by default"

              Expect.isFalse
                  (Program.settings [||] (configuration [ "magic-question", "Off" ])).MagicQuestion
                  "off when said"

              Expect.isTrue (Program.settings [||] (configuration [ "magic-question", "on" ])).MagicQuestion "on"

              Expect.throws
                  (fun () -> Program.settings [||] (configuration [ "magic-question", "maybe" ]) |> ignore)
                  "anything else is refused"
          }

          test "fail forward is its own switch: off unless asked for, whatever pacing says" {
              Expect.isFalse (Program.settings [||] (configuration [])).FailForward "off by default (Ryan, 13 Dec)"

              Expect.isFalse
                  (Program.settings [||] (configuration [ "pacing", "on" ])).FailForward
                  "pacing does not turn it on"

              let both = Program.settings [||] (configuration [ "fail-forward", "ON" ])
              Expect.isTrue both.FailForward "on, in any case"
              Expect.isTrue both.Pacing "and the notebook stays on"

              let alone = Program.settings [||] (configuration [ "pacing", "off"; "fail-forward", "on" ])
              Expect.isTrue alone.FailForward "on without the notebook"
              Expect.isFalse alone.Pacing "the notebook is off"

              Expect.isFalse
                  (Program.settings [||] (configuration [ "fail-forward", "off" ])).FailForward
                  "off when said"

              Expect.throws
                  (fun () -> Program.settings [||] (configuration [ "fail-forward", "maybe" ]) |> ignore)
                  "anything else is refused"
          } ]
