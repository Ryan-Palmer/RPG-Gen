/// The player's own regions (#514): added to ours, and a bad file harms nothing.
module RPGGen.Engine.Tests.RegionStoreTests

open System
open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Core.Tables.Rows
open RPGGen.Engine

let private ours = Regions.regions

/// One of ours, as a file of a known world would have it.
let private known =
    { ours.Head with
        Id = "vale-of-tamsin"
        Name = "The Vale of Tamsin"
        World = Some "Tamsin's world" }

let private within (work: string -> unit) =
    let folder = Path.Combine(Path.GetTempPath(), $"rpggen-worlds-{Guid.NewGuid():N}")

    try
        work folder
    finally
        if Directory.Exists folder then
            Directory.Delete(folder, true)

let private put (folder: string) (file: string) (text: string) =
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, file), text)

[<Tests>]
let tests =
    testList
        "The regions there are (#514)"
        [ test "without the folder there are ours, and it is not made" {
              within (fun folder ->
                  Expect.equal (RegionStore.all folder) (ours, []) "ours alone"
                  Expect.isFalse (Directory.Exists folder) "no folder")
          }

          test "a file adds its region after ours" {
              within (fun folder ->
                  put folder "vale.json" (Json.serialize known)
                  put folder "unsure.txt" "a note"
                  Expect.equal (RegionStore.all folder) (ours @ [ known ], []) "one more")
          }

          test "a file that is no region, breaks a rule or takes an Id is told apart, and the rest are read" {
              within (fun folder ->
                  put folder "a-broken.json" "{ not json"
                  put folder "b-short.json" (Json.serialize { known with Id = "short"; Places = [] })
                  put folder "c-same.json" (Json.serialize { known with Id = ours.Head.Id })
                  put folder "d-vale.json" (Json.serialize known)

                  let regions, unread = RegionStore.all folder
                  Expect.equal regions (ours @ [ known ]) "the good one"

                  Expect.equal
                      (unread |> List.map _.File)
                      [ "a-broken.json"; "b-short.json"; "c-same.json" ]
                      "the others by name"

                  Expect.stringContains unread[1].Reason "0 places" "the rule it breaks"
                  Expect.stringContains unread[2].Reason "another region" "the Id")
          } ]
