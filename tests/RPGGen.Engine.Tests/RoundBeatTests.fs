/// The beat of a round page as code writes it, and the page checked for what it leaves out (#400,
/// docs/design/round-pages.md).
module RPGGen.Engine.Tests.RoundBeatTests

open System
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private scoutId = CharacterId "scout"

let private world = FightSchemaTests.fightWorld

let private d20 face =
    { Faces = [ face ]
      Kept = face
      Modifier = 0
      Total = face
      Advantage = Normal }

let private attack attacker target hit = Attacked(attacker, target, "Longsword", d20 7, 12, hit, false, 5)

let private act order rolls events : RoundAct =
    { Order = order
      Rolls = rolls
      Events = events }

let private order actor intent kind : PlannedAction option =
    Some
        { Actor = actor
          Intent = intent
          Kind = kind }

let private nothing = act None [] []

/// The lines of a round from this world with these turns and ending.
let private linesFrom (start: World) (turns: (CharacterId * RoundAct list) list) (ending: RoundAct) =
    let acts = (turns |> List.collect snd) @ [ ending ]
    let events = acts |> List.collect _.Events

    RoundBeat.lines
        start
        { World = Evolve.fold start events
          Rolls = acts |> List.collect _.Rolls
          Events = events
          Fallbacks = []
          Added = []
          Demanded = []
          Opening = []
          Turns = turns |> List.map (fun (who, acts) -> { Who = who; Acts = acts })
          Ending = ending }

let private lineOf who acts = linesFrom world [ who, acts ] nothing

let private wound id amount = Harm.damage world.Characters[id] amount Slashing "a blade"

