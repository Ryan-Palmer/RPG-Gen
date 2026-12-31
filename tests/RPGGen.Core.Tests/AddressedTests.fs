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
    | Addressed.Perhaps people when people = company -> "perhaps nobody"
    | Addressed.Perhaps people -> people |> List.map _.Name |> String.concat ", " |> sprintf "perhaps %s"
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
                    "Hob tells Mira where he hid the key.", "anyone"
                    "\"Hob, is there an inn here?\" asks Mira.", "anyone"
                    "Mira whispers to Bram so Hob can't hear.", "perhaps nobody"
                    "Mira warns Bram Hob has a knife.", "perhaps nobody"
                    "Mira asks Bram and Hob what they saw.", "only Hob Tarrant" ]
          }

          test "what is only spoken of is no act: a talk word in a quote, or after 'can', 'to' or 'not'" {
              expect
                  [ dora ]
                  [ "\"When did you last speak with Master Corvus?\"", "anyone"
                    "Mira asks where we can speak to Master Corvus.", "anyone"
                    "Mira asks to speak with Master Corvus.", "anyone"
                    "Fenn threatens to tell Master Corvus about her.", "anyone" ]

              expect [ dora; hob ] [ "Bram warns Mira not to tell Hob anything.", "anyone" ]
          }

          test "a part of the name of somebody elsewhere, or their servant, is not them" {
              expect
                  [ dora ]
                  [ "Mira asks the master about the bell.", "anyone"
                    "Mira asks Master Corvus's clerk for the ledger.", "anyone" ]

              let harl = person "old-man-harl" "Old Man Harl" (Some Pronouns.He) "a bent man"

              expect
                  [ harl; hob ]
                  [ "Mira asks the man with the beard.", "anyone"; "Mira asks Old Man Harl.", "only Old Man Harl" ]
          }

          test "somebody hidden from the players is not told of" {
              let hidden = { corvus with Tags = Set [ "hidden" ] }

              let secret =
                  { town with
                      Characters = town.Characters.Add(hidden.Id, hidden) }

              Expect.equal
                  (Addressed.answerers secret [ dora ] "Mira asks Master Corvus about the bell.")
                  Addressed.AnyoneHere
                  "left to the model"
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
                    "Mira asks a few questions about the fog.", "anyone"
                    "Mira nods with a smile and asks what the eels cost.", "anyone"
                    "Mira asks a local where the harbour is.", "anyone"
                    "Mira asks the first person she sees where the harbour is.", "anyone"
                    "Mira asks what the eels cost\nBram waits by the door", "anyone"
                    "Mira asks what the eels cost.", "anyone"
                    "Mira looks at the sea.", "anyone" ]
          }

          test "somebody here who is named in the same breath may still be spoken to (#504)" {
              expect
                  [ dora; hob ]
                  [ "I tell Master Corvus to wait, then order two ales from Hob.", "perhaps Hob Tarrant"
                    "I wonder who warns Master Corvus when a boat comes. What does Hob think?", "perhaps Hob Tarrant"
                    "Bram warns Master Corvus off with a shout. \"Hob, two bowls of stew!\"", "perhaps Hob Tarrant" ]

              expect
                  [ hob ]
                  [ "I tell Master Corvus not to worry, then I lean on the bar and order two ales from Hob.",
                    "perhaps nobody"
                    "I tell her not to worry, then I lean on the bar and order two ales from Hob.", "perhaps nobody" ]

              // Named only in what is said to the one who is not here.
              expect
                  [ dora; hob ]
                  [ "I ask Master Corvus about Hob.", "only "
                    "\"Evening, all of you,\" I say, and tell Master Corvus about Hob.", "only "
                    "I tell Master Corvus that Hob owes us two ales.", "only " ]

              expect
                  [ dora ]
                  [ "We ask him what he knows of Dorotea.", "only "
                    "Dorotea, have you seen him? Mira asks him to wait by the door.", "perhaps nobody" ]
          }

          test "a first question or a next page is nobody (#504)" {
              expect
                  [ hob ]
                  [ "We ask the next question: where were you last night?", "anyone"
                    "I ask the first thing that comes to mind: is he married?", "anyone"
                    "I tell the first joke that comes to mind.", "anyone"
                    "Mira turns to the next page of the ledger and reads it out.", "anyone"
                    "I offer the next round.", "anyone"
                    "I ask the next few questions on my list.", "anyone"
                    "I ask the next guard about the gate.", "only " ]

              expect
                  [ dora; hob ]
                  [ "Mira turns to the next page of the ledger, then asks Dorotea what it says.", "only Dorotea Pinn"
                    "I tell the first joke that comes to mind, then ask Hob for two ales.", "only Hob Tarrant"
                    "I turn to the next page, then ask Master Corvus about it.", "only "
                    "I turn to the next page and ask Mira to read it.", "perhaps nobody" ]
          }

          test "one person by a trade that nobody here has on record is found, as the player wrote it (#415)" {
              for input, expected in
                  [ "Mira asks the innkeeper what a room costs.", Some "the innkeeper"
                    "Mira goes back to the lamplighter and asks the old smith if he saw her.", Some "the old smith"
                    // Dorotea is one, by her concept.
                    "Mira asks the eel seller what she has left.", None
                    "Mira asks the innkeepers what a room costs.", None
                    "Mira asks the crowd on the steps who shut the chapel.", None
                    "Mira calls to the woods.", None
                    "Mira asks Hob Tarrant what the toll is.", None
                    "Mira looks at the innkeeper.", None ] do
                  Expect.equal (Addressed.unrecorded town input) expected input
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

              let joins who reply : Recruit.Answer =
                  { Who = who
                    Reply = reply
                    Animal = false }

              Expect.equal (onPage (Some asked) None) (Addressed.Only [ hob ]) "the one who said yes"

              Expect.equal
                  (onPage None (Some(joins corvus.Id Recruit.Joins)))
                  (Addressed.Only [])
                  "a new member is not of the company, and no bystander answers"

              Expect.equal
                  (Addressed.onPage
                      town
                      [ dora; hob ]
                      None
                      (Some(joins corvus.Id Recruit.Joins))
                      "Mira asks Corvus along, and Bram asks Hob what the toll is.")
                  (Addressed.Only [ hob ])
                  "somebody else named on that page may"

              Expect.equal (onPage None (Some(joins dora.Id Recruit.Refuses))) (Addressed.Only [ dora ]) "a refusal"

              Expect.equal
                  (onPage None (Some(joins dora.Id Recruit.NotAsked)))
                  (Addressed.Only [ dora; hob ])
                  "not asked"

              Expect.equal (onPage None None) Addressed.AnyoneHere "nothing asked"

              // An animal that was asked along (#319) answers nothing: whoever the words are put to may.
              for reply in [ Recruit.Joins; Recruit.Refuses; Recruit.NotAsked ] do
                  let animal =
                      Some
                          { joins corvus.Id reply with
                              Animal = true }

                  Expect.equal (onPage None animal) Addressed.AnyoneHere $"an animal, {reply}"

                  Expect.equal
                      (Addressed.onPage town [ dora; hob ] None animal "Mira asks Hob whose dog it is.")
                      (Addressed.Only [ hob ])
                      $"somebody asked beside it, {reply}"
          } ]
