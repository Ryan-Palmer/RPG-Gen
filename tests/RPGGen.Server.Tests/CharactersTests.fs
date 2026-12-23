/// The character library's routes (#330): what the page is told, and what a new-story request may ask of the library.
module RPGGen.Server.Tests.CharactersTests

open System
open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private fighter = Srd.tryClass "fighter" |> Option.get

let private odo: Creation.PcChoice =
    { Name = "Odo Marsh"
      Concept = "a miller who hears the river talk"
      Looks = "a stout old man with a white beard"
      Class = fighter.Key
      Array = (Creation.suggested fighter.Key).Value
      Plus2 = Strength
      Plus1 = Constitution
      Skills = List.truncate fighter.SkillCount fighter.SkillChoices
      Expertise = [] }

let private body (hero: Creation.PcChoice) (talk: string option) =
    let request: Characters.CharacterRequest = { Hero = hero; Talk = talk }
    Json.serialize request

[<Tests>]
let tests =
    testList
        "the character library's routes"
        [ test "a character the rules refuse is not taken, with every reason" {
              Expect.isOk (Characters.requested (body odo None)) "fine"

              Expect.equal
                  (Characters.requested (body odo (Some "  ")) |> Result.map _.Talk)
                  (Ok None)
                  "blank is not said"

              let reasons =
                  Expect.wantError (Characters.requested (body { odo with Name = ""; Looks = "" } None)) "refused"

              Expect.isGreaterThan reasons.Length 1 "both"
              Expect.isError (Characters.requested "{") "unreadable"
          }

          test "the page is told what is wrong with a file that reads, and of one that does not" {
              let folder = Path.Combine(Path.GetTempPath(), $"rpggen-library-{Guid.NewGuid():N}")
              Directory.CreateDirectory folder |> ignore

              try
                  File.WriteAllText(Path.Combine(folder, "odo.json"), body { odo with Skills = [] } None)
                  File.WriteAllText(Path.Combine(folder, "bad.json"), "{")
                  let library = Characters.library (CharacterStore.LibraryRoot folder)
                  let one = List.exactlyOne library.Characters
                  Expect.equal (one.Id, one.ClassName) ("odo", "Fighter") "shown"
                  Expect.isNonEmpty one.Problems "with what to mend"
                  Expect.equal (library.Unread |> List.map _.File) [ "bad.json" ] "the other told"
              finally
                  Directory.Delete(folder, true)
          }

          test "those who may turn up come from the library into the opening; an unknown one is refused" {
              let world: Creation.WorldChoice =
                  { FakeEngine.rolledWorld with
                      Party = [ { odo with Name = "Wren" } ] }

              let guestOf id =
                  if id = "odo" then
                      Ok(
                          CharacterLibrary.guest
                              { Hero = odo
                                Talk = None
                                Portrait = None }
                      )
                  else
                      Error "no such character in the library"

              let ask guests world =
                  Program.newStoryOf
                      guestOf
                      []
                      (Json.serialize (
                          { Tale = None
                            World = Some world
                            Style = None
                            Difficulty = None
                            Brief = None
                            Guests = guests }
                          : Program.NewStoryRequest
                      ))

              match ask (Some [ "odo" ]) world with
              | Ok(_, Backend.Written(spec, _), _) ->
                  Expect.equal (spec.Guests |> List.map _.Name) [ "Odo Marsh" ] "asked for"
              | other -> failtest $"{other}"

              Expect.isError (ask (Some [ "nobody" ]) world) "unknown"
              Expect.isError (ask (Some [ "odo" ]) { world with Party = [ odo ] }) "in the party already"
              Expect.isOk (ask None world) "none asked for"
          } ]