let private lineTests =
    testList
        "one line for each turn"
        [ test "a blow is told with the player's words, its result and its harm" {
              let stab = order miraId "Mira stabs the wolf." (Attack(wolfId, None))

              Expect.equal
                  (lineOf miraId [ act stab [ attack miraId wolfId true ] (wound wolfId 1) ])
                  [ "Mira stabs the wolf. The attack with Longsword hits Wolf. Wolf is hurt." ]
                  "a hit"

              Expect.equal
                  (lineOf miraId [ act stab [ attack miraId wolfId false ] [] ])
                  [ "Mira stabs the wolf. The attack with Longsword misses Wolf." ]
                  "a miss"

              Expect.equal
                  (lineOf miraId [ act stab [ attack miraId scoutId false ] [] ])
                  [ "Mira attacks Scout with Longsword and misses." ]
                  "code found another foe: the old words are not told"

              Expect.equal
                  (lineOf miraId [ act stab [ attack miraId wolfId true ] (wound wolfId 100) ])
                  [ "Mira stabs the wolf. The attack with Longsword hits Wolf. Wolf is killed." ]
                  "a death"

              let unharmed = [ Damaged(wolfId, 0, Slashing, "a blade", world.Characters[wolfId].Hp) ]

              Expect.equal
                  (lineOf miraId [ act stab [ attack miraId wolfId true ] unharmed ])
                  [ "Mira stabs the wolf. The attack with Longsword hits Wolf. It does Wolf no harm at all." ]
                  "a hit that does nothing"
          }

          test "foes who share a name are told apart" {
              let twins =
                  { world with
                      Characters =
                          world.Characters.Add(
                              scoutId,
                              { world.Characters[scoutId] with
                                  Name = "Wolf" }
                          ) }

              let bite who = act (order who "bites" (Attack(bramId, None))) [ attack who bramId false ] []

              Expect.equal
                  (linesFrom twins [ wolfId, [ bite wolfId ]; scoutId, [ bite scoutId ] ] nothing)
                  [ "The second Wolf attacks Bram with Longsword and misses."
                    "The first Wolf attacks Bram with Longsword and misses." ]
                  "in the order of their ids"
          }

          test "a contest says what was tried, who won, and that nobody was struck" {
              let guard =
                  order bramId "Bram guards Mira" (Contest(SkillCheck Athletics, wolfId, SkillCheck Athletics))

              let told won = lineOf bramId [ act guard [ Contested(bramId, d20 9, wolfId, d20 3, won) ] [] ]

              Expect.equal
                  (told true)
                  [ "Bram succeeds at this, and Wolf cannot stop it: Bram guards Mira. It is done, and it wounds nobody." ]
                  "won"

              Expect.stringContains
                  (told false).Head
                  "Bram tries this, but Wolf holds out, so it does not come about and nothing changes: Bram guards Mira."
                  "lost"

              let other =
                  order
                      bramId
                      "Bram pins the scout's arms"
                      (Contest(SkillCheck Athletics, wolfId, SkillCheck Athletics))

              Expect.stringStarts
                  (lineOf bramId [ act other [ Contested(bramId, d20 9, wolfId, d20 3, true) ] [] ]).Head
                  "Bram gets the better of Wolf. It is done"
                  "words that name another foe than the dice are not told"
          }

          test "a check works or fails; words with no name get the actor's" {
              let climb = order miraId "climbs the wall." (Check("climb", SkillCheck Athletics, Easy, Normal, None))
              let told ok = lineOf miraId [ act climb [ Checked(miraId, SkillCheck Athletics, 10, d20 7, ok) ] [] ]

              Expect.equal
                  (told true)
                  [ "Mira succeeds at this: Mira climbs the wall. It is done, and it wounds nobody." ]
                  "works"

              Expect.equal
                  (told false)
                  [ "Mira tries this and fails, so it does not come about: Mira climbs the wall. No blow is struck in this, and nobody is wounded by it." ]
                  "fails"
          }

          test "an act that wounds somebody is never told as harmless" {
              let shove =
                  order
                      bramId
                      "Bram shoves the wolf into the fire"
                      (Contest(SkillCheck Athletics, wolfId, SkillCheck Athletics))

              let burnt =
                  Damaged(
                      wolfId,
                      3,
                      Fire,
                      "the fire",
                      { world.Characters[wolfId].Hp with
                          Current = 1 }
                  )

              let told won =
                  (lineOf bramId [ act shove [ Contested(bramId, d20 9, wolfId, d20 3, won) ] [ burnt ] ]).Head

              Expect.stringContains
                  (told true)
                  "into the fire. It is done. Wolf is badly hurt"
                  "done, and the wound is told"

              for won in [ true; false ] do
                  Expect.isFalse ((told won).Contains "wound" && (told won).Contains "nobody") "nobody is not said"
          }

          test "a breath is told by what each hero takes of it, never as a spell resisted (#407)" {
              let breathes = order wolfId "breathes" (Breathe "Cold Breath")
              let save who held = Checked(who, SavingThrow Constitution, 15, d20 9, held)

              Expect.equal
                  (lineOf wolfId [ act breathes [ save miraId true; save bramId false ] [] ])
                  [ "Wolf breathes its Cold Breath over everyone who stands against it. Mira takes half the force of it. Bram takes the full force of it." ]
                  "half, and all"

              Expect.equal
                  (lineOf wolfId [ act breathes [ Closed(wolfId, miraId, Near) ] [] ])
                  [ "Wolf moves in on Mira, and there is no time for a blow yet." ]
                  "from far off it is not breathed yet"
          }

          test "the page is told who got away and whether anyone struck (#397)" {
              let cave = LocationId "ledge-cave"

              let left (start: World) rolls = linesFrom start [] (act None rolls [ PartyMoved(cave, []) ]) |> List.last

              Expect.stringContains
                  (left world [])
                  "Mira and Bram get away from the fight. No foe strikes at them as they go."
                  "clean"

              let bramDown = Evolve.fold world [ LifeChanged(bramId, Down) ]
              let struck = left bramDown [ attack wolfId miraId false ]

              Expect.stringStarts struck "Wolf attacks Mira with Longsword and misses." "the parting strike"
              Expect.stringEnds struck "Mira gets away from the fight, carrying Bram." "carried"
          }

          test "who stayed is told beside the blow, as the whole reason (#397)" {
              let why = "Bram stays, so the party does not leave"
              let runs = order miraId "Mira runs" (Impossible why)
              let stab = order miraId "Mira stabs the wolf" (Attack(wolfId, None))

              Expect.stringEnds
                  (lineOf miraId [ act stab [ attack miraId wolfId true ] []; act runs [ Refused(miraId, why) ] [] ])
                      .Head
                  $"hits Wolf. {why}."
                  "no \"this does not happen, because\""
          }

          test "what a clever act won is told as help to come, not as a blow (#398)" {
              let shout =
                  order
                      bramId
                      "Bram startles the wolf"
                      (Check("startle", SkillCheck Intimidation, Medium, Normal, None))

              let edge =
                  EdgeWon
                      { On = wolfId
                        Kind = EdgeKind.Hindered
                        By = bramId
                        EndsAfterRound = 4 }

              Expect.equal
                  (lineOf bramId [ act shout [ Checked(bramId, SkillCheck Intimidation, 15, d20 19, true) ] [ edge ] ])
                  [ "Bram succeeds at this: Bram startles the wolf. It is done, and it wounds nobody. Wolf is hampered, and will strike badly after this." ]
                  "told once"
          }

          test "a won fight that code finishes says how it ends (#401)" {
              let last =
                  [ Damaged(
                        wolfId,
                        4,
                        Bludgeoning,
                        FoeAi.lastBlows,
                        { world.Characters[wolfId].Hp with
                            Current = 0 }
                    )
                    LifeChanged(wolfId, Dead) ]

              Expect.equal
                  (linesFrom world [] (act None [] last))
                  [ "The heroes' last blows end the fight. Wolf is killed." ]
                  "the end"
          }

          test "a success drops the word for trying, and a failure keeps it" {
              let check = Check("x", SkillCheck Athletics, Easy, Normal, None)

              let line intent works =
                  (lineOf
                      miraId
                      [ act (order miraId intent check) [ Checked(miraId, SkillCheck Athletics, 10, d20 9, works) ] [] ])
                      .Head

              for intent, done' in
                  [ "Mira struggles to find her footing", "Mira manages to find her footing"
                    "Mira desperately tries to stand", "Mira desperately manages to stand"
                    "Mira struggles to her feet", "Mira gets to her feet"
                    "tries to climb the wall", "Mira manages to climb the wall"
                    "Mira runs for the crate and attempts to reach Bram",
                    "Mira runs for the crate and manages to reach Bram"
                    "attempt to climb the wall", "to climb the wall"
                    "Mira holds the wolf as it tries to flee", "Mira holds the wolf as it tries to flee" ] do
                  Expect.stringStarts (line intent true) $"Mira succeeds at this: {done'}. It is done" intent

              for intent in [ "Mira struggles to find her footing"; "Mira tries to climb the wall" ] do
                  Expect.stringContains
                      (line intent false)
                      $"so it does not come about: {intent}."
                      "a failure is only a try"

              let shove =
                  order
                      bramId
                      "Bram tries to shove the wolf"
                      (Contest(SkillCheck Athletics, wolfId, SkillCheck Athletics))

              let shoved wins = (lineOf bramId [ act shove [ Contested(bramId, d20 9, wolfId, d20 8, wins) ] [] ]).Head

              Expect.stringContains (shoved true) "cannot stop it: Bram manages to shove the wolf." "won"
              Expect.stringContains (shoved false) "nothing changes: Bram tries to shove the wolf." "lost"
          }

          test "a bare order is what someone means to do" {
              let draw = order miraId "draw the bow in haste" (Impossible "no")

              Expect.stringStarts
                  (lineOf miraId [ act draw [ Refused(miraId, "Mira has no bow") ] [] ]).Head
                  "Mira means to draw the bow in haste: this does not happen"
                  "not \"Mira draw\""

              let leap = order miraId "leap the gap" (Check("leap", SkillCheck Athletics, Easy, Normal, None))

              Expect.stringStarts
                  (lineOf miraId [ act leap [ Checked(miraId, SkillCheck Athletics, 10, d20 7, true) ] [] ]).Head
                  "Mira succeeds at this: to leap the gap. It is done"
                  "after its result it is no mere wish"
          }

          test "a hero who is up is not told as unconscious because the player's words said so" {
              let sleeps = order miraId "Mira is unconscious and cannot act." (Impossible "Mira is unconscious")

              Expect.equal
                  (lineOf miraId [ act sleeps [ Refused(miraId, "Mira is unconscious") ] [] ])
                  [ "Mira is awake, and does nothing this time." ]
                  "the world is right, not the words"

              for reason in [ "unconscious"; "The character is unconscious." ] do
                  Expect.equal
                      (lineOf miraId [ act sleeps [ Refused(miraId, reason) ] [] ])
                      [ "Mira is awake, and does nothing this time." ]
                      "a reason that names nobody is about her"

              let summons = order miraId "Mira calls her dead mentor back" (Impossible "no")

              Expect.stringContains
                  (lineOf miraId [ act summons [ Refused(miraId, "The dead stay dead") ] [] ]).Head
                  "because"
                  "another reason stays"
          }

          test "who is out cold is the world's to say, not the words' (#400)" {
              let lines intent kind roll (start: World) =
                  linesFrom start [ bramId, [ act (order bramId intent kind) [ roll ] [] ] ] nothing
                  |> String.concat " "

              let check = Check("x", SkillCheck Medicine, Easy, Normal, None)
              let works = Checked(bramId, SkillCheck Medicine, 10, d20 15, true)
              let tends = "Bram tends to the unconscious Mira"
              Expect.stringContains (lines tends check works world) "Bram tends to Mira." "she is up"
              let miraDown = Evolve.fold world [ LifeChanged(miraId, Down) ]

              Expect.stringContains
                  (lines tends check works miraDown)
                  "Bram tends to the unconscious Mira."
                  "she is down"

              for intent, told in
                  [ "Bram shields his fallen friend", "Bram shields his friend."
                    "Bram drags Mira's unconscious body to cover", "Bram drags Mira to cover."
                    "Bram struggles to regain consciousness", "Bram manages to keep a clear head." ] do
                  Expect.stringContains (lines intent check works world) told intent

              Expect.equal
                  (lines "Bram lies unresponsive in the muck" check works world)
                  "Bram is awake, and does nothing this time."
                  "a check too"

              let stands = "Bram stands up", Impossible "x"

              Expect.equal
                  (lines (fst stands) (snd stands) (Refused(bramId, "Mira is unconscious and cannot act")) world)
                  "Bram stands up: this does not happen."
                  "a false reason about another is left out"
          }

          test "a refused order does not happen, and says why; one beside another act leaves the act standing" {
              let shoot = order miraId "Mira shoots" (Impossible "no")
              let refused = act shoot [ Refused(miraId, "Mira is not holding Shortbow") ] []

              Expect.equal
                  (lineOf miraId [ refused ])
                  [ "Mira shoots: this does not happen, because Mira is not holding Shortbow. Mira does nothing else." ]
                  "alone"

              let stab = order miraId "Mira stabs the wolf" (Attack(wolfId, None))
              let extra = act shoot [ Refused(miraId, "one action per round") ] []
              let line = (lineOf miraId [ act stab [ attack miraId wolfId false ] []; extra ]).Head
              Expect.stringEnds line "Mira shoots: there is no time for that, and it does not happen." "an extra"
              Expect.isFalse (line.Contains "nothing else") "the attack stands"
          }

          test "a spell is named once, and each target resists it or not" {
              let cast = order miraId "Mira calls up sleep" (Cast(SpellId "sleep", [ wolfId ]))
              let save held = Checked(wolfId, SavingThrow Wisdom, 12, d20 4, held)

              Expect.equal
                  (lineOf miraId [ act cast [ save false ] [ ConditionAdded(wolfId, Incapacitated, None) ] ])
                  [ "Mira calls up sleep. Wolf does not resist it. Wolf can do nothing." ]
                  "not resisted"

              Expect.stringEnds (lineOf miraId [ act cast [ save true ] [] ]).Head "Wolf resists it." "resisted"
          }

          test "a foe's dodge, a move in, and a foe's bite that throws its target down" {
              let bite = order wolfId "Wolf attacks Bram" (Attack(bramId, None))

              Expect.equal
                  (lineOf wolfId [ act bite [ Unrolled wolfId ] [] ])
                  [ "Wolf keeps on guard and does not attack." ]
                  "code's dodge"

              Expect.equal
                  (lineOf wolfId [ act bite [ Closed(wolfId, bramId, Close) ] [ ZoneChanged(wolfId, Close) ] ])
                  [ "Wolf moves in on Bram, and there is no time for a blow yet." ]
                  "closing"

              Expect.equal
                  (lineOf
                      wolfId
                      [ act
                            bite
                            [ attack wolfId bramId true ]
                            (wound bramId 1 @ [ ConditionAdded(bramId, Prone, None) ]) ])
                  [ "Wolf attacks Bram with Longsword and hits. Bram is hurt. Bram is knocked to the ground." ]
                  "knocked down"
          }

          test "a spell with nobody left to aim at was never cast, and one sent elsewhere loses the player's words" {
              let cast = order miraId "Mira casts Sacred Flame at the wolf" (Cast(SpellId "sacred-flame", [ wolfId ]))

              Expect.equal
                  (lineOf miraId [ act cast [ Skipped(miraId, "no foe left standing") ] [] ])
                  [ "Mira finds no foe left standing." ]
                  "not cast"

              let wolfDead = Evolve.fold world (wound wolfId 100)
              let save = Checked(scoutId, SavingThrow Dexterity, 12, d20 4, true)

              Expect.equal
                  (linesFrom wolfDead [ miraId, [ act cast [ save ] [] ] ] nothing)
                  [ "Mira casts Sacred Flame. Scout resists it." ]
                  "at the scout"
          }

          test "a smite is told as the blow that carries it, and one not spent is said to be unused" {
              let smite = order miraId "Mira smites the wolf" (Cast(SpellId "divine-smite", [ wolfId ]))
              let blow weapon hit = Attacked(miraId, wolfId, weapon, d20 7, 12, hit, false, 5)

              Expect.equal
                  (lineOf miraId [ act smite [ blow "Longsword and Divine Smite" true ] (wound wolfId 1) ])
                  [ "Mira smites the wolf. The attack with Longsword and Divine Smite hits Wolf. Wolf is hurt." ]
                  "spent"

              Expect.equal
                  (lineOf miraId [ act smite [ blow "Longsword (Divine Smite not spent)" false ] [] ])
                  [ "Mira smites the wolf. The attack with Longsword misses Wolf. The magic of Divine Smite is not used." ]
                  "not spent"

              let noTime = act None [ Refused(miraId, "no Divine Smite is cast: one bonus action per round") ] []
              Expect.equal (lineOf miraId [ noTime ]) [ "Mira has no time for Divine Smite as well." ] "no time"
          }

          test "a dodge beside a flurry does not say that nobody attacks" {
              let dodge = order bramId "Bram keeps on guard" (Dodge "no order given")
              let flurry = order bramId "Bram strikes twice" (UseFeature(FeatureId "flurry-of-blows", Some wolfId))
              let blow = Attacked(bramId, wolfId, "Unarmed Strike", d20 7, 12, true, false, 5)

              Expect.equal
                  (lineOf bramId [ act dodge [ Unrolled bramId ] []; act flurry [ blow ] (wound wolfId 1) ])
                  [ "Bram keeps on guard. Bram uses Flurry of Blows. Bram attacks Wolf with bare hands and hits. Wolf is hurt." ]
                  "both"
          }

          test "a new level or exhaustion is told with no number" {
              Expect.equal
                  (linesFrom
                      world
                      []
                      (act None [] [ LevelGained(miraId, 2, world.Characters[miraId].Hp); ExhaustionSet(bramId, 1) ]))
                  [ "Mira grows stronger. Bram is worn out." ]
                  "words"
          }

          test "who fell before their turn did nothing in it; the down, the dead and the yielded are told as they are" {
              let bite = order wolfId "Wolf attacks Mira" (Attack(miraId, None))
              let hp = world.Characters[miraId].Hp.Current
              let save = { Successes = 0; Failures = 1 }
              let dying = act None [ DeathSave(miraId, d20 4, save) ] [ DeathSaveRolled(miraId, save) ]

              Expect.equal
                  (linesFrom
                      world
                      [ wolfId, [ act bite [ attack wolfId miraId true ] (wound miraId hp) ]; miraId, [ dying ] ]
                      nothing)
                  [ "Wolf attacks Mira with Longsword and hits. Mira collapses, unconscious."
                    "Mira fell before their turn came, and does nothing in it." ]
                  "fell first"

              let fallen = Evolve.fold world (wound miraId hp)

              Expect.equal
                  (linesFrom fallen [ miraId, [ dying ] ] nothing)
                  [ "Mira lies unconscious but still breathing, between life and death." ]
                  "down since before"

              let last = { Successes = 0; Failures = 3 }

              Expect.equal
                  (linesFrom
                      fallen
                      [ miraId, [ act None [ DeathSave(miraId, d20 4, last) ] [ LifeChanged(miraId, Dead) ] ] ]
                      nothing)
                  [ "Mira dies. Mira does not move or breathe again." ]
                  "the last save"

              let dead = Evolve.fold fallen [ LifeChanged(miraId, Dead); LifeChanged(wolfId, Dead) ]

              Expect.equal
                  (linesFrom
                      dead
                      [ miraId, [ act None [ Skipped(miraId, "dead") ] [] ]
                        wolfId, [ act None [ Skipped(wolfId, "dead") ] [] ]
                        scoutId, [ act None [ Skipped(scoutId, "yielded") ] [] ] ]
                      nothing)
                  [ "Mira is dead, and does not move or breathe."; "Scout has given up and takes no part." ]
                  "a dead hero is told, a dead foe is not"
          }

          test "after the last turn: who wavers, who gives up, who runs" {
              let save who held = Checked(who, SavingThrow Wisdom, 10, d20 4, held)

              Expect.equal
                  (linesFrom
                      world
                      []
                      (act None [ save wolfId true; save scoutId false ] [ AttitudeChanged(scoutId, Indifferent) ]))
                  [ "Wolf wavers, but fights on. Scout gives up. Scout stays there, but fights no more and is no longer a danger." ]
                  "a yield"

              Expect.equal
                  (linesFrom
                      world
                      []
                      (act
                          None
                          [ save wolfId false ]
                          [ CombatantLeft(wolfId, LeftHow.Fled); CharacterMoved(wolfId, LocationId "ledge-cave") ]))
                  [ "Wolf runs from the fight and is gone." ]
                  "a flight, with no word of where"
          }

          test "a breath to come is told as the round ends (#443)" {
              let sign =
                  ResourceGranted(
                      wolfId,
                      Srd.BreathSign,
                      { Current = 1
                        Max = 1
                        Recharge = Never }
                  )

              Expect.equal
                  (linesFrom world [] (act None [] [ sign ]))
                  [ "Wolf draws in a long, deep breath and holds it." ]
                  "the sign"

              Expect.isEmpty
                  (linesFrom world [] (act None [] [ ResourceSet(wolfId, Srd.BreathSign, 0) ]))
                  "a sign that goes is no news"
          }

          test "no line of a real round holds a number, an id or a bare break, whatever the dice" {
              for seed in 1UL .. 60UL do
                  let play =
                      Combat.playRoundWith
                          None
                          seed
                          3
                          world
                          []
                          []
                          [ (order miraId "Mira stabs the wolf" (Attack(wolfId, None))).Value ]
                      |> Option.get

                  let lines = RoundBeat.lines world play.Outcome
                  Expect.isNonEmpty lines "something happened"

                  for line in lines do
                      Expect.isFalse (line |> Seq.exists Char.IsDigit) line
                      Expect.isFalse (line.Contains "\n" || line.Contains "..") line
                      Expect.isFalse (line.Contains "ledge-cave" || line.Contains "no-order") line
          } ]

