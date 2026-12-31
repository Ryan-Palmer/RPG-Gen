/// Questions to the DM that code answers from the party's sheets (#120): no model call, the party's sheets only.
module RPGGen.Core.Tests.AskTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture
open FsCheck
open FsCheck.FSharp

let private mira = CharacterId "mira"

let private ask question = Ask.answer world (Some mira) question

let private answered question =
    match ask question with
    | Some text -> text
    | None -> failtestf "%s: code should answer" question

/// Wren the wizard and Bram, from Setup like any story.
let private casters =
    let wren: Setup.PcSpec =
        { Name = "Wren"
          Pronouns = None
          Concept = "wizard"
          Visual = "wizard"
          Description = "wizard"
          Class = "wizard"
          Abilities =
            { Str = 8
              Dex = 14
              Con = 13
              Int = 15
              Wis = 12
              Cha = 10 }
          Skills = [ Arcana; History ]
          Expertise = []
          Gear = []
          GoldGp = 5 }

    let events = Expect.wantOk (Setup.opening { opening with Party = [ wren; bram ] }) "a valid party"
    Evolve.fold Evolve.empty events

[<Tests>]
let tests =
    testList
        "ask the DM (#120)"
        [ test "hit points for the whole party" {
              let text = answered "how many HP do we have?"
              let mira = mira' world
              Expect.stringContains text $"Mira has {mira.Hp.Current} of {mira.Hp.Max} hit points" "Mira"
              Expect.stringContains text "Bram has" "Bram"
          }

          test "I means the speaker" {
              let text = answered "how much health have I got left?"
              Expect.stringContains text "Mira" "the speaker"
              Expect.isFalse (text.Contains "Bram") "not the others"
          }

          test "a named party member" {
              let text = answered "what are Bram's hit dice?"
              Expect.stringStarts text "Bram has" "Bram's"
              Expect.stringContains text "d10" "a fighter's hit die"
          }

          test "which spells are at work, who holds them and for how long (evening4)" {
              let wren, bram = CharacterId "wren", CharacterId "bram"
              let now = World.minutes casters.Clock

              let under spell who minutes =
                  FeatureStarted(who, ClassFeatures.lasting casters (Spelled(spell, wren)) minutes)

              let holding =
                  Evolve.fold
                      casters
                      [ under "mage-armor" wren 480
                        under "haste" bram 10
                        ConcentrationStarted(
                            wren,
                            { Spell = "haste"
                              Until = Some(GameTime(now + 10))
                              EndsAfterRound = None
                              Holds = [] }
                        )
                        TimeAdvanced 3 ]

              let armour = "Wren's Mage Armor is on Wren for about 8 more hours."
              let haste = "Wren's Haste is on Bram for 7 more minutes, while Wren keeps it in mind."
              let asked question = Ask.answer holding (Some bram) question

              Expect.equal
                  (Ask.spellsOn holding |> List.map _.Line |> List.sort)
                  (List.sort [ armour; haste ])
                  "both, and one line for what the mind holds"

              for question in
                  [ "Which spells are lasting on us now?"
                    "what spells are still active?"
                    "who is holding the spells?" ] do
                  let text = asked question |> Option.defaultValue ""
                  Expect.stringContains text haste question
                  Expect.stringContains text armour question

              Expect.equal (asked "Is Haste still on Bram?") (Some haste) "one spell"
              Expect.equal (asked "is bless still on?") (Some "Bless is not at work now.") "one that is not"

              for question in
                  [ "What is Hold Person?"
                    "What does Hold Person do?"
                    "What level is Hold Person?"
                    "How does the Bless spell work?" ] do
                  let text = asked question |> Option.defaultValue ""
                  Expect.isFalse (text.Contains "at work now") $"{question} asks for its rules"

              for question in
                  [ "is the light still on?"
                    "what spell is on the door?"
                    "is the old man still holding the spell?" ] do
                  Expect.isNone (asked question) question

              let mine = Ask.answer holding (Some wren) "which spells can I cast?" |> Option.defaultValue ""
              Expect.stringContains mine "cantrips" "what they could cast is another question"

              let fight =
                  { holding with
                      Combat =
                          Some
                              { Round = 3
                                Order = []
                                Timers = []
                                StartedOnPage = 1
                                Fled = None
                                Edges = None } }

              let inFight =
                  Evolve.fold
                      fight
                      [ FeatureEnded(bram, Spelled("haste", wren), "over")
                        ConcentrationEnded(wren, "haste", "over")
                        FeatureStarted(bram, ClassFeatures.lasting fight (Spelled("bless", wren)) 1) ]

              Expect.contains
                  (Ask.spellsOn inFight |> List.map _.Line)
                  "Wren's Bless is on Bram for 1 more minute."
                  "in a fight a minute is ten rounds"
          }

          test "conditions, and none" {
              let poisoned = Evolve.fold world [ ConditionAdded(mira, Poisoned, None) ]
              let text = Ask.answer poisoned (Some mira) "am I still poisoned?"
              Expect.equal text (Some "Mira is poisoned.") "poisoned"

              Expect.equal
                  (Ask.answer world (Some mira) "any conditions on Bram?")
                  (Some "Bram has no conditions.")
                  "none"
          }

          test "Wild Shape has no rules here, so no uses are told, as on the Party page" {
              let druid =
                  { world.Characters[mira] with
                      Class = Some "druid"
                      Level = 2
                      Resources =
                          Map
                              [ "wild-shape",
                                { Current = 2
                                  Max = 2
                                  Recharge = OneOnShortRest } ] }

              Expect.equal
                  (Ask.answer
                      ({ world with
                          Characters = world.Characters.Add(mira, druid) })
                      (Some mira)
                      "how many uses of wild shape are left?")
                  (Some "This game has no rules for Wild Shape, so Mira has no use of it to spend.")
                  "no count"
          }

          test "spell slots on a level-1 caster, from Setup" {
              let text = Expect.wantSome (Ask.answer casters None "how many spell slots are left?") "answered"
              Expect.equal text "Wren has 2 of 2 1st-level slots left." "only the caster answers"
              let bram = Expect.wantSome (Ask.answer casters None "slots for Bram?") "answered"
              Expect.equal bram "Bram casts no spells." "a fighter has none"
          }

          test "the spells a caster has" {
              let text = Expect.wantSome (Ask.answer casters None "which spells do we know?") "answered"
              Expect.stringStarts text "Wren has cantrips:" "the wizard's list"
          }

          test "what an SRD spell does" {
              let text = Expect.wantSome (Ask.answer casters None "what does Fire Bolt do?") "answered"
              Expect.stringContains text "Fire Bolt is an evocation cantrip" "level and school"
              Expect.stringContains text "1d10 fire damage" "its damage"
              Expect.stringContains text "range 120 feet" "its range"
              Expect.stringContains text "more at character levels 5, 11 and 17" "a cantrip grows (#360)"
          }

          test "a word that is also a spell name stays with the DM unless it asks about a spell" {
              Expect.isNone (ask "is there any light in the cave?") "not a spell question"
          }

          test "a question about the world is the DM's, not the sheet's or the spell list's (#145)" {
              for question in
                  [ "what does the message say?"
                    "is there any light in the castle?"
                    "what does Bram's shield look like?"
                    "is the well water poisoned?"
                    "is there a slot in the door?"
                    "what does the light in the tower do?"
                    "tell me about the light in the tower"
                    "are there spells in the book on the table?"
                    "how many hit points does the door have?" ] do
                  Expect.isNone (Ask.answer casters (Some(CharacterId "wren")) question) question
          }

          test "a question that only speaks of the party beside a sheet's word is the DM's" {
              for question in
                  [ "Is our food poisoned?"
                    "Is my drink poisoned?"
                    "What condition is our boat in?"
                    "Can we get the guard poisoned?"
                    "Is the guard frightened of us?"
                    "Would we be exhausted if we walked all night?"
                    "Is there a slot in the wall for our coin?"
                    "Do the runes on our door look like spells?"
                    "When do we get our spells back?"
                    "How many hit points does a healing potion give us?"
                    "Will the health of the old man fail before we reach him?" ] do
                  Expect.isNone (Ask.answer casters (Some(CharacterId "wren")) question) question

              for question in
                  [ "What condition is Bram in?"
                    "What’s my health right now?"
                    "What are Wren's conditions?"
                    "Are any of us still frightened?"
                    "What healing spells do we have?"
                    "Tell me how many hit points we have left, please." ] do
                  Expect.isSome (Ask.answer casters (Some(CharacterId "wren")) question) question
          }

          test "the DM is not sent spells and slots, so code answers what is plainly asked of them" {
              for question in
                  [ "How many 1st level slots do I have?"
                    "How many slots have I used?"
                    "Do I have any spells that would hurt it?"
                    "Which of my spells would hurt it?"
                    "What spells do I have for a fight?"
                    "Read me my spells"
                    "How bad is my exhaustion?"
                    "How's my health?" ] do
                  Expect.isSome (Ask.answer casters (Some(CharacterId "wren")) question) question
          }

          test "a pronoun of the hero whom the question names is that hero's" {
              let withPronouns pronouns =
                  { casters with
                      Characters =
                          casters.Characters
                          |> Map.map (fun id one ->
                              if id = CharacterId "wren" then { one with Pronouns = Some pronouns } else one) }

              let asked =
                  "Hey DM, Wren cast Burning Hands and you had them swing a book. Do they still have both their spell slots?"

              let text = Ask.answer (withPronouns Pronouns.They) None asked
              Expect.equal text (Some "Wren has 2 of 2 1st-level slots left.") "Wren is they"
              Expect.isNone (Ask.answer (withPronouns Pronouns.She) None asked) "they are not Wren"

              // A he, a she and a they named together leave no pronoun for anybody else.
              let three =
                  { casters with
                      Party = casters.Party @ [ CharacterId "nim" ]
                      Characters =
                          casters.Characters
                          |> Map.map (fun id one ->
                              { one with
                                  Pronouns = Some(if id = CharacterId "wren" then Pronouns.They else Pronouns.He) })
                          |> Map.add
                              (CharacterId "nim")
                              { casters.Characters[CharacterId "bram"] with
                                  Id = CharacterId "nim"
                                  Name = "Nim"
                                  Pronouns = Some Pronouns.She } }

              let text = Ask.answer three None "How many hit points do Bram, Nim and Wren have?"
              Expect.stringContains (Option.defaultValue "nothing" text) "Nim has" "all three are named"
          }

          test "a question about somebody else is never answered from the heroes' sheets" {
              let raging =
                  { casters with
                      Characters =
                          casters.Characters
                          |> Map.change
                              (CharacterId "bram")
                              (Option.map (fun bram ->
                                  { bram with
                                      Resources =
                                          bram.Resources.Add(
                                              "rage",
                                              { Current = 2
                                                Max = 2
                                                Recharge = OnLongRest }
                                          ) })) }

              let asked question = Ask.answer raging (Some(CharacterId "wren")) question

              for question in
                  [ "Are they frightened of us?"
                    "Is she frightened of us?"
                    "Who poisoned us?"
                    "Is it poisoned for us?"
                    "Who poisoned Bram?"
                    "Have we poisoned anyone?"
                    "Are there any spells on us?"
                    "Do they know our spells?"
                    "What spells did he use on us?"
                    "How many hit dice does the old wizard have?"
                    "Does the wizard have any spell slots left?"
                    "Is he casting a sleep spell on us?"
                    "What put the king in such a rage?"
                    "Does the storm still rage outside?"
                    "Will the party get a second wind?" ] do
                  Expect.isNone (asked question) question

              for question in
                  [ "How many uses of rage are left?"
                    "Can Bram rage?"
                    "Do we have a second wind?"
                    "What does second wind do?"
                    "Is second wind ready?"
                    "Is second wind back yet?"
                    "Second wind?"
                    "Is the second wind used up?"
                    "When does second wind come back?"
                    "What are the names of my spells?"
                    "How exhausted am I after the march?"
                    "Does Bram have second wind left?" ] do
                  Expect.isSome (asked question) question
          }

          test "a power's plural finds its uses" {
              let raging =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.change
                              (CharacterId "bram")
                              (Option.map (fun bram ->
                                  { bram with
                                      Resources =
                                          bram.Resources.Add(
                                              "rage",
                                              { Current = 1
                                                Max = 2
                                                Recharge = OnLongRest }
                                          ) })) }

              for question in [ "How many rages has Bram left?"; "How many rages are left?"; "Can Bram rage?" ] do
                  Expect.stringContains
                      (Expect.wantSome (Ask.answer raging (Some mira) question) question)
                      "Bram has 1 of 2 uses of rage left"
                      question

              for question in [ "How many second winds has Bram left?"; "Has Bram any second winds?" ] do
                  Expect.isSome (Ask.answer world (Some mira) question) question

              Expect.isNone (Ask.answer raging (Some mira) "Why is it that the storm rages so?") "a storm's"
          }

          test "\"I\" is whoever has it, when the first hero who can act has none" {
              let bram = Some(CharacterId "bram")

              for question in [ "How many spell slots do I have left?"; "How many slots do I have?" ] do
                  Expect.equal
                      (Ask.answer casters bram question)
                      (Some "Wren has 2 of 2 1st-level slots left.")
                      question

              Expect.stringStarts
                  (Expect.wantSome (Ask.answer casters bram "What spells do I have?") "answered")
                  "Wren has cantrips:"
                  "spells too"

              Expect.stringStarts
                  (Expect.wantSome (Ask.answer world (Some mira) "Do I have second wind left?") "answered")
                  "Bram has"
                  "and the uses of a power"

              Expect.equal
                  (Ask.answer casters bram "How many slots does Bram have?")
                  (Some "Bram casts no spells.")
                  "a hero who is named answers for themself"

              Expect.equal
                  (Ask.answer world (Some mira) "How many spell slots do I have left?")
                  (Some "Mira casts no spells.")
                  "nobody has any"

              Expect.equal
                  (Ask.answer casters bram "How many hit points do I have?" |> Option.map _.StartsWith("Bram has"))
                  (Some true)
                  "what everybody has is still the speaker's"
          }

          test "a name with an apostrophe, a dead hero and an exhausted one" {
              let change update =
                  { world with
                      Characters = world.Characters |> Map.change (CharacterId "bram") (Option.map update) }

              Expect.isSome
                  (Ask.answer
                      (change (fun bram -> { bram with Name = "K'lar" }))
                      (Some mira)
                      "How many HP does K'lar have?")
                  "an apostrophe"

              Expect.equal
                  (Ask.answer (change (fun bram -> { bram with Life = Dead })) (Some mira) "Is Bram unconscious?")
                  (Some "Bram is dead.")
                  "dead"

              Expect.equal
                  (Ask.answer (change (fun bram -> { bram with Exhaustion = 2 })) (Some mira) "Is Bram exhausted?")
                  (Some "Bram is at exhaustion level 2.")
                  "exhausted"
          }

          test "what a class feature does, and who has it: code answers, since the DM is not sent them" {
              let askAt level question =
                  let raised =
                      { casters with
                          Characters =
                              casters.Characters
                              |> Map.map (fun _ hero ->
                                  { hero with
                                      Level = level
                                      Resources = ClassFeatures.pools hero.Class.Value level hero.Abilities }) }

                  Ask.answer raised (Some(CharacterId "bram")) question

              let says level question (part: string) =
                  Expect.stringContains (askAt level question |> Option.defaultValue "(the DM)") part question

              says 2 "What does Second Wind do?" "Bram has Second Wind (2 of 2 left). Regains 1d10 hit points"
              says 2 "how does my Action Surge work?" "type /surge"
              says 5 "What is Extra Attack?" "Bram has Extra Attack. In a fight, two blows"
              says 1 "What does Extra Attack do?" "Bram gets Extra Attack at level 5."
              says 5 "Do I have Extra Attack?" "Bram has Extra Attack."
              says 2 "What does Flurry of Blows do?" "Nobody in the party has Flurry of Blows."
              says 5 "what is Unarmoured Defence?" "Nobody in the party has Unarmored Defense."
              says 3 "Can I use Weapon Mastery?" "This game has no rules for Weapon Mastery"
              says 3 "Do I have a Fighting Style?" "This game has no rules for Fighting Style"
              says 2 "How many uses of Second Wind do I have left?" "Bram has 2 of 2 uses"

              Expect.equal
                  (askAt 2 "What powers do I have?")
                  (Some "Bram has Second Wind (2 of 2 left), Action Surge (1 of 1 left) and Tactical Mind.")
                  "all of them, the speaker's"

              says 5 "Does Wren have Extra Attack?" "Wren does not have Extra Attack. Bram has Extra Attack."

              let paladin =
                  { casters with
                      Characters =
                          casters.Characters
                          |> Map.map (fun _ hero ->
                              { hero with
                                  Class = Some "paladin"
                                  Level = 3 }) }

              Expect.equal
                  (Ask.answer paladin None "What does Turn Undead do?")
                  (Some "Nobody in the party has Turn Undead.")
                  "a cleric's option of what a paladin has too"

              let beast =
                  { casters with
                      Characters =
                          casters.Characters
                          |> Map.change
                              (CharacterId "bram")
                              (Option.map (fun hero ->
                                  { hero with
                                      Class = None
                                      Spells = None })) }

              Expect.isNone (Ask.answer beast None "What abilities does Bram have?") "one of no class"

              says 1 "What are Wren's special abilities?" "Wren has Arcane Recovery (1 of 1 left). Wren has cantrips: "
          }

          test "a power's name in a question of the story stays with the DM" {
              for question in
                  [ "what put the king in such a rage?"
                    "what is the rage in his eyes about?"
                    "what is the rage?"
                    "who is the scholar?"
                    "what is the scholar?"
                    "what powers does the amulet have?"
                    "who was the scholar in the tower?"
                    "what does the scholar want?"
                    "do we have a wild companion?"
                    "do we know the Divine Order?"
                    "can we get a faithful steed?"
                    "how do I use my powers?"
                    "what healing powers do we have?"
                    "do we have a scholar with us who reads this?"
                    "what are the king's powers?" ] do
                  Expect.isNone (Ask.answer casters (Some(CharacterId "bram")) question) question
          }

          test "questions about the party or the speaker still answer from the sheet (#145)" {
              let wren = Some(CharacterId "wren")
              let askCasters question = Ask.answer casters wren question

              Expect.equal
                  (askCasters "how many spell slots does Wren have?")
                  (Some "Wren has 2 of 2 1st-level slots left.")
                  "a named caster"

              Expect.equal (askCasters "how many slots do I have?") (Some "Wren has 2 of 2 1st-level slots left.") "I"
              Expect.isSome (askCasters "how many spell slots are left?") "slots, with no one named"
              Expect.isSome (askCasters "are we poisoned?") "we"
              Expect.isSome (askCasters "is anyone poisoned?") "anyone"
              Expect.isSome (askCasters "what are our hit points?") "our"
              Expect.isSome (askCasters "is Bram poisoned?") "a named member"
              Expect.isSome (askCasters "which spells do we know?") "spells, with we"
              Expect.isSome (askCasters "how many hit dice are left?") "hit dice"
          }

          test "a spell is described only when the question asks about the spell (#145)" {
              let askCasters question = Ask.answer casters None question

              for question in
                  [ "what does Fire Bolt do?"
                    "how does Fire Bolt do its damage?"
                    "what does the Fire Bolt spell do?"
                    "what is fire bolt?"
                    "tell me about Fire Bolt"
                    "can I cast Fire Bolt?"
                    "how do we cast Fire Bolt?"
                    "which spell is Fire Bolt?" ] do
                  Expect.stringContains (Expect.wantSome (askCasters question) question) "Fire Bolt is" question

              Expect.isNone (askCasters "is there any light in the castle?") "\"castle\" is not \"cast\""
              Expect.isNone (askCasters "does the castle hold fire bolt arrows?") "nor is it a spell question"
          }

          test "a spell that lands with a weapon's hit says so, with its dice (#405)" {
              let text = Expect.wantSome (ask "what does divine smite do?") "answered"

              Expect.stringContains
                  text
                  "It lands with a hit with a melee weapon or an unarmed strike: 2d8 radiant damage more (1d8 more to the undead and fiends). A miss spends no slot."
                  "its sentence"

              let strike = Expect.wantSome (ask "what does ensnaring strike do?") "answered"

              Expect.stringContains
                  strike
                  "a Strength saving throw: on a failure, it is restrained, in a fight until the end of its next turn. A miss spends no slot."
                  "its save"
          }

          test "Revivify cannot be cast, and the answer says so (#409)" {
              let text = Expect.wantSome (ask "what does revivify do?") "answered"

              Expect.stringContains
                  text
                  "It cannot be cast in this game: nothing brings back the dead. Trying spends no slot."
                  "as the cast is refused"

              Expect.isFalse (text.Contains "The story tells") "the story does not tell it"
          }

          test "a narrated spell has its own sentence, never a broken one (#146)" {
              let text = Expect.wantSome (ask "what does light do?") "answered"
              Expect.stringContains text "Makes a thing shine like a torch." "its sentence"
              Expect.isFalse (text.Contains "It is the story") "not the old broken sentence"

              for spell in Spells.spells do
                  let described = Expect.wantSome (ask $"what does {spell.Name} do?") spell.Name
                  Expect.isFalse (described.Contains "It is the story") $"{spell.Name}: a whole sentence"
          }

          test "with nobody to ask about, code has no answer and the DM is asked (#146)" {
              for question in
                  [ "how many slots do I have?"
                    "what are my hit points?"
                    "which spells do I know?"
                    "am I poisoned?"
                    "how many hit dice do I have?" ] do
                  Expect.isNone (Ask.answer casters None question) question

              Expect.isSome (Ask.answer casters None "how many slots does Wren have?") "a named member needs no speaker"
              Expect.isSome (Ask.answer casters None "what does Fire Bolt do?") "a spell needs none either"

              Expect.stringContains
                  (Ask.answer casters None "what does Speak with Animals do?" |> Option.defaultValue "")
                  "no slot"
                  "a ritual's price"
          }

          test "anyone outside the party is the DM's, never read by code" {
              Expect.isNone (ask "how many hit points has the wolf got?") "the wolf's sheet is not read"
              Expect.isNone (ask "is Old Tam poisoned?") "nor Old Tam's"
          }

          test "a creature is named by any word of its name that names it, never by a title or article (review)" {
              let renamed =
                  world.Characters
                  |> Map.change (CharacterId "wolf") (Option.map (fun wolf -> { wolf with Name = "Grey Wolf" }))
                  |> Map.change (CharacterId "old-tam") (Option.map (fun tam -> { tam with Name = "The Ferryman" }))

              let asked question = Ask.answer { world with Characters = renamed } (Some mira) question
              Expect.isNone (asked "is the wolf poisoned?") "the wolf's question is the DM's"
              Expect.isNone (asked "does the ferryman have hit points left?") "and the ferryman's"
              Expect.isSome (asked "what are our hit points?") "\"the\" names nobody: the party's sheets answer"
          }

          test "\"what is\" asks about a spell only right before its name (review)" {
              Expect.isNone (ask "what is the light in the tower?") "the DM's"
              Expect.isSome (ask "what is fire bolt?") "a spell question"
          }

          test "a question code does not cover goes to the DM" {
              Expect.isNone (ask "how far is the cave?") "the DM's"
              Expect.isNone (ask "is he lying?") "a check, the DM's to offer"
              Expect.isNone (ask "   ") "nothing asked"
          }

          test "every check offer is a command that parses" {
              let skills =
                  [ Acrobatics
                    AnimalHandling
                    Arcana
                    Athletics
                    Deception
                    History
                    Insight
                    Intimidation
                    Investigation
                    Medicine
                    Nature
                    Perception
                    Performance
                    Persuasion
                    Religion
                    SleightOfHand
                    Stealth
                    Survival ]

              for skill in skills do
                  let offer = Ask.checkOffer world "is he lying?" skill

                  match Commands.parse world mira offer with
                  | Ok [ action ] ->
                      match action.Kind with
                      | Check(_, SkillCheck checkedSkill, _, _, _) -> Expect.equal checkedSkill skill offer
                      | other -> failtestf "%s: %A" offer other
                  | other -> failtestf "%s: %A" offer other

              let offer question = Ask.checkOffer world question Perception
              Expect.equal (offer "can Bram spot any tracks?") "/check perception for Bram" "the one it names"
              Expect.equal (offer "can Mira or Bram spot any tracks?") "/check perception" "two: whoever acts"
          }

          test "/ask is not a story command: a turn would refuse it" {
              match Commands.ofInput world "/ask how far is the tower?" with
              | Some(Error reason) -> Expect.stringContains reason "no /ask command" "refused"
              | other -> failtestf "%A" other
          } ]

