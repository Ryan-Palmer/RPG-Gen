/// #429: a page is not told of the club a harmless commoner is made with, in their line or in the page's facts. They hold
/// it all the same: a fight's numbers, a search and a request read the world.
module RPGGen.Engine.Tests.HarmlessClubTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private person: NewCharacter =
    { Name = "Wenna Pike"
      Concept = "a baker"
      Pronouns = Some Pronouns.She
      Visual = "a stout woman in a floury apron"
      Description = "She is setting out loaves."
      StatBlock = None
      Attitude = Indifferent
      Place = Place "here"
      Carrying = [] }

let private wenna = CharacterId "wenna-pike"

/// The world after a page that makes `spec`, and that page's events.
let private meets spec =
    let made = Samples.withSetup [ CreateCharacter spec ] { blank 1 with Events = setupEvents }

    (Expect.wantOk made "she is made").Events |> List.skip setupEvents.Length

/// What the storyteller reads of her: her line, and the facts of the page that made her, then `later`.
let private told spec (later: Event list) =
    let events = meets spec @ later
    let after = Evolve.fold world events

    let line = (Slice.stateSlice after []).Split '\n' |> Array.find _.Contains("- Wenna Pike [") |> _.Trim()

    let facts = Slice.facts world after events |> String.concat "\n"
    after, line, facts

/// The world after `ops`, by Core's own rules, from the world that the events `start` leave.
let private decided (start: Event list) (ops: Op list) =
    Samples.withSetup
        ops
        { blank 1 with
            Events = setupEvents @ start }
    |> Result.map (fun page -> page.Events |> List.skip setupEvents.Length)

/// Her line in the world that these events leave.
let private lineAfter events =
    (Slice.stateSlice (Evolve.fold world events) []).Split '\n'
    |> Array.find _.Contains("- Wenna Pike [")

let private club (world: World) = World.itemsHeldBy wenna world |> List.find _.Kind.IsWeapon

let private isTold name why (_, line: string, facts: string) =
    Expect.stringContains line $"carrying {name}" $"{why}: in the line"
    Expect.stringContains facts $"Wenna Pike readies {name}" $"{why}: in the facts"

[<Tests>]
let tests =
    testList
        "the club of a harmless commoner (#429)"
        [ test "the storyteller is not told, and she holds it" {
              for attitude in [ Indifferent; Friendly ] do
                  let after, line, facts = told { person with Attitude = attitude } []
                  Expect.isFalse (line.Contains "Club") $"{attitude}: not in her line"
                  Expect.isFalse (facts.Contains "Club") $"{attitude}: not in the facts"
                  Expect.stringContains facts "Wenna Pike appears" "she is"
                  Expect.isTrue (after.Characters[wenna].Equipped.Contains (club after).Id) "in her hand in the state"

                  Expect.contains (Asked.holdings after wenna |> List.map _.Name) "Club" "it can be asked for or taken"
                  Expect.isTrue (Set.contains "club" (Objects.known after)) "and is a thing that is here"
          }

          test "her line and facts are those of somebody made with empty hands, as on the road (#348)" {
              let events = meets person
              let bare = events |> List.filter _.IsCharacterCreated

              let read events =
                  let after = Evolve.fold world events
                  Slice.stateSlice after [], Slice.facts world after events

              Expect.equal (read events) (read bare) "nothing more, nothing less"
          }

          test "what else she carries is told" {
              let _, line, facts =
                  told
                      { person with
                          Carrying = [ "Bread Peel" ] }
                      []

              Expect.stringContains line "carrying Bread Peel." "only the peel"
              Expect.stringContains facts "there is Bread Peel" "made on this page"
          }

          test "a foe's club is told, and so is that of somebody who turns hostile" {
              told { person with Attitude = Hostile } [] |> isTold "Club" "made hostile"
              told person [ AttitudeChanged(wenna, Hostile) ] |> isTold "Club" "turned"
          }

          test "a club or cudgel in her own look is told" {
              told
                  { person with
                      Visual = "a stout woman with a cudgel at her belt" }
                  []
              |> isTold "Club" "by its other name"

              told
                  { person with
                      Visual = "a stout woman with a knotted club" }
                  []
              |> isTold "Club" "her look"

              told
                  { person with
                      Description = "She leans on a club." }
                  []
              |> isTold "Club" "as she is now"
          }

          test "somebody made as a guard keeps the guard's spear" {
              let _, line, facts = told { person with StatBlock = Some "guard" } []
              Expect.stringContains line "Spear" "in the line"
              Expect.stringContains facts "Wenna Pike readies Spear" "in the facts"
          }

          test "a weapon the story gave her is told" {
              let hatchet: Item =
                  { Id = ItemId "old-club"
                    Name = "Club"
                    Kind = Weapon "club"
                    Description = "Her father's, dark with oil."
                    Holder = HeldBy wenna
                    Quantity = 1
                    Tags = Set.empty }

              let _, line, facts = told person [ ItemCreated hatchet; Equipped(wenna, hatchet.Id) ]
              Expect.stringContains line "carrying Club." "one club, not two"
              Expect.stringContains facts "there is Club: Her father's, dark with oil." "made by an op"
          }

          test "somebody who turns hostile on a later page has the club named from that page on" {
              let turned = Expect.wantOk (decided (meets person) [ SetAttitude(wenna, Hostile) ]) "she turns"
              Expect.isFalse ((lineAfter (meets person)).Contains "Club") "not before"
              Expect.stringContains (lineAfter turned) "carrying Club" "from then on"
          }

          test "a club that an op made or named is told, said of or not, readied or not" {
              let club description =
                  CreateItem
                      { Name = "Club"
                        Description = description
                        Category = ItemCategory.Weapon
                        SrdKey = Some "club"
                        ValueCp = None
                        Destination = Destination "wenna-pike"
                        Quantity = 1 }

              let met = Evolve.fold world (meets person)

              for description in [ ""; "Knotted ash." ] do
                  let given = Expect.wantOk (decided (meets person) [ club description ]) "made"

                  let theirs =
                      World.itemsHeldBy wenna (Evolve.fold world given)
                      |> List.find (fun item -> item.Kind.IsWeapon && not (met.Items.ContainsKey item.Id))

                  let readied = Expect.wantOk (decided given [ Equip(wenna, theirs.Id) ]) "readied"

                  for events in [ given; readied ] do
                      Expect.stringContains (lineAfter events) "carrying Club." $"'{description}': one club, not two"

              told { person with Carrying = [ "Club" ] } []
              |> fun (_, line, facts) ->
                  Expect.stringContains line "carrying Club." "made with it"
                  Expect.stringContains facts "there is Club" "and told as made"
          }

          test "the club of the dead is told, so that a search finds it" {
              let _, line, _ = told person [ LifeChanged(wenna, Dead) ]
              Expect.stringContains line "carrying Club" "on the body"
          }

          test "handed to a hero, it is told" {
              let after = Evolve.fold world (meets person)
              let item = (club after).Id
              let given = [ Unequipped(wenna, item); ItemTransferred(item, HeldBy mira) ]
              let after' = Evolve.fold after given
              Expect.contains (Slice.facts after after' given) "Club: now with Mira" "the hero has it"
              Expect.stringContains (Slice.stateSlice after' []) "Club [club]" "on the hero's sheet"
          } ]
