/// Whose voice, and from what (#46, docs/design/npc-voices.md): where a clip lives, what it is designed from, and the
/// speaker question asked of each quote in both orders.
module RPGGen.Engine.Tests.ClipsTests

open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private anyone =
    match Setup.opening Samples.compass with
    | Ok events -> (Evolve.fold Evolve.empty events).Characters.Values |> Seq.head
    | Error error -> failwithf "%A" error

let private person (name: string) (look: string) =
    { anyone with
        Id = CharacterId(Slug.ofName name)
        Name = name
        Visual = look }

[<Tests>]
let tests =
    testList
        "Clips"
        [ test "people of one name share a clip, in a name safe for a file" {
              let path name = Clips.path (person name "tall")
              Expect.equal (path "Gondolier 2") (path "Gondolier") "one voice for a crowd"
              Expect.equal (path "Chapel Keeper") "clips/chapel-keeper.wav" "the name"

              for name in [ "O'Dell"; "../up"; "a/b: c?"; "Élan" ] do
                  Expect.isFalse
                      ((path name).Substring("clips/".Length).IndexOfAny [| '/'; '\\'; ':'; '?'; '\'' |] >= 0)
                      name
          }

          test "a voice is made from the pronouns and the look (#311), and not from the plain look" {
              let keeper = person "Chapel Keeper" "stooped (very), grey robe"
              let voiced pronouns = Clips.description { keeper with Pronouns = pronouns }
              Expect.equal (voiced (Some Pronouns.She)) (Some "A woman, stooped very, grey robe") "she"
              Expect.equal (voiced (Some Pronouns.He)) (Some "A man, stooped very, grey robe") "he"

              Expect.equal
                  (voiced (Some Pronouns.They))
                  (Some "A person with an androgynous voice, stooped very, grey robe")
                  "they: said outright, never left to a guess"

              Expect.equal (voiced (Some Pronouns.It)) (Some "stooped very, grey robe") "it: the look says what it is"
              Expect.equal (voiced None) (Some "stooped very, grey robe") "a log before #311: the look alone"

              for person, why in
                  [ person "Stranger" PlayersView.publicLook, "the plain look"
                    person "Rustwarden" "Rustwarden", "a creature's name (#258)"
                    person "Stranger" " ", "no look" ] do
                  Expect.isNone
                      (Clips.description
                          { person with
                              Pronouns = Some Pronouns.He })
                      why
          }

          test "a fork or a tear-out keeps no clip of someone who has no look yet" {
              let page look =
                  { NotebookPromptTests.blank 0 with
                      Events = [ CharacterCreated(person "Chapel Keeper" look) ] }

              Expect.isTrue ((Clips.allPaths [ page "stooped" ]).Contains "clips/chapel-keeper.wav") "a look"
              Expect.isEmpty (Clips.allPaths [ page PlayersView.publicLook ]) "the plain look"
          }

          testTask "each quote is asked about in both orders, by number; nothing is asked with only the party there" {
              let mira, tam = person "Mira" "red hair", person "Tam" "old, bent"
              let page = "\"Go home,\" Tam says. \"Now.\""
              let asked = System.Collections.Concurrent.ConcurrentQueue<string>()

              let odds _ question answers _ =
                  asked.Enqueue question
                  Expect.equal answers [ "1"; "2"; "0" ] "the words"
                  Task.FromResult(Some(Map [ "1", 0.02; "2", 0.97; "0", 0.01 ]))

              let! spoken = SideQuestions.askSpeakers odds [ mira.Id ] [ mira; tam ] page Unchecked.defaultof<_>
              Expect.equal asked.Count 4 "two quotes, two orders"
              Expect.equal (asked |> Seq.distinct |> Seq.length) 4 "each its own question"
              Expect.stringContains (Seq.head asked) "Tam, old, bent" "who they are"
              Expect.equal (spoken |> List.map (fun (_, _, person) -> person)) [ Some tam; Some tam ] "Tam"

              let! alone = SideQuestions.askSpeakers odds [ mira.Id ] [ mira ] page Unchecked.defaultof<_>
              Expect.equal asked.Count 4 "nothing more asked"

              Expect.all
                  alone
                  (fun (_: Speakers.Quote, odds: Map<string, float> option list, person: Character option) ->
                      odds.IsEmpty && person.IsNone)
                  "the narrator"
          } ]
