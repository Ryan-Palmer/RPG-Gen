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
        Class = None
        Concept = ""
        Visual = look }

[<Tests>]
let tests =
    testList
        "Clips"
        [ test "people of one name and the same pronouns share a clip, in a name safe for a file" {
              let unknown name = // no pronouns: a log before #311
                  { person name "tall" with
                      Pronouns = None }

              let path name = Clips.path (unknown name)
              Expect.equal (path "Gondolier 2") (path "Gondolier") "one voice for a crowd"
              Expect.equal (path "Chapel Keeper") "clips/chapel-keeper.wav" "the name"

              let she =
                  { unknown "Guard 2" with
                      Pronouns = Some Pronouns.She }

              Expect.equal (Clips.path she) "clips/guard-she.wav" "a voice of her own"

              for name in [ "O'Dell"; "../up"; "a/b: c?"; "Élan" ] do
                  Expect.isFalse
                      ((path name).Substring("clips/".Length).IndexOfAny [| '/'; '\\'; ':'; '?'; '\'' |] >= 0)
                      name
          }

          test "a voice is made from the pronouns and the look (#311), and not from the plain look" {
              let keeper = person "Chapel Keeper" "stooped (very), grey robe"
              let she, he, they, it = Some Pronouns.She, Some Pronouns.He, Some Pronouns.They, Some Pronouns.It
              let voiced who pronouns = Clips.description (Some Pronouns.He) { who with Pronouns = pronouns }

              // One person, as their look says: a noun. Anyone else, only the voice's kind.
              let old = person "Old Keeper" "An old person, grey robe"
              let boy, child = person "Pip" "a skinny boy of nine", person "Wren" "A dwarf child, red braids"

              for who, pronouns, voice in
                  [ old, she, "A woman, An old person, grey robe"
                    old, he, "A man, An old person, grey robe"
                    old, they, "A person with an androgynous voice, An old person, grey robe"
                    boy, he, "A boy, a skinny boy of nine" // a child (#345)
                    child, she, "A girl, A dwarf child, red braids"
                    child, they, "A child with an androgynous voice, A dwarf child, red braids"
                    boy, None, "A boy, a skinny boy of nine"
                    person "Hob" "A stone giant, grey hide", he, "A male voice, A stone giant, grey hide"
                    person "Old Grey" "An old wolf", it, "An old wolf"
                    keeper, she, "A female voice, stooped very, grey robe"
                    keeper, he, "A male voice, stooped very, grey robe"
                    person "Reavers" "A band of goblins", they, "An androgynous voice, A band of goblins"
                    { keeper with Class = Some "bard" }, she, "A woman, stooped very, grey robe"
                    keeper, it, "stooped very, grey robe"
                    keeper, None, "A male voice, stooped very, grey robe" ] do // before #311: what the page says
                  Expect.equal (voiced who pronouns) (Some voice) voice

              Expect.equal
                  (Clips.description None { keeper with Pronouns = None })
                  (Some "stooped very, grey robe")
                  "and with nothing said"

              for person, why in
                  [ person "Stranger" PlayersView.publicLook, "the plain look"
                    person "Rustwarden" "Rustwarden", "a creature's name (#258)"
                    person "Stranger" " ", "no look" ] do
                  Expect.isNone
                      (Clips.description
                          None
                          { person with
                              Pronouns = Some Pronouns.He })
                      why
          }

          test "a child is one by who their look, else their concept, says they are" {
              let wren = person "Wren" "A dwarf child, red braids"

              for who, child, why in
                  [ wren, true, "a child"
                    { wren with Pronouns = None }, true, "in a log before #311"
                    { wren with
                        Pronouns = Some Pronouns.It },
                    false,
                    "no person"
                    person "Ada" "a tired woman with a child on her hip", false, "the first word"
                    { person "Pip" "patched coat" with
                        Concept = "a boy of the docks" },
                    true,
                    "the concept"
                    person "Keeper" "stooped, grey robe", false, "nothing says" ] do
                  Expect.equal (Portraits.isChild who) child why
          }

          test "a fork or a tear-out keeps no clip of someone who has no look yet" {
              let page look =
                  { NotebookPromptTests.blank 0 with
                      Events = [ CharacterCreated(person "Chapel Keeper" look) ] }

              Expect.equal (Clips.allPaths [ page "stooped" ]) (set [ Clips.path (person "Chapel Keeper" "") ]) "a look"
              Expect.isEmpty (Clips.allPaths [ page PlayersView.publicLook ]) "the plain look"
          }

          testTask "each quote is asked about in both orders, by number; nothing is asked with only the party there" {
              let mira, tam = person "Mira" "red hair", person "Tam" "old, bent"
              let page = "\"Go home,\" Tam says. \"Now.\""
              let asked = System.Collections.Concurrent.ConcurrentQueue<string>()

              let odds _ question answers _ =
                  asked.Enqueue question
                  Expect.equal answers [ "1"; "2"; "0" ] "the words"
                  Task.FromResult(Some(Map [ "1", 0.02; "2", 0.97; "0", 0.01 ]), Shared.marker "speakercheck")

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
