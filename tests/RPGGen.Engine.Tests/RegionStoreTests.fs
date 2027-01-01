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

/// A file with people, whose every secret and want has the word "hush".
let private peopled =
    """{ "Id": "vale-of-tamsin", "Name": "The Vale of Tamsin", "World": "Tamsin's world", "Year": 100,
  "Places": [
    { "Name": "The Mill", "Map": "Building", "Safe": true, "Hub": true, "People": [
      { "Name": "Rowan Pell (miller)", "Role": "miller", "Race": "human", "Sex": "female", "Known": [90, 110],
        "Wants": "hush, a new wheel", "Secret": "hush, a smuggler" },
      { "Name": "Ansel Pell", "Role": "old miller", "Known": [40, 60] },
      { "Name": "Unsure Osk", "Role": "carter" } ] },
    { "Name": "The Den", "Map": "Under", "Safe": false, "Hub": true, "People": [
      { "Name": "Grith", "Role": "robber", "Known": [90, 110] } ] },
    { "Name": "The Ford", "Map": "Water", "Safe": true, "Hub": false } ],
  "People": [ { "Name": "Mabry", "Role": "tinker, always on the road", "Known": [100, 100] } ] }"""

/// The campaign of ours, as a file that names this region, in its folder below the regions'.
let private campaignIn (folder: string) (region: string option) =
    let root = RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__)
    let text = File.ReadAllText(Path.Combine(root, "campaigns", "the-quiet-part.json"))
    let ready = Expect.wantOk (CampaignStore.read text) "ours reads"
    let campaigns = Path.Combine(folder, "campaigns")
    put campaigns "tale.json" (Json.serialize { ready.Campaign with Region = region })
    ready, CampaignStore.readFile (Path.Combine(campaigns, "tale.json"))

