/// The Resolver schema on the Resolver sets' fixtures (#137): narrowing an op's targets never takes the op away. The
/// first try (#131 b) dropped MoveParty where the party's place was the only one (compass-beach), and lost the
/// shore-path item.
module RPGGen.Eval.Tests.ResolverSchemaTests

open System.Text.Json
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// The Resolver schema's op cases for a world, by name, each with its body.
let private opCases (world: World) =
    use document = JsonDocument.Parse(Schema.forType<Resolution>(Schema.Ids.ofWorld world))

    document.RootElement.GetProperty("properties").GetProperty("Ops").GetProperty("items").GetProperty("anyOf")
    |> _.EnumerateArray()
    |> Seq.map (fun case ->
        let named = case.GetProperty("properties").EnumerateObject() |> Seq.head
        named.Name, named.Value.GetRawText())
    |> Map.ofSeq

/// The enum of one field of an op case, as written in the schema.
let private enumOf (body: string) (field: string) =
    use document = JsonDocument.Parse body

    document.RootElement.GetProperty("properties").GetProperty(field).GetProperty("enum").EnumerateArray()
    |> Seq.map (fun value -> value.GetString() |> nonNull)
    |> Seq.toList

[<Tests>]
let tests =
    testList
        "resolver schema (#137)"
        [ test "every Resolver-set fixture offers MoveParty, MoveCharacter and UpdateDescription" {
              for name in [ "compass-beach"; "bell-steps"; "greyhollow-gate"; "tam-nets" ] do
                  let world = Fixtures.world name
                  let cases = opCases world

                  for op in [ "MoveParty"; "MoveCharacter"; "UpdateDescription"; "CreateLocation" ] do
                      Expect.isTrue (cases.ContainsKey op) $"{name}: {op} is offered"

                  let towards = enumOf cases["MoveParty"] "toward"
                  Expect.equal (List.last towards) NextPlace.created $"{name}: MoveParty can enter a new place"

                  Expect.equal
                      towards
                      ((world.Locations.Keys |> Seq.map Id.location |> Seq.toList) @ [ NextPlace.created ])
                      $"{name}: MoveParty offers every place (code drops a move to here), then the new one"

                  Expect.equal
                      (enumOf cases["MoveCharacter"] "who")
                      (world.Characters.Keys |> Seq.map Id.character |> Seq.toList)
                      $"{name}: MoveCharacter keeps every character (code turns a member's move into MoveParty)"

                  let described = cases["UpdateDescription"]
                  Expect.isFalse (described.Contains "\"Location\"") $"{name}: no place's description"
                  Expect.isFalse (described.Contains "\"Quest\"") $"{name}: no quest's goal"
          }

          test "the shore-path fixture: MoveParty offers the new place, and taking it enters the place" {
              let world = Fixtures.world "compass-beach"
              Expect.equal world.Locations.Count 1 "the party's place is the only one"
              let cases = opCases world

              Expect.equal
                  (enumOf cases["MoveParty"] "toward")
                  [ Id.location world.PartyLocation; NextPlace.created ]
                  "here, or the new place"

              // The reverted run's answer shape, with the move written as the schema now offers it: the place is made
              // without entering it, and MoveParty "new" (here written first) takes the party in.
              let landing =
                  CreateLocation
                      { Name = "Old Ferry Landing"
                        Description = "a rotting pier"
                        Visual = "grey planks"
                        ConnectTo = Some(Place "here")
                        WayThere = "follow the shore path"
                        WayBack = "back along the shore"
                        PartyEntersNow = false }

              let ops, dropped = Mechanics.shapeMoves world [ MoveParty(NextPlace NextPlace.created); landing ]
              Expect.isEmpty dropped "nothing dropped"

              let context: Decide.Ctx =
                  { Rng = Rng.fixedRolls [ 4 ]
                    AttackedThisPage = Set.empty
                    MayStopFighting = Set.empty }

              let after, events, rejected = Decide.applyOps context world ops
              Expect.isEmpty rejected "nothing rejected"
              Expect.equal after.PartyLocation (LocationId "old-ferry-landing") "the party is on the landing"
              Expect.isTrue (events |> List.exists _.IsPartyMoved) "the Resolver set's 'moved' label holds"
          } ]