let private answering (reply: string) =
    { new IChatClient with
        member _.GetResponseAsync(_, _, _) = Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))
        member _.GetStreamingResponseAsync(_, _, _) = failwith "not streamed"
        member _.GetService(_, _) = null
        member _.Dispose() = () }

/// A storyteller that writes each reply in turn, one for each call; one past the last fails. The calls made are counted.
type private Replies(replies: (unit -> string) list) =
    let mutable calls = 0
    member _.Calls = calls

    interface IChatClient with
        member _.GetResponseAsync(_, _, _) = failwith "the narrator only streams"

        member _.GetStreamingResponseAsync(messages, options, ct) =
            let index = Interlocked.Increment &calls - 1

            match List.tryItem index replies with
            | Some reply ->
                (new NarrationTests.StubChat([ reply () ]) :> IChatClient)
                    .GetStreamingResponseAsync(messages, options, ct)
            | None -> failwith "the storyteller is away"

        member _.GetService(_, _) = null
        member _.Dispose() = ()

/// A round page on which Mira, with one hit point left, falls, with the storyteller's `replies`: the page, what was
/// streamed, and the calls made. `source`: the reader's own stop.
let private fallingPlay (source: CancellationTokenSource) (replies: (unit -> string) list) =
    task {
        // Every side question fails (no server there), which keeps its default.
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))
        let agent name (client: IChatClient) = Llm.agent client name "" 0.0f
        let narrator = new Replies(replies)

        let resolution: RoundResolution =
            { Ops = []
              Illustration =
                { Shot = "Mira and the wolf"
                  Mood = "grim" }
              Summary = "The wolf attacks." }

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Orders = agent "orders" (answering """{"Orders":[]}""")
                Resolver = agent "resolver" (answering (Json.serialize resolution))
                Narrator = agent "narrator" narrator }

        let weak =
            Harm.damage world.Characters[miraId] (world.Characters[miraId].Hp.Current - 1) Slashing "a wolf"

        let pages =
            [ { NotebookPromptTests.blank 0 with
                  Events = FightSchemaTests.fightEvents @ weak
                  Narration = "The wolf came." } ]

        let start = Evolve.ofPages pages

        let falls seed =
            Combat.playRoundWith None seed 1 start [] [] []
            |> Option.exists (fun play -> play.Outcome.World.Characters[miraId].Life = Down)

        let header =
            { PipelineTests.header with
                Difficulty = None
                Seed = Seq.initInfinite uint64 |> Seq.find falls }

        let events = Collections.Concurrent.ConcurrentQueue<Shared.TurnEvent>()
        let! page = Pipeline.turn engine header pages "They wait." events.Enqueue source.Token

        let streamed =
            events
            |> Seq.choose (function
                | Shared.NarrationDelta delta -> Some delta
                | _ -> None)
            |> String.concat ""

        return Expect.wantOk page "played", streamed, narrator.Calls
    }

