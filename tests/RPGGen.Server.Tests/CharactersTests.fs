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
      Pronouns = Some Pronouns.He
      Concept = "a miller who hears the river talk"
      Looks = "a stout old man with a white beard"
      Class = fighter.Key
      Array = (Creation.suggested fighter.Key).Value
      Plus2 = Strength
      Plus1 = Constitution
      Skills = List.truncate fighter.SkillCount fighter.SkillChoices
      Expertise = [] }

let private body (hero: Creation.PcChoice) (talk: string option) =
    let request: Characters.CharacterRequest =
        { Hero = hero
          Talk = talk
          Voice = None
          Meet = None
          Take = None
          DropVoice = None }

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
              Expect.isError (Characters.requested (body { odo with Pronouns = None } None)) "pronouns must be chosen"
          }

          test "the page is told what is wrong with a file that reads, and of one that does not" {
              let folder = Path.Combine(Path.GetTempPath(), $"rpggen-library-{Guid.NewGuid():N}")
              Directory.CreateDirectory folder |> ignore

              try
                  File.WriteAllText(Path.Combine(folder, "odo.json"), body { odo with Skills = [] } None)
                  File.WriteAllText(Path.Combine(folder, "older.json"), body { odo with Pronouns = None } None)
                  File.WriteAllText(Path.Combine(folder, "bad.json"), "{")
                  let library = Characters.library (CharacterStore.LibraryRoot folder)
                  let one = library.Characters |> List.find (fun one -> one.Id = "odo")
                  let older = library.Characters |> List.find (fun one -> one.Id = "older")
                  Expect.isEmpty older.Problems "no pronouns yet is nothing to mend"
                  Expect.equal (one.Id, one.ClassName) ("odo", "Fighter") "shown"
                  Expect.isNonEmpty one.Problems "with what to mend"
                  Expect.equal (library.Unread |> List.map _.File) [ "bad.json" ] "the other told"
              finally
                  Directory.Delete(folder, true)
          } ]
