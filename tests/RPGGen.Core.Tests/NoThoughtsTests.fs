/// What only the storyteller knows, and the model's own reasoning, never stand before the players (docs/design/no-thoughts.md).
module RPGGen.Core.Tests.NoThoughtsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private wolf = world.Characters[CharacterId "wolf"]
let private mira = world.Characters[CharacterId "mira"]

let private names = [ "Mira"; "Bram"; "Wren"; wolf.Name; "The Quiet Rower" ]

let private rower =
    { wolf with
        Id = CharacterId "rower"
        Name = "The Quiet Rower"
        Visual = "An old man in a heavy hooded cloak."
        Concept = "a spy of the Reed Hand"
        Description = "The rower is a member of the Reed Hand, acting under duress." }

let private page number input narration =
    { ArcTests.blank with
        Number = number
        Input = input
        Narration = narration }

let private pages =
    [ page 1 "Who is he?" "The rower said nothing. Somebody spoke of the Reed Hand."
      page 2 "We wait." "A member of the crew looked on, under duress, acting tired." ]

[<Tests>]
let tests =
    testList
        "no secrets and no thoughts before the players"
        [ test "who somebody is stays hidden until one page tells it" {
              let shown = PlayersView.asKnown world pages rower
              Expect.equal shown.Description rower.Visual "their look instead, though every word stood on some page"
              Expect.equal shown.Concept "someone who joined the party" "nor what they are"

              let told =
                  pages
                  @ [ page 3 "We ask him." "He was a member of the Reed Hand, he said, and acting under duress: a spy." ]

              Expect.equal (PlayersView.asKnown world told rower) rower "all of it, once it is told"
          }

          test "a companion's plain work is known, and not what became of them or what they hide (#582)" {
              let beside concept =
                  { rower with
                      Kind = PlayerCharacter
                      Joined = Some(GameTime 60)
                      Concept = concept }

              let shown person = (PlayersView.asKnown world pages person).Concept
              let reader = beside "A hull reader who has gone deaf to all sounds except the screaming"
              Expect.equal (shown reader) "A hull reader" "his work"
              Expect.equal (shown (beside "a baker, and the last heir of the house")) "a baker" "and not the heir"

              Expect.equal
                  (shown (beside "a tired old ferryman, who saw the murder"))
                  "a tired old ferryman"
                  "and no more"

              Expect.equal (shown (beside "a ferrywoman who lost her boat")) "a ferrywoman" "the boat is lost, not she"

              for secret in
                  [ "an alchemist disguised as a beggar"
                    "a priest who secretly serves the drowned god"
                    "the missing surveyor"
                    "a spy of the Reed Hand"
                    "a smuggler with a kind face"
                    "the smuggler's eyes" ] do
                  Expect.equal (shown (beside secret)) PlayersView.joined secret
                  Expect.isNone (Arms.skillOf (beside secret)) $"{secret}: nor a skill that tells it"

              Expect.equal
                  (shown
                      { reader with
                          Joined = None
                          Kind = NonPlayer })
                  PlayersView.joined
                  "of others only what a page tells"
          }

          test "what everybody can see stays" {
              let tired =
                  { rower with
                      Description = "is leaning on the crutch, in his heavy cloak" }

              let seen = pages @ [ page 3 "We look." "The rower leaned back, leaning hard on a crutch." ]
              Expect.equal (PlayersView.asKnown world seen tired).Description tired.Description "the page and the look"
          }

          test "a hero is as the player made them, whatever the storyteller adds" {
              let made =
                  { ArcTests.blank with
                      Events = [ CharacterCreated mira ] }

              Expect.equal (PlayersView.asKnown world [ made ] mira) mira "the player's own words"

              let guilty =
                  { mira with
                      Description = "secretly works for the Reed Hand" }

              Expect.equal
                  (PlayersView.asKnown world [ made ] guilty).Description
                  mira.Description
                  "not the storyteller's"
          }

          test "a guess that is right is not confirmed" {
              let guess = pages @ [ page 3 rower.Description "He looked away." ]
              Expect.equal (PlayersView.asKnown world guess rower).Description rower.Visual "typed, not told"
          }

          test "whom the player gave to the arc is who the player says" {
              let given: GivenPerson =
                  { Name = rower.Name
                    Pronouns = None
                    Role = rower.Concept
                    Look = None
                    Talk = None
                    Sheet = None }

              let known = PlayersView.asKnown { world with Given = [ given ] } pages rower
              Expect.equal known.Concept rower.Concept "their own words"

              let mule =
                  { rower with
                      Concept = "a mule that joined the party" }

              Expect.equal (PlayersView.asKnown world pages mule).Concept mule.Concept "and code's words for an animal"
          }

          test "what the table was told is known, and not the secret that it was added to" {
              let told = $"{rower.Description} Wears a silver ring."

              let aside: Aside =
                  { Question = "What does he wear?"
                    Answer = "A silver ring."
                    Requested = []
                    Rejected = []
                    Events = [ DescriptionUpdated(EntityRef.Character rower.Id, told) ] }

              let asked =
                  { ArcTests.blank with
                      Number = 3
                      Asides = Some [ aside ] }

              let ringed = { rower with Description = told }

              Expect.equal
                  (PlayersView.asKnown world (pages @ [ asked ]) ringed).Description
                  "Wears a silver ring."
                  "the answer's words alone"
          }

          test "the reasons that code writes are read as they stand" {
              let fireball = Spells.tryFind "fireball" |> Option.get

              let magic =
                  let act =
                      { Actor = mira.Id
                        Intent = "Mira flies"
                        Kind = NoRoll "" }

                  let no = Some(Map.ofList [ "NO", 0.99; "YES", 0.01 ])

                  match (Mundane.settle mira.Name act [ no; no ]).Kind with
                  | Impossible reason -> reason
                  | kind -> failtestf "not refused: %A" kind

              for reason in
                  [ magic
                    NotHere.reason rower
                    Spellcasting.unknownReason mira fireball |> Option.get
                    "Mira has no light"
                    "Wren cannot cast Fireball yet (a level 3 spell)"
                    "Wren does not know Shield"
                    "there is no goblin chief here to attack"
                    "Mira cannot jump 60 feet across; no roll stretches a jump that far"
                    "nobody can rest with The Quiet Rower here, ready to attack: no rest is taken and only minutes pass"
                    "Bram stays, so the party does not leave" ] do
                  Expect.equal (Refusals.forPlayers names reason) reason "code's own"

              Expect.equal
                  (Refusals.forPlayers names (AttackChoice.nobodyReason "Mira (angry) hurls a stone at a gull."))
                  "no attack is made: nobody here is its target"
                  "without the Interpreter's words for the act"
          }

          test "an act that the rules refuse is told without the Interpreter's words for it, whoever refuses" {
              let reason = Cues.nobodyMeant "Mira (who may be a spy) strikes"
              let told = Refusals.told world "" [] [ Refused(mira.Id, reason) ]
              Expect.equal told [ Refused(mira.Id, "nobody here is its target") ] "no words in brackets"

              let cast =
                  CastChoice.onNobody
                      (Spells.tryFind "fireball" |> Option.get)
                      { Actor = mira.Id
                        Intent = "Mira casts it"
                        Kind = NoRoll "" }

              match cast.Kind with
              | Impossible reason -> Expect.equal (Refusals.forPlayers names reason) reason "code's own"
              | kind -> failtestf "not refused: %A" kind
          }

          test "the model's reasoning is one plain sentence of code's" {
              for thought in
                  [ "Mira is not a spellcaster in this context; she is a Rogue, but the player's description 'keeps a flame ready' implies a prepared action, and the rules forbid assuming magic."
                    "Mira has no spell slots, and the world rules forbid it."
                    "The party has no idea the Warden did it"
                    "Mira has no idea that the Warden is the murderer of the ferryman"
                    "The player is attempting to manifest an item."
                    "Mira does not know a spell that targets the ground/area" ] do
                  Expect.equal (Refusals.forPlayers names thought) Refusals.unclear "not the thought"
          } ]