let private fallingPage (replies: string list) =
    task {
        use source = new CancellationTokenSource()
        return! fallingPlay source (replies |> List.map (fun reply () -> reply))
    }

let private pageTests =
    testList
        "the page is read for what it leaves out"
        [ testTask "a page that never tells the fall is asked once, then gets code's sentence, streamed as the rest" {
              let! (page: Page), (streamed: string), (calls: int) =
                  fallingPage [ "The rain falls."; "The wolf growls." ]

              Expect.equal calls 2 "asked once more, and no more"
              Expect.stringStarts page.Narration "The rain falls. The wolf growls." "what the call wrote is kept"
              Expect.stringEnds page.Narration "Mira had fallen, and lay unconscious." "code's sentence"
              Expect.equal streamed page.Narration "the reader sees the whole page"
              Expect.equal page.Timings["lossmissed"] 1.0 "one loss left out"
              Expect.equal page.Timings["losscoded"] 1.0 "and told by code"
              Expect.stringContains page.Beat "Mira collapses, unconscious." "the beat is code's"
          }

          testTask "a page that tells it is left as it is" {
              let! (page: Page), (_: string), (calls: int) = fallingPage [ "Mira slumped into the mud." ]
              Expect.equal calls 1 "nothing more is asked"
              Expect.equal page.Narration "Mira slumped into the mud." "nothing added"
              Expect.equal page.Timings["lossmissed"] 0.0 "nothing left out"
          }

          testTask "a call that tells it ends the page, with no sentence of code's" {
              let! (page: Page), (streamed: string), (_: int) =
                  fallingPage [ "The rain falls."; "Mira slumped into the mud." ]

              Expect.equal page.Narration "The rain falls. Mira slumped into the mud." "the storyteller's own words"
              Expect.equal streamed page.Narration "streamed too"
              Expect.equal page.Timings["losscoded"] 0.0 "nothing for code to tell"
          }

          testTask "a call that fails leaves the sentence to code, and the page is kept" {
              let! (page: Page), (_: string), (_: int) = fallingPage [ "The rain falls." ]
              Expect.equal page.Narration "The rain falls. Mira had fallen, and lay unconscious." "code's sentence"
          }

          testTask "the reader's own stop in that call stops the turn" {
              let source = new CancellationTokenSource()

              let stop () =
                  source.Cancel()
                  source.Token.ThrowIfCancellationRequested()
                  ""

              let play = fallingPlay source [ (fun () -> "The rain falls."); stop ] :> Task
              do! play.ContinueWith(fun (_: Task) -> ())
              Expect.isTrue (play.IsCanceled || play.IsFaulted) "no page is written"
          } ]