// ---------- Facts told at the table, stored as asides (#120) ----------


let private pick (values: 'a list) = Gen.elements values

/// Facts a table answer may tell, against the world `current`: keys new, existing or invalid; lore; descriptions of
/// anyone or anything, seen or not, and of places (always refused).
let private genFact (current: World) =
    let entities =
        [ yield! current.Characters.Keys |> Seq.map Character
          yield! current.Items.Keys |> Seq.map Item
          yield! current.Locations.Keys |> Seq.map Location
          Character(CharacterId "ghost") ]

    let keys = [ "tower-distance"; "ford-depth"; "Bad Key!!"; yield! current.Facts.Keys ]

    Gen.oneof
        [ Gen.map2 (fun key value -> Ask.Fact(key, value)) (pick keys) (pick [ "near"; "far"; "" ])
          pick [ "the old kings sleep"; "" ] |> Gen.map Ask.Lore
          Gen.map2 (fun target text -> Ask.Describe(target, text)) (pick entities) (pick [ "muddy"; "" ]) ]

let private genFacts (current: World) =
    gen {
        let! count = Gen.choose (0, 3)
        return! Gen.listOfLength count (genFact current)
    }

let private blank: Page =
    { Number = 0
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

/// The fixture's pages (setup, then a page of random ops), with asides settled one after another on the last page.
let private genStory =
    gen {
        let! ops, seed = PropertyTests.genOps
        let after, events, _ = PropertyTests.run (ops, seed)

        let pages =
            [ { blank with Events = setupEvents }
              { blank with
                  Number = 1
                  Events = events } ]

        let! askings = Gen.choose (0, 4)

        let ask (sofar: Gen<World * Aside list>) _ =
            gen {
                let! current, asides = sofar
                let! facts = genFacts current
                let aside = Ask.settle current "a question" "an answer" facts
                return Evolve.fold current aside.Events, asides @ [ aside ]
            }

        let! _, asides = [ 1..askings ] |> List.fold ask (Gen.constant (after, []))
        return pages, asides
    }

type private StoryArb =
    static member Story() = Arb.fromGen genStory

let private storyConfig =
    { FsCheckConfig.defaultConfig with
        arbitrary = [ typeof<StoryArb> ]
        maxTest = 300 }

[<Tests>]
let asideTests =
    testList
        "table asides (#120)"
        [ test "the generator makes both kept and refused asides" {
              let asides = sampled 200 genStory |> Array.toList |> List.collect snd
              let kept = asides |> List.filter (fun aside -> not aside.Events.IsEmpty) |> List.length
              let refused = asides |> List.filter (fun aside -> aside.Answer = Ask.cannotTell) |> List.length
              Expect.isGreaterThan kept 20 $"kept {kept}"
              Expect.isGreaterThan refused 20 $"refused {refused}"
          }

          test "a told fact is set; a fact the world already holds is refused and nothing is invented" {
              let told = Ask.settle world "how far?" "Half a day." [ Ask.Fact("tower-distance", "half a day") ]
              Expect.equal told.Events [ FactSet("tower-distance", "half a day") ] "set"
              Expect.equal told.Answer "Half a day." "the answer kept"

              let known = Evolve.fold world told.Events
              let again = Ask.settle known "how far?" "A day." [ Ask.Fact("Tower Distance", "a day") ]
              Expect.equal again.Answer Ask.cannotTell "refused"
              Expect.isEmpty again.Events "nothing set"

              Expect.isFalse
                  (again.Rejected
                   |> List.exists (fun rejection -> rejection.Errors |> List.exists _.Contains("half a day")))
                  "the known value is not told"
          }

          test "a fact told again as it stands is dropped, not refused: nothing to add" {
              let told = Ask.settle world "how far?" "Half a day." [ Ask.Fact("tower-distance", "half a day") ]
              let known = Evolve.fold world told.Events

              let again =
                  Ask.settle known "how far?" "Half a day, as I said." [ Ask.Fact("tower-distance", "half a day") ]

              Expect.equal again.Answer "Half a day, as I said." "answered"
              Expect.isEmpty again.Events "nothing new"
              Expect.isEmpty again.Rejected "nothing refused"
          }

          test "a sum that somebody pays the party is told and never stored; a price is" {
              let stored question facts =
                  let aside = Ask.settle world question "the answer" facts
                  Expect.equal aside.Answer "the answer" "never refused for it"
                  Expect.isEmpty aside.Rejected "nothing refused"
                  aside.Events.Length

              for question, fact in
                  [ "Do we have the job, and what does it pay?", Ask.Fact("Tam's fee", "50 gold pieces")
                    "what does the paint works job pay?", Ask.Fact("paint-works", "50 gold")
                    "what will he do for us?", Ask.Fact("old-tam-reward", "a handful of silver coins")
                    "is she honest?", Ask.Lore "The widow promised the party ten gold for the ring."
                    "how much will the clerk pay us?", Ask.Fact("clerk", "12 gp") ] do
                  Expect.equal
                      (stored question [ fact; Ask.Fact("the-day", "a market day") ])
                      1
                      $"%A{fact}: only the other"

              for question, fact in
                  [ "what does a bed cost?", Ask.Fact("tavern-price", "A meal and a bed cost 2 gold.")
                    "how much do we pay for a rope?", Ask.Fact("rope", "1 gold")
                    "what is the bow worth?", Ask.Fact("yew-longbow-value", "15 gold")
                    "can he heal us?", Ask.Fact("healer-fee", "Brother Anselm charges 5 gold for a wound.")
                    "what is the reward?", Ask.Fact("reward", "a silver ring")
                    "how far is it?", Ask.Fact("tower-distance", "half a day") ] do
                  Expect.equal (stored question [ fact ]) 1 $"%A{fact}: stored"
          }

          test "a description that is only its target's name is dropped, not refused (#124)" {
              let mira = CharacterId "mira"
              let name = world.Characters[mira].Name

              let aside =
                  Ask.settle
                      world
                      "is there a way up?"
                      "A narrow fissure, forty feet up."
                      [ Ask.Fact("cliff-height", "forty feet")
                        Ask.Describe(Character mira, name)
                        Ask.Describe(Character mira, $" {name.ToUpperInvariant()}. ") ]

              Expect.equal aside.Answer "A narrow fissure, forty feet up." "answered"
              Expect.equal aside.Events [ FactSet("cliff-height", "forty feet") ] "only the fact"
              Expect.isEmpty aside.Rejected "nothing refused"

              let real = Ask.settle world "q" "a" [ Ask.Describe(Character mira, $"{name} is soaked") ]
              Expect.equal real.Events.Length 1 "a real description is kept"
          }

          test "someone or something hidden here is not visible, so cannot be described" {
              let hidden =
                  Evolve.fold
                      world
                      [ TagSet(Character(CharacterId "old-tam"), "hidden")
                        TagSet(Character(CharacterId "wolf"), "hidden") ]

              let characters, _, _ = Ask.visible hidden
              Expect.isFalse (List.contains (CharacterId "old-tam") characters) "hidden Old Tam"
              Expect.contains characters (CharacterId "mira") "the party"
              let aside = Ask.settle hidden "q" "a" [ Ask.Describe(Character(CharacterId "old-tam"), "watching") ]
              Expect.equal aside.Answer Ask.cannotTell "refused"
          }

          test "all or nothing: one refused fact sets none" {
              let aside =
                  Ask.settle
                      world
                      "q"
                      "a"
                      [ Ask.Lore "the old kings sleep"; Ask.Describe(Character(CharacterId "ghost"), "pale") ]

              Expect.equal aside.Answer Ask.cannotTell "refused"
              Expect.isEmpty aside.Events "the lore is not kept either"
          }

          test "the same lore twice in one answer is told once, not refused (#394)" {
              let sleep = Ask.Lore "the old kings sleep"
              let aside = Ask.settle world "q" "a" [ sleep; sleep ]
              Expect.equal aside.Answer "a" "answered"
              Expect.equal aside.Events [ LoreAdded "the old kings sleep" ] "once"
          }

          test "a place keeps its description; a person the party sees may be described" {
              let place = Ask.settle world "q" "a" [ Ask.Describe(Location world.PartyLocation, "wet") ]
              Expect.equal place.Answer Ask.cannotTell "a place"

              let tam =
                  Ask.settle
                      world
                      "q"
                      "a"
                      [ Ask.Describe(Character(CharacterId "old-tam"), "his boat is patched with tar") ]

              match tam.Events with
              | [ DescriptionUpdated(Character(CharacterId "old-tam"), text) ] ->
                  let known = world.Characters[CharacterId "old-tam"].Description.TrimEnd()
                  Expect.stringStarts text known "Old Tam keeps what he was"
                  Expect.stringEnds text "his boat is patched with tar" "and the told detail is added"
              | other -> failtest $"Old Tam: {other}"
          }

          test "a told detail already in the description adds nothing" {
              let known = world.Characters[CharacterId "old-tam"].Description
              let aside = Ask.settle world "q" "a" [ Ask.Describe(Character(CharacterId "old-tam"), known) ]
              Expect.isEmpty aside.Requested "nothing to add"
              Expect.equal aside.Answer "a" "the answer stands"
          }

          test "a table answer never changes a quest's goal" {
              let quest = QuestId "the-bell"

              let questing =
                  Evolve.fold
                      world
                      [ QuestStarted
                            { Id = quest
                              Title = "The Bell"
                              Goal = "ring the bell at the tower"
                              Notes = []
                              Status = QuestStatus.Active } ]

              let aside = Ask.settle questing "q" "a" [ Ask.Describe(Quest quest, "find the lost bell") ]
              Expect.equal aside.Answer "a" "the answer is kept"
              Expect.isEmpty aside.Requested "only the detail is dropped"
              Expect.isEmpty aside.Events "the goal stays"

              let lit = Ask.Fact("tower light", "one lamp")

              let both = Ask.settle questing "q" "a" [ lit; Ask.Describe(Quest quest, "find the lost bell") ]

              Expect.equal both.Answer "a" "kept beside another detail"
              Expect.equal both.Events [ FactSet("tower-light", "one lamp") ] "the other detail is stored"

              let settled = Evolve.fold questing [ FactSet("tower-light", "no lamp") ]

              let against = Ask.settle settled "q" "a" [ lit; Ask.Describe(Quest quest, "find the lost bell") ]

              Expect.equal against.Answer Ask.cannotTell "what the world contradicts is still refused"
          }

          testPropertyWithConfig
              storyConfig
              "asides fold after their page's events, and a kept aside only sets facts"
              (fun (pages: Page list, asides: Aside list) ->
                  let withAsides =
                      pages
                      |> List.mapi (fun index page -> if index = 1 then { page with Asides = Some asides } else page)

                  let expected = Evolve.fold (Evolve.ofPages pages) (asides |> List.collect _.Events)
                  Expect.equal (Evolve.ofPages withAsides) expected "the fold"

                  for aside in asides do
                      if aside.Events.IsEmpty then
                          Expect.isTrue
                              (aside.Answer = Ask.cannotTell || aside.Requested.IsEmpty)
                              "refused, or nothing told"

                  match Invariants.check (Evolve.ofPages pages) (Evolve.ofPages withAsides) with
                  | [] -> ()
                  | broken -> failtestf "%A" broken)

          testPropertyWithConfig
              storyConfig
              "tearing out a page takes its asides with it"
              (fun (pages: Page list, asides: Aside list) ->
                  let next =
                      { blank with
                          Number = 2
                          Asides = Some asides }

                  let story = pages @ [ next ]
                  Expect.equal (Evolve.ofPages (List.take 2 story)) (Evolve.ofPages pages) "the page before, as it was")

          testPropertyWithConfig
              storyConfig
              "a page's world never depends on a later page's asides"
              (fun (pages: Page list, asides: Aside list) ->
                  let later =
                      pages
                      @ [ { blank with
                              Number = 2
                              Asides = Some asides } ]

                  Expect.equal (Evolve.ofPages (List.take 1 later)) (Evolve.ofPages (List.take 1 pages)) "page 0") ]