/// The one made-up known land, which the fake engine has too.
let fixtures = Path.Combine(RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__), "tests", "worlds")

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
          }

          test "who can be met: of safe places and the whole region, in the file's year, without what they hide (#516)" {
              within (fun folder ->
                  put folder "vale-of-tamsin.json" peopled
                  let ours, read = campaignIn folder (Some "vale-of-tamsin")
                  let ready = Expect.wantOk read "it reads"

                  Expect.equal
                      ready.Residents
                      [ { Name = "Rowan Pell"
                          People = Some "human"
                          Pronouns = Some Pronouns.She
                          Trade = "miller"
                          At = Some "The Mill"
                          Land = "The Vale of Tamsin" }
                        { Name = "Mabry"
                          People = None
                          Pronouns = None
                          Trade = "tinker, always on the road"
                          At = None
                          Land = "The Vale of Tamsin" } ]
                      "two of five"

                  Expect.equal ready.Events (ours.Events @ [ ResidentsKnown ready.Residents ]) "saved with the story"

                  let withOwn = Expect.wantOk (CampaignStore.withHeroes ready.Spec.Party ready) "begun with heroes"
                  Expect.equal (List.last withOwn) (ResidentsKnown ready.Residents) "with the player's own as well"

                  let world = Evolve.fold Evolve.empty ready.Events
                  Expect.equal (Prompts.residentsNote 0 "" world) "" "not before the place is known to be safe"

                  let note = Prompts.residentsNote 0 "" (Evolve.fold world [ PlaceJudged(world.PartyLocation, true) ])
                  Expect.stringContains note "- Rowan Pell (she/her), human: miller. Found at: The Mill." "a line"
                  Expect.isFalse (note.Contains "hush" || (Json.serialize ready.Events).Contains "hush") "no secret")
          }

          test "a campaign without a region is as it was, and one whose region cannot be read is refused (#516)" {
              within (fun folder ->
                  let ours, read = campaignIn folder None
                  Expect.equal (read |> Result.map _.Events) (Ok ours.Events) "as it was"

                  let refused (reason: string) =
                      let reasons = Expect.wantError (campaignIn folder (Some "vale-of-tamsin") |> snd) reason
                      Expect.stringContains (List.exactlyOne reasons) reason "why"

                  refused "there is no such file"
                  put folder "vale-of-tamsin.json" (peopled.Replace("\"Year\": 100,", ""))
                  refused "it has no Year"
                  put folder "vale-of-tamsin.json" (Json.serialize { known with World = None })
                  refused "it is of no known world"

                  let above = campaignIn folder (Some "../vale-of-tamsin") |> snd
                  Expect.isError above "a file elsewhere is not read")
          }

          test "a story begins in a known land: what the file says of its places is not asked of the model (#516)" {
              let lands, unread = RegionStore.openings fixtures
              Expect.isEmpty unread "ours reads"
              let land = List.exactlyOne lands
              Expect.equal (land.Id, land.World) ("vale-of-tamsin", "Tamsin's world") "the file"

              let world = Evolve.fold Evolve.empty (Expect.wantOk (Setup.opening land.Spec) "it opens")

              let named (places: Map<LocationId, 'value>) =
                  places |> Map.toList |> List.map (fun (id, value) -> world.Locations[id].Name, value) |> List.sort

              Expect.equal
                  (named world.Judged)
                  [ "The Drowned Wheel", false; "The Mill Green", true; "The Weigh House", true ]
                  "safe or not; the loft is no place of the file"

              Expect.equal (named world.Hubs |> List.filter snd) [ "The Mill Green", true ] "the hub"

              Expect.equal
                  (named world.Kinds |> List.head)
                  ("The Drowned Wheel", RPGGen.Core.PlaceKind.Water)
                  "its kind"

              Expect.equal (world.Regions |> List.map _.Name) [ "The Vale of Tamsin" ] "one map"
              Expect.equal world.Regions.Head.Places.Count 4 "with all four"

              Expect.equal
                  (Residents.near 0 "" world |> List.map _.Name)
                  [ "Rowan Pell"; "Mabry" ]
                  "who may be met at once"

              Expect.isFalse ((Json.serialize world.Residents).Contains "short weight") "and no secret"
              Expect.isTrue (World.isKnownLand world) "of a known world"
              Expect.equal (CampaignStore.published fixtures) [ "Grith" ] "the people of a place that is not safe"
              Expect.isFalse ((Json.serialize world).Contains "Grith") "who are not in the story"
          }

          test "without files there is no known land, and an opening that breaks a rule is left out (#516)" {
              within (fun folder ->
                  let none, unread = RegionStore.openings folder
                  Expect.isEmpty none "no folder"
                  Expect.isEmpty unread "and no fault"
                  put folder "plain.json" peopled
                  put folder "broken.json" "{ not json"
                  let lands, unread = RegionStore.openings folder
                  Expect.isEmpty lands "a region without an opening is only a region"
                  Expect.equal (unread |> List.map _.File) [ "broken.json" ] "and no fault")

              let text = File.ReadAllText(Path.Combine(fixtures, "vale-of-tamsin.json"))

              let refused (from: string) (into: string) (reason: string) =
                  within (fun folder ->
                      Expect.stringContains text from "the words are there"
                      put folder "vale.json" (text.Replace(from, into))
                      let lands, unread = RegionStore.openings folder
                      Expect.isEmpty lands reason
                      Expect.stringContains (List.exactlyOne unread).Reason reason "why")

              refused "\"Title\": \"The Vale of Tamsin\"" "\"Title\": \"The Vale\"" "is not the land's Name"
              refused "\"StartName\": \"The Mill Green\"" "\"StartName\": \"The Drowned Wheel\"" "no safe place"
              refused "\"Name\": \"Osk Tarrow\"" "\"Name\": \"Rowan\"" "somebody who lives there"
              refused "\"Class\": \"ranger\"" "\"Class\": \"miller\"" "unknown class"
              refused "\"World\": \"Tamsin's world\"," "" "no known world"
          } ]
