/// The cast question (#333, docs/design/plain-casts.md) with a fake server: when it is asked, and what its answers do.
module RPGGen.Engine.Tests.CastQuestionTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private said (content: string) =
    let reply =
        Json.serialize
            {| id = "cast"
               ``object`` = "chat.completion"
               created = 0
               model = Llm.defaults.Model
               choices =
                [ {| index = 0
                     finish_reason = "stop"
                     message =
                      {| role = "assistant"
                         content = content |}
                     logprobs =
                      {| content =
                          [ {| token = content
                               logprob = 0.0
                               top_logprobs = [ {| token = content; logprob = 0.0 |} ] |} ] |} |} ] |}

    new StringContent(reply, System.Text.Encoding.UTF8, "application/json")

/// Replies in turn; one that is empty fails the call.
type private Server(replies: string list) =
    inherit HttpMessageHandler()
    let left = ConcurrentQueue<string>(replies)
    let bodies = ConcurrentQueue<string>()
    member _.Bodies = List.ofSeq bodies

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            bodies.Enqueue body

            let content =
                match left.TryDequeue() with
                | true, reply -> reply
                | _ -> failwith "more calls than replies"

            return new HttpResponseMessage(HttpStatusCode.OK, Content = said content)
        }

let private bram = CharacterId "bram"

/// Compass Bay with a Bram who knows Cure Wounds and Light.
let private world =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "opening: %A")
    |> Evolve.fold Evolve.empty
    |> fun world -> Evolve.fold world [ SpellsSet(bram, Set [ "cure-wounds"; "light"; "speak-with-animals" ]) ]

let private does intent : PlannedAction =
    { Actor = bram
      Intent = intent
      Kind = NoRoll "easy" }

let private yes (targets: string list) =
    Json.serialize
        {| Answer = "OnPeople"
           People = targets |}

let private says answer =
    Json.serialize
        {| Answer = answer
           People = [ "NOBODY" ] |}

let private no = says "OtherDeed"

let private askIn world input (actions: PlannedAction list) replies =
    task {
        let server = new Server(replies)
        let engine = Shared.create (new HttpClient(server)) Llm.defaults
        let! settled, calls = SideQuestions.askCasts engine world "" input actions actions CancellationToken.None
        let count agent = calls |> List.filter (fun call -> call.Agent = agent) |> List.length
        return settled |> List.map _.Kind, (count "caster", count "spellasked", count "spellmade"), server.Bodies
    }

let private ask = askIn world

let private cure = Cast(SpellId "cure-wounds", [ CharacterId "mira" ])
let private words = "Bram kneels and casts cure wounds on Mira."

