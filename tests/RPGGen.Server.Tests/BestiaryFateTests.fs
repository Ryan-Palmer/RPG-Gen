/// The Bestiary (#40): someone the party saw fall, and the conditions they saw come and go.
module RPGGen.Server.Tests.BestiaryFateTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private fixture = Fixture.story
let private tam = CharacterId "old-tam"
let private landing = LocationId "old-ferry-landing" // where the party is at the end of the fixture

let private withPages (pages: Event list list) : Store.Story =
    let last = List.last fixture.Pages

    { fixture with
        Pages =
            fixture.Pages
            @ (pages
               |> List.mapi (fun index events ->
                   { last with
                       Number = last.Number + 1 + index
                       Rolls = []
                       Narration = Fixture.naming events
                       Events = events })) }

let private stranger (id: string) (name: string) =
    let tamThen = fixture.World.Characters[tam]

    { tamThen with
        Id = CharacterId id
        Name = name
        Location = landing
        Life = Alive
        Hp =
            { tamThen.Hp with
                Current = tamThen.Hp.Max }
        Attitude = Hostile
        Description = $"{name}, as first seen"
        Tags = Set.empty }

[<Tests>]
let tests =
    testList
        "bestiary fates"
        [ test "someone seen to fall is fallen, from the page they fell; their conditions are noted as they come and go" {
              let brute = stranger "brute" "Brute"
              let id = brute.Id

              let story =
                  withPages
                      [ [ CharacterCreated brute ]
                        [ ConditionAdded(id, Frightened, None) ]
                        [ ConditionRemoved(id, Frightened); LifeChanged(id, Down) ] ]

              let first = (List.last fixture.Pages).Number + 1

              let view =
                  Bestiary.people (fun _ -> None) story.Pages |> List.find (fun person -> person.Name = "Brute")

              Expect.equal view.Life "down" "down"
              Expect.equal view.Fate "fallen" "fell"
              Expect.equal view.FatePage (Some(first + 2)) "the page they fell"
              let notes = view.Notes |> List.map (fun note -> note.Page, note.Text)
              Expect.contains notes (first + 1, "Became frightened") "condition added, in lower case"
              Expect.contains notes (first + 2, "No longer frightened") "condition removed"
              Expect.contains notes (first + 2, "Fell") "fell"
          } ]