let private blowTests =
    let told = "Mira slumped into the mud. Bram swung his longsword at the wolf. The rain fell."

    testList
        "a blow nobody rolled is told again"
        [ testTask "its one sentence is replaced on the stored page, after the text has streamed" {
              let! (page: Page), (streamed: string), (calls: int) =
                  fallingPage [ told; "Bram kept his shield high and waited." ]

              Expect.equal calls 2 "asked once more"
              Expect.equal streamed told "the reader first sees what the storyteller wrote"

              Expect.equal
                  page.Narration
                  "Mira slumped into the mud. Bram kept his shield high and waited. The rain fell."
                  "the stored page"

              Expect.equal page.Timings["toldchecked"] 1.0 "read"
              Expect.equal page.Timings["toldfound"] 1.0 "found"
              Expect.equal page.Timings["toldswapped"] 1.0 "swapped"
              Expect.equal page.Timings["toldrefused"] 0.0 "not refused"
          }

          testTask "a new sentence that still tells it, or a call that fails, leaves the page" {
              for replies in [ [ told; "Bram struck at the wolf again." ]; [ told ] ] do
                  let! (page: Page), (_: string), (_: int) = fallingPage replies
                  Expect.equal page.Narration told "as it was written"
                  Expect.equal page.Timings["toldswapped"] 0.0 "not swapped"
                  Expect.equal page.Timings["toldrefused"] 1.0 "counted"
          }

          testTask "a loss left out goes first: one extra call a page" {
              let! (page: Page), (_: string), (calls: int) =
                  fallingPage [ "Bram swung his longsword at the wolf."; "Mira slumped into the mud." ]

              Expect.equal calls 2 "the call for the loss, and no more"
              Expect.stringContains page.Narration "Bram swung his longsword" "the blow stays"
              Expect.equal page.Timings["toldfound"] 1.0 "found"
              Expect.equal (page.Timings["toldswapped"], page.Timings["toldrefused"]) (0.0, 0.0) "and not tried"
          }

          testTask "a true page is left alone" {
              let! (page: Page), (_: string), (calls: int) =
                  fallingPage [ "Mira slumped into the mud. The rain fell." ]

              Expect.equal calls 1 "nothing more is asked"
              Expect.equal (page.Timings["toldchecked"], page.Timings["toldfound"]) (1.0, 0.0) "read, and nothing found"
          } ]

[<Tests>]
let tests = testList "the round's beat (#400)" [ lineTests; pageTests; blowTests ]