[<Tests>]
let tests =
    testList
        "the cast question (#333)"
        [ testTask "both orders say it is a cast: the act becomes the cast" {
              let! (kinds: ActionKind list), counts, (bodies: string list) =
                  ask words [ does "Bram kneels by Mira" ] [ yes [ "mira" ]; yes [ "mira" ] ]

              Expect.equal kinds [ cure ] "the cast"
              Expect.equal counts (2, 1, 1) "two calls, asked once, one cast"
              Expect.notEqual bodies[0] bodies[1] "the second in the other order"
          }

          testTask "a cast that picks the prisoner of two guards goes to the free one" {
              let person id attitude =
                  { world.Characters[CharacterId "mira"] with
                      Id = CharacterId id
                      Name = "Guard"
                      Kind = NonPlayer
                      Attitude = attitude }

              let guards =
                  Evolve.fold
                      world
                      [ CharacterCreated(person "guard-one" Indifferent)
                        CharacterCreated(person "guard-two" Hostile)
                        BoundSet(CharacterId "guard-one", true)
                        SpellsSet(bram, Set [ "guiding-bolt" ]) ]

              let input = "Bram casts guiding bolt at the guard."
              let answer = Json.serialize { Actions = [ does "Bram prays at the guard" ] }
              let server = new Server([ yes [ "guard-one" ]; yes [ "guard-one" ]; "NO"; "NO"; "NO"; "NO" ])

              let engine =
                  { Shared.create (new HttpClient(server)) Llm.defaults with
                      Interpreter = DrawnInTests.agent "interpreter" answer }

              let! (result: Result<PlannedAction list * InterpreterTrace, string>), _, _ =
                  Interpret.interpret engine guards (Interpret.view guards []) input CancellationToken.None

              let actions, _ = Expect.wantOk result "read"

              Expect.equal
                  (actions |> List.map (fun action -> action.Kind))
                  [ Cast(SpellId "guiding-bolt", [ CharacterId "guard-two" ]) ]
                  "the free one"
          }

          testTask "of two acts that only magic could do, one is the hero's spell: one power a turn" {
              let knowing = Evolve.fold world [ SpellsSet(bram, Set [ "sacred-flame"; "light" ]) ]

              let magic intent =
                  { does intent with
                      Kind = Check("a wonder", SkillCheck Arcana, Hard, Normal, None) }

              let answer =
                  Json.serialize { Actions = [ magic "Bram makes his staff glow"; magic "Bram makes the rock glow" ] }

              // "NO": by no means but magic. Then the hero's own spells, on nobody.
              let handler =
                  { new HttpMessageHandler() with
                      member _.SendAsync(request, ct) =
                          task {
                              let! body =
                                  match request.Content with
                                  | null -> Task.FromResult ""
                                  | content -> content.ReadAsStringAsync ct

                              let content =
                                  if body.Contains "the spell Light" then
                                      """{"Power":"light","People":["NOBODY"]}"""
                                  else
                                      "NO"

                              return new HttpResponseMessage(HttpStatusCode.OK, Content = said content)
                          } }

              let engine =
                  { Shared.create (new HttpClient(handler)) Llm.defaults with
                      Interpreter = DrawnInTests.agent "interpreter" answer }

              let! (result: Result<PlannedAction list * InterpreterTrace, string>), _, _ =
                  Interpret.interpret
                      engine
                      knowing
                      (Interpret.view knowing [])
                      "Bram makes his staff glow, and the rock."
                      CancellationToken.None

              let kinds = Expect.wantOk result "read" |> fst |> List.map _.Kind
              Expect.equal (kinds |> List.map _.IsCast) [ true; false ] $"%A{kinds}"
          }

          testTask "a spell on the caster alone is cast, whoever the words speak to (#404)" {
              let talk = Cast(SpellId "speak-with-animals", [])

              for replies, expected in
                  [ [ says "OnAbsent"; yes [ "mira" ] ], talk; [ says "OnThing"; says "OnlyNamed" ], NoRoll "easy" ] do
                  let! (kinds: ActionKind list), _, (_: string list) =
                      ask "Bram casts speak with animals and asks the gulls." [ does "Bram asks the gulls" ] replies

                  Expect.equal kinds [ expected ] $"%A{replies}"
          }

          testTask "on somebody who is at another place: a cast that the rules refuse, and the slot is kept (#624)" {
              let elsewhere =
                  { world.Locations[world.PartyLocation] with
                      Id = LocationId "home"
                      Name = "Home" }

              let nan =
                  { world.Characters[CharacterId "mira"] with
                      Id = CharacterId "nan"
                      Name = "Nan"
                      Kind = NonPlayer
                      Location = elsewhere.Id }

              let apart = Evolve.fold world [ LocationCreated elsewhere; CharacterCreated nan ]
              let far = "Bram casts cure wounds on Nan."
              let atNan = Cast(SpellId "cure-wounds", [ nan.Id ])
              let ask input replies = askIn apart input [ does "Bram prays over Nan" ] replies

              let! (kinds: ActionKind list), counts, (_: string list) = ask far []
              Expect.equal (kinds, counts) ([ atNan ], (0, 0, 1)) "said outright: nothing is asked"

              // Told another way it is asked, and whoever is picked of those here is not the one meant.
              let heals = "Bram kneels by Nan and heals her with cure wounds."

              for replies in
                  [ [ says "OnAbsent"; says "OnAbsent" ]
                    [ says "OnAbsent"; yes [ "mira" ] ]
                    [ yes [ "mira" ]; says "OnAbsent" ]
                    [ says "OnThing"; says "OnAbsent" ] ] do
                  let! (kinds: ActionKind list), counts, (_: string list) = ask heals replies
                  Expect.equal (kinds, counts) ([ atNan ], (2, 1, 1)) $"%A{replies}"

              // Said to be on somebody here or on the caster, by both: it is, and Nan is only spoken of.
              for input, replies, target in
                  [ "Bram kneels and heals her with cure wounds, as Nan taught him.", yes [ "mira" ], "mira"
                    "Bram heals himself with cure wounds, as Nan taught him.", yes [ "bram" ], "bram" ] do
                  let! (kinds: ActionKind list), _, (_: string list) = ask input [ replies; replies ]
                  Expect.equal kinds [ Cast(SpellId "cure-wounds", [ CharacterId target ]) ] input

              let! (kinds: ActionKind list), counts, (_: string list) =
                  ask "Bram casts cure wounds on Nan and Mira." [ yes [ "mira" ]; yes [ "mira" ] ]

              Expect.equal (kinds, counts) ([ cure ], (2, 1, 1)) "one of two is here: asked, and cast on her"

              // A healer's check beside it goes too: won, it would be told as the healing.
              let check who =
                  { does who with
                      Kind = Check("to heal", SkillCheck Medicine, Medium, Normal, None) }

              let! (kinds: ActionKind list), _, (_: string list) =
                  askIn apart far [ check "Bram tends the wounds"; does "Bram prays over Nan" ] []

              Expect.equal kinds [ Impossible "Nan is not here"; atNan ] "the check beside it"

              let! (kinds: ActionKind list), _, (_: string list) =
                  askIn apart far [ check "Bram binds Mira's wounds"; does "Bram prays over Nan" ] []

              Expect.equal kinds [ (check "").Kind; atNan ] "a check on somebody here stays"

              // The same cast by one who has the spell and its slots.
              let bell =
                  Setup.opening Samples.drownedBell
                  |> Result.defaultWith (failwithf "opening: %A")
                  |> Evolve.fold Evolve.empty
                  |> fun world -> Evolve.fold world [ LocationCreated elsewhere; CharacterCreated nan ]

              let ysolde = CharacterId "ysolde"

              let outcome =
                  Mechanics.run
                      (Rng.fixedRolls [ 5 ])
                      bell
                      [ { does "Ysolde prays" with
                            Actor = ysolde
                            Kind = atNan } ]

              Expect.equal
                  (outcome.Played |> List.collect snd)
                  [ Refused(ysolde, "no Cure Wounds is cast: Nan is not here") ]
                  "the reason"

              Expect.equal
                  outcome.World.Characters[ysolde].Resources
                  bell.Characters[ysolde].Resources
                  "the slot is kept"

              for input, replies in
                  [ heals, [ says "OnAbsent"; no ]
                    "Bram casts cure wounds on Orrin.", [ says "OnAbsent" ]
                    "Bram casts light on Nan.", [ says "OnAbsent" ] ] do
                  let! (kinds: ActionKind list), _, (_: string list) = ask input replies
                  Expect.equal kinds [ NoRoll "easy" ] $"as it was: {input} %A{replies}"

              // An act whose own words are of somebody else, and one that is a blow at a foe who is here.
              let! (kinds: ActionKind list), _, (_: string list) =
                  askIn
                      apart
                      "Bram casts cure wounds on the ferryman, as Nan taught him."
                      [ does "Bram prays over the ferryman" ]
                      [ says "OnAbsent" ]

              Expect.equal kinds [ NoRoll "easy" ] "not the one the act is on"

              // The cast on somebody here is made, whatever a second act of the same hero is on.
              let! (kinds: ActionKind list), _, (_: string list) =
                  askIn
                      apart
                      "Bram casts cure wounds on Mira and then on Nan."
                      [ does "Bram kneels by Mira"; does "Bram prays over Nan" ]
                      [ yes [ "mira" ]; yes [ "mira" ]; says "OnAbsent"; says "OnAbsent" ]

              Expect.equal kinds [ cure; NoRoll "easy" ] "one act on somebody here, one on Nan"

              let blow =
                  { does "Bram strikes at the goblin and at Nan" with
                      Kind = Attack(CharacterId "goblin", None) }

              let bolt = Spells.tryFind "fire-bolt" |> Option.get

              Expect.isNone
                  (CastChoice.onAway apart "Bram strikes and casts fire bolt at Nan." bolt blow)
                  "a blow stays"
          }

          testTask "either order says no, they name different people, or a call fails: the act stays" {
              for replies in
                  [ [ yes [ "mira" ]; no ]
                    [ no ]
                    [ yes [ "mira" ]; yes [ "bram" ] ]
                    [ yes [ "mira" ]; says "OnThing" ]
                    [ yes [ "NOBODY" ] ]
                    [ says "OnAbsent" ]
                    [ says "OnlyNamed" ]
                    [ "" ]
                    [ yes [ "mira" ]; "" ] ] do
                  let! (kinds: ActionKind list), counts, (_: string list) = ask words [ does "Bram kneels" ] replies
                  Expect.equal kinds [ NoRoll "easy" ] $"as it was: %A{replies}"
                  Expect.equal counts (replies.Length, 1, 0) $"asked, nothing changed: %A{replies}"
          }

          testTask "a roll of any kind is asked about when no better act is the cast" {
              let wins =
                  { does "Bram wins her over" with
                      Kind = Check("sweet words", SkillCheck Deception, Hard, Normal, None) }

              let! (kinds: ActionKind list), _, (_: string list) =
                  ask words [ wins ] [ yes [ "mira" ]; yes [ "mira" ] ]

              Expect.equal kinds [ cure ] "the only act is the cast"

              let! (kinds: ActionKind list), counts, (_: string list) =
                  ask words [ wins; does "Bram kneels" ] [ yes [ "mira" ]; yes [ "mira" ] ]

              Expect.equal kinds [ wins.Kind; cure ] "the roll is a deed of its own"
              Expect.equal counts (2, 1, 1) "and is not asked about"
          }

          testTask "a curse written as a blow is laid, and the blow stays only when the words strike too" {
              let hexing = Evolve.fold world [ SpellsSet(bram, Set [ "hex" ]) ]

              let blow =
                  { does "Bram curses the goblin" with
                      Kind = Attack(CharacterId "mira", None) }

              let laid = Cast(SpellId "hex", [ CharacterId "mira" ])
              let both = [ yes [ "mira" ]; yes [ "mira" ] ]
              let no = AttackChoice.NoStrike

              for input, strikes, expected in
                  [ "Bram puts a Hex on Mira.", [ no; no ], [ laid ]
                    "Bram puts a Hex on Mira and stabs her.", [ AttackChoice.Strike ], [ laid; blow.Kind ] ] do
                  let! (kinds: ActionKind list), _, (_: string list) = askIn hexing input [ blow ] (both @ strikes)
                  Expect.equal kinds expected input
          }

          testTask "a curse on somebody who is not here takes no blow that the words strike" {
              let hexing = Evolve.fold world [ SpellsSet(bram, Set [ "hex" ]) ]

              let blow =
                  { does "Bram stabs Mira" with
                      Kind = Attack(CharacterId "mira", None) }

              let absent = [ says "OnAbsent"; says "OnAbsent" ]
              let input = "Bram puts a Hex on the shaman and stabs Mira."

              let! (kinds: ActionKind list), _, (_: string list) =
                  askIn hexing input [ blow ] (absent @ [ AttackChoice.Strike ])

              Expect.equal kinds [ blow.Kind ] "the blow"
              let no = AttackChoice.NoStrike
              let! (kinds: ActionKind list), _, (_: string list) = askIn hexing input [ blow ] (absent @ [ no; no ])
              Expect.isTrue (kinds |> List.forall _.IsImpossible) "the curse alone"
          }

          testTask "a thing or a place is a cast on nobody; of two acts, the one that says yes is the cast" {
              let! (kinds: ActionKind list), counts, (_: string list) =
                  ask
                      "Bram casts light on his shield."
                      [ does "Bram lights his shield"; does "Bram looks about" ]
                      [ says "OnThing"; says "OnThing"; no ]

              Expect.equal kinds [ Cast(SpellId "light", []); NoRoll "easy" ] "the first is the cast"
              Expect.equal counts (3, 2, 1) "both asked"

              let acts = [ does "Bram looks about"; does "Bram lights his shield" ]
              let twice = [ says "OnThing"; says "OnThing" ]
              let! (kinds: ActionKind list), counts, (_: string list) = ask "Bram casts light." acts (no :: twice)
              Expect.equal kinds [ NoRoll "easy"; Cast(SpellId "light", []) ] "the second is the cast"
              Expect.equal counts (3, 2, 1) "both asked"

              let! (kinds: ActionKind list), counts, (_: string list) = ask "Bram casts light." acts (twice @ twice)
              Expect.equal kinds [ NoRoll "easy"; NoRoll "easy" ] "two say yes: neither"
              Expect.equal counts (4, 2, 0) "both asked, nothing changed"
          }

          testTask "an act with its own roll is not asked about, so it cannot take the cast" {
              let listens =
                  { does "Bram listens at the door" with
                      Kind = Check("listening", SkillCheck Perception, Easy, Normal, None) }

              let! (kinds: ActionKind list), counts, (_: string list) =
                  ask
                      "After casting light, Bram listens at the door."
                      [ listens; does "Bram glows" ]
                      [ says "OnThing"; says "OnThing" ]

              Expect.equal kinds [ listens.Kind; Cast(SpellId "light", []) ] "the roll is kept"
              Expect.equal counts (2, 1, 1) "one act asked"
          }

          testTask "no spell of his in the words, or a cast already read: no call" {
              let! (kinds: ActionKind list), counts, (_: string list) =
                  ask "Bram casts bless on Mira." [ does "Bram prays" ] []

              Expect.equal (kinds, counts) ([ NoRoll "easy" ], (0, 0, 0)) "he does not know Bless"

              let read =
                  { does "Bram heals her" with
                      Kind = cure }

              let! (kinds: ActionKind list), counts, (_: string list) = ask words [ does "Bram kneels"; read ] []
              Expect.equal (kinds, counts) ([ NoRoll "easy"; cure ], (0, 0, 0)) "the Interpreter's own cast"
          }

          testTask
              "a refusal of the Interpreter's is asked about when the words say he casts it; code's own stands (#441)" {
              let refused reason =
                  { does "Bram casts cure wounds" with
                      Kind = Impossible reason }

              let! (kinds: ActionKind list), counts, (_: string list) =
                  ask words [ refused "he has used his action" ] [ yes [ "mira" ]; yes [ "mira" ] ]

              Expect.equal (kinds, counts) ([ cure ], (2, 1, 1)) "the cast"

              let! (kinds: ActionKind list), counts, (_: string list) =
                  ask words [ refused "she is not here" ] [ says "OnAbsent" ]

              Expect.equal (kinds, counts) ([ Impossible "she is not here" ], (1, 1, 0)) "somebody absent: it stands"

              let! (kinds: ActionKind list), counts, (_: string list) =
                  ask "Bram works his cure wounds on Mira." [ refused "no" ] []

              Expect.equal (kinds, counts) ([ Impossible "no" ], (0, 0, 0)) "not said outright"

              let server = new Server([])
              let engine = Shared.create (new HttpClient(server)) Llm.defaults
              let actions = [ refused "written by a check" ]
              let answer = [ does "Bram casts cure wounds" ]
              let! settled, calls = SideQuestions.askCasts engine world "" words answer actions CancellationToken.None
              Expect.equal settled actions "code's refusal"
              Expect.isEmpty calls "no call"
          }

          testTask
              "in a fight a plain cast read as an attack, a refusal or a guard is asked about, and so is a harmful spell named with any verb (#441)" {
              let ysolde = CharacterId "ysolde"
              let bandit = CharacterId "bandit"

              let play input kind replies =
                  task {
                      let server = new Server(replies)
                      let engine = Shared.create (new HttpClient(server)) Llm.defaults

                      let actions: PlannedAction list =
                          [ { Actor = ysolde
                              Intent = "Ysolde calls down holy fire"
                              Kind = kind } ]

                      let! settled, _ =
                          SideQuestions.askCasts
                              engine
                              CastSchemaTests.bellFight
                              ""
                              input
                              actions
                              actions
                              CancellationToken.None

                      return settled |> List.map _.Kind
                  }

              let said = "Ysolde casts sacred flame on the bandit."
              let flame = Cast(SpellId "sacred-flame", [ bandit ])
              let onBandit = [ yes [ "bandit" ]; yes [ "bandit" ] ]

              for kind in [ Attack(bandit, None); Impossible "a second action"; Dodge "she prays"; NoRoll "she prays" ] do
                  let! (kinds: ActionKind list) = play said kind onBandit
                  Expect.equal kinds [ flame ] $"%A{kind}"

              // Whatever the verb (the third evening: "shoots a Fire Bolt at the marauder's hat" was a dagger's blow).
              for told in
                  [ "Ysolde burns the bandit with sacred flame."
                    "Ysolde shoots a Sacred Flame at the bandit's hat. Fenn swings his staff at him." ] do
                  let! (kinds: ActionKind list) = play told (Attack(bandit, None)) onBandit
                  Expect.equal kinds [ flame ] told

              // Kept for later: the answer is no, and the blow stays.
              let! (kinds: ActionKind list) =
                  play "Ysolde keeps her sacred flame and hits the bandit." (Attack(bandit, None)) [ says "OnlyNamed" ]

              Expect.equal kinds [ Attack(bandit, None) ] "only named"

              // Not asked: another's spell, a guard and a refusal with looser words.
              for told, kind in
                  [ "Ysolde hits the bandit. Fenn asks for a sacred flame, and Fenn burns him with sacred flame.",
                    Attack(bandit, None)
                    "Ysolde has sacred flame ready for the bandit.", Dodge "she waits"
                    "Ysolde has sacred flame ready for the bandit.", Impossible "not yet" ] do
                  let! (kinds: ActionKind list) = play told kind []
                  Expect.equal kinds [ kind ] told
          }

          testTask "Sleep written as a check of any kind is the cast, and is never left a check (the second evening)" {
              let ysolde = CharacterId "ysolde"
              let foe = CharacterId "ogre"

              let bell =
                  Setup.opening Samples.drownedBell
                  |> Result.defaultWith (failwithf "opening: %A")
                  |> Evolve.fold Evolve.empty

              let ogre id : Character =
                  { world.Characters[CharacterId "mira"] with
                      Id = id
                      Name = "Ogre"
                      Kind = NonPlayer
                      Attitude = Hostile
                      Location = bell.PartyLocation }

              let party =
                  Evolve.fold bell [ SpellsSet(ysolde, Set [ "sleep"; "guiding-bolt" ]); CharacterCreated(ogre foe) ]

              let act intent kind : PlannedAction =
                  { Actor = ysolde
                    Intent = intent
                    Kind = kind }

              let casting check difficulty = Check("casting sleep", check, difficulty, Normal, None)
              let sleep targets = Cast(SpellId "sleep", targets)
              let onOgre = [ yes [ "ogre" ]; yes [ "ogre" ] ]
              let said = "It's an ogre! Ysolde casts Sleep on the ogre before that club comes down."

              // An Arcana check, the caster's own save, and any other roll.
              for check, difficulty in
                  [ SkillCheck Arcana, Medium
                    SavingThrow Wisdom, Medium
                    AbilityCheck Charisma, Hard
                    SkillCheck Persuasion, Medium ] do
                  let! (kinds: ActionKind list), _, (_: string list) =
                      askIn party said [ act "Ysolde casts Sleep on the ogre" (casting check difficulty) ] onOgre

                  Expect.equal kinds [ sleep [ foe ] ] $"%A{check}"

              // Not said outright, and the act's own words name it.
              let! (kinds: ActionKind list), _, (_: string list) =
                  askIn
                      party
                      "When the brute turns Ysolde works her Sleep on the ogre."
                      [ act "Ysolde sings" (casting (SavingThrow Wisdom) Medium) ]
                      onOgre

              Expect.equal kinds [ sleep [ foe ] ] "her own save"

              // Another deed with its own roll keeps it, unasked.
              let climbs = Check("a steep wall", SkillCheck Athletics, Medium, Normal, None)

              let! (kinds: ActionKind list), counts, (_: string list) =
                  askIn party said [ act "Ysolde climbs the wall" climbs ] []

              Expect.equal (kinds, counts) ([ climbs ], (0, 0, 0)) "a climb"

              // A plain word is no spell unless the act casts it.
              let studies = Check("a strange glow", SkillCheck Arcana, Medium, Normal, None)
              let glowing = Evolve.fold party [ SpellsSet(ysolde, Set [ "light" ]) ]

              let! (kinds: ActionKind list), counts, (_: string list) =
                  askIn glowing "Ysolde studies the light." [ act "Ysolde studies the light" studies ] []

              Expect.equal (kinds, counts) ([ studies ], (0, 0, 0)) "a light"

              // Read, planned or asked about: it stays as it was.
              let! (kinds: ActionKind list), _, (_: string list) =
                  askIn
                      party
                      "Ysolde studies the page on Sleep."
                      [ act "Ysolde studies the page on Sleep" (casting (SkillCheck Arcana) Medium) ]
                      [ says "OnlyNamed" ]

              Expect.equal kinds [ casting (SkillCheck Arcana) Medium ] "only named"

              // Nobody here to put to sleep: refused, with the slot kept, in place of a check that would do it for nothing.
              let nobodyYet = Evolve.fold party [ LifeChanged(foe, Dead) ]

              for replies in
                  [ [ says "OnAbsent"; says "OnAbsent" ]
                    [ says "OnThing"; says "OnThing" ]
                    [ says "OnThing"; says "OnAbsent" ] ] do
                  let cast = act "Ysolde casts sleep on the goblins" (casting (SavingThrow Wisdom) Medium)

                  let! (kinds: ActionKind list), _, (_: string list) =
                      askIn
                          nobodyYet
                          "When the goblins break in Ysolde casts Sleep on the thick of them."
                          [ cast ]
                          replies

                  let outcome = Mechanics.run (Rng.fixedRolls []) nobodyYet [ { cast with Kind = kinds.Head } ]

                  Expect.isTrue
                      (outcome.Rolls.Length = 1 && outcome.Rolls |> List.forall _.IsRefused)
                      $"refused: %A{replies}"

                  Expect.equal
                      outcome.World.Characters[ysolde].Resources
                      nobodyYet.Characters[ysolde].Resources
                      "the slot is kept"

              // What takes a thing or a place is cast on it, also when one order looks for somebody.
              let knows spell = Evolve.fold party [ SpellsSet(ysolde, Set [ spell ]) ]

              for spell, name, second in
                  [ "web", "Web", "OnThing"; "web", "Web", "OnAbsent"; "fire-bolt", "Fire Bolt", "OnAbsent" ] do
                  let! (kinds: ActionKind list), _, (_: string list) =
                      askIn
                          (knows spell)
                          $"Ysolde casts {name} at the barred door."
                          [ act $"Ysolde casts {name} at the door" (casting (SkillCheck Arcana) Medium) ]
                          [ says "OnThing"; says second ]

                  Expect.equal kinds [ Cast(SpellId spell, []) ] $"{name}, {second}"

              // A thing in one order and somebody beside it in the other: no fight that nobody asked for.
              let bolt = casting (SkillCheck Arcana) Medium

              let! (kinds: ActionKind list), _, (_: string list) =
                  askIn
                      (knows "fire-bolt")
                      "Ysolde casts Fire Bolt at the lantern beside the ogre."
                      [ act "Ysolde casts Fire Bolt at the lantern" bolt ]
                      [ says "OnThing"; yes [ "ogre" ] ]

              Expect.equal kinds [ bolt ] "a thing beside a foe"

              // A leap in the same act keeps its roll; of two acts that say yes, the one with no roll of its own is the cast.
              let leaps = Check("a wide gap", SkillCheck Acrobatics, Hard, Normal, None)

              let! (kinds: ActionKind list), counts, (_: string list) =
                  askIn party said [ act "Ysolde casts Sleep on the ogre and leaps the gap" leaps ] []

              Expect.equal (kinds, counts) ([ leaps ], (0, 0, 0)) "a leap"
              let lulls = casting (SkillCheck Persuasion) Medium

              let! (kinds: ActionKind list), _, (_: string list) =
                  askIn
                      party
                      said
                      [ act "Ysolde sings" (NoRoll "easy"); act "Ysolde casts Sleep softly" lulls ]
                      (onOgre @ onOgre)

              Expect.equal kinds [ sleep [ foe ]; lulls ] "one cast, not none"
          }

          testTask
              "a spell on many: the orders need not name the same ones, and a stranger or a friend among them is let be" {
              let ysolde = CharacterId "ysolde"

              let bell =
                  Setup.opening Samples.drownedBell
                  |> Result.defaultWith (failwithf "opening: %A")
                  |> Evolve.fold Evolve.empty

              let person id name attitude : Character =
                  { world.Characters[CharacterId "mira"] with
                      Id = CharacterId id
                      Name = name
                      Kind = NonPlayer
                      Attitude = attitude
                      Location = bell.PartyLocation }

              let party =
                  Evolve.fold
                      bell
                      [ SpellsSet(ysolde, Set [ "burning-hands"; "sleep" ])
                        CharacterCreated(person "thug" "Thug" Hostile)
                        CharacterCreated(person "robber" "Robber" Hostile)
                        CharacterCreated(person "captive" "Sullen Man" Indifferent) ]

              let blow: PlannedAction =
                  { Actor = ysolde
                    Intent = "Ysolde unleashes a cone of fire"
                    Kind = Attack(CharacterId "thug", None) }

              let ask spell replies =
                  askIn party $"Ysolde casts {spell} at the brigands, and Fenn hacks at the thug." [ blow ] replies

              let fire ids = Cast(SpellId "burning-hands", ids |> List.map CharacterId)

              for replies, expected in
                  [ [ yes [ "thug"; "robber" ]; yes [ "thug" ] ], [ "thug" ]
                    [ yes [ "robber" ]; yes [ "thug"; "robber" ] ], [ "robber" ]
                    [ yes [ "thug" ]; says "OnThing" ], [ "thug" ]
                    [ yes [ "captive"; "thug" ]; yes [ "captive"; "thug" ] ], [ "thug" ]
                    [ yes [ "fenn"; "thug" ]; yes [ "fenn"; "thug" ] ], [ "thug" ] ] do
                  let! (kinds: ActionKind list), _, (_: string list) = ask "Burning Hands" replies
                  Expect.equal kinds [ fire expected ] $"%A{replies}"

              for replies in [ [ yes [ "thug" ]; yes [ "robber" ] ]; [ yes [ "captive" ]; yes [ "captive" ] ] ] do
                  let! (kinds: ActionKind list), _, (_: string list) = ask "Burning Hands" replies
                  Expect.equal kinds [ blow.Kind ] $"as it was: %A{replies}"
          } ]
