/// Whom the player's words are put to, and so who may answer (#491, docs/design/wrong-answerer.md).
module RPGGen.Core.Tests.AddressedTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private person id name pronouns visual =
    { world.Characters[CharacterId "old-tam"] with
        Id = CharacterId id
        Name = name
        Pronouns = pronouns
        Concept = "eel seller"
        Visual = visual
        Description = "" }

let private dora = person "dorotea-pinn" "Dorotea Pinn" None "a round-faced woman"
let private hob = person "hob-tarrant" "Hob Tarrant" (Some Pronouns.He) "a tall man"
let private corvus = person "master-corvus" "Master Corvus" None "a thin man"

/// Corvus is known, but not here.
let private town =
    { world with
        Characters = [ dora; hob; corvus ] |> List.fold (fun people one -> people.Add(one.Id, one)) world.Characters }

let private read company input =
    match Addressed.answerers town company input with
    | Addressed.Only people -> people |> List.map _.Name |> String.concat ", " |> sprintf "only %s"
    | Addressed.PerhapsNobody -> "perhaps nobody"
    | Addressed.AnyoneHere -> "anyone"

let private expect company cases =
    for input, expected in cases do
        Expect.equal (read company input) expected input

[<Tests>]
let tests =
    testList
        "who may answer the player's words (#491)"
        [ test "the one named is the only one who may" {
              expect
                  [ dora; hob ]
                  [ "Mira asks Hob Tarrant what the toll is.", "only Hob Tarrant"
                    "How did it sink, Mira asks Dorotea, with no rock near?", "only Dorotea Pinn"
                    "Mira thanks Dorotea and asks what she wants for her help.", "only Dorotea Pinn"
                    "Mira greets Dorotea while Bram speaks with Hob.", "only Dorotea Pinn, Hob Tarrant"
                    "Mira tells Bram to wait, then asks Hob about the tide.", "only Hob Tarrant" ]
          }

          test "somebody known who is elsewhere: nobody answers for them" {
              expect [ dora ] [ "Mira asks Master Corvus about the bell.", "only " ]
          }

          test "words put to a hero are only perhaps for somebody else, whoever they are about" {
              expect
                  [ hob ]
                  [ "Bram asks Mira what she makes of Hob Tarrant.", "perhaps nobody"
                    "Mira reminds Bram that they split everything.", "perhaps nobody"
                    "Hob tells Mira where he hid the key.", "anyone" ]
          }

          test "somebody still to be met, or a him where only women are, is nobody here" {
              expect
                  [ dora ]
                  [ "Mira asks the first clerk we meet how long he has worked here.", "only "
                    "We ask him what he has seen.", "only "
                    "Mira asks to speak with the lad from the stall, and gives him a bun.", "only "
                    "Mira asks an eel seller about the catch.", "anyone"
                    "We ask her what she has seen.", "anyone" ]

              expect [ dora; hob ] [ "We ask him what he has seen.", "anyone" ]
          }

          test "a trade, a thing or no name at all is left to the model" {
              expect
                  [ dora ]
                  [ "Mira asks the guard about the gate.", "anyone"
                    "We offer a few coins for useful information.", "anyone"
                    "Mira asks what the eels cost.", "anyone"
                    "Mira looks at the sea.", "anyone" ]
          }

          test "a page that has asked somebody already lets only them answer" {
              let onPage answer joining = Addressed.onPage town [ dora; hob ] answer joining "Mira looks at the sea."

              let asked: Asked.Answer =
                  { Ask =
                      { Person = hob.Id
                        Favour = Asked.Favour.Deed
                        Open = true
                        Named = true }
                    Yes = true }

              let joins who reply : Recruit.Answer = { Who = who; Reply = reply }
              Expect.equal (onPage (Some asked) None) (Addressed.Only [ hob ]) "the one who said yes"

              Expect.equal
                  (onPage None (Some(joins corvus.Id Recruit.Joins)))
                  (Addressed.Only [])
                  "a new member is not of the company, and no bystander answers"

              Expect.equal (onPage None (Some(joins dora.Id Recruit.Refuses))) (Addressed.Only [ dora ]) "a refusal"

              Expect.equal
                  (onPage None (Some(joins dora.Id Recruit.NotAsked)))
                  (Addressed.Only [ dora; hob ])
                  "not asked"

              Expect.equal (onPage None None) Addressed.AnyoneHere "nothing asked"
          } ]
