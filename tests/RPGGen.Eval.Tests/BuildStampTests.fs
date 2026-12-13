/// The build's commit in scorecards (#185): read from the assembly stamp, never the working folder's HEAD.
module RPGGen.Eval.Tests.BuildStampTests

open Expecto
open RPGGen.Eval

[<Tests>]
let tests =
    testList
        "BuildStamp"
        [ test "the SDK's informational version gives the short commit" {
              let stamp = BuildStamp.read (Some "1.0.0+b1fd4abad9d7c736186fcbbf1b70b06336a845af") None
              Expect.equal stamp { Commit = "b1fd4ab"; Dirty = false } "clean build"
          }

          test "GitDirty marks the commit" {
              let stamp = BuildStamp.read (Some "1.0.0+b1fd4abad9d7c736186fcbbf1b70b06336a845af") (Some "true")

              Expect.equal
                  stamp
                  { Commit = "b1fd4ab-dirty"
                    Dirty = true }
                  "dirty build"
          }

          test "no commit in the stamp is unknown, never the folder's HEAD" {
              for version in [ None; Some "1.0.0"; Some "1.0.0+"; Some "1.0.0+not-a-sha" ] do
                  Expect.equal
                      (BuildStamp.read version (Some "true"))
                      { Commit = BuildStamp.unknown
                        Dirty = false }
                      $"{version}"
          }

          test "this build carries a commit" {
              let commit = BuildStamp.current.Commit.Replace("-dirty", "")
              Expect.notEqual commit BuildStamp.unknown "stamped"
              Expect.equal commit.Length 7 "short sha"
              Expect.all commit System.Uri.IsHexDigit "hex"
          } ]
