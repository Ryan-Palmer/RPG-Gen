module RPGGen.Core.Tests.DecideTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let decide rolls current op = Decide.decide (ctx rolls) current op

let rejectedWith (expectedCount: int) result =
    match result with
    | Ok events -> failtestf "expected rejection, got %A" events
    | Error errors -> Expect.equal (List.length errors) expectedCount (sprintf "%A" errors)

let miraId = CharacterId "mira"
let bramId = CharacterId "bram"

[<Tests>]
let tests =
    testList
        "decide"
        [ test "a name counts only as whole words, never 'the', plurals allowed" {
              let names name text = Cues.namesSomeone name (Slug.ofName name) text
              Expect.isFalse (names "Old Tam" "Bram stands firm and holds the line in the cold") "old in holds and cold"
              Expect.isTrue (names "Old Tam" "Bram asks Tam about the nets") "Tam"
              Expect.isFalse (names "The Chapel Keeper" "We confront them in the alley") "the, them"
              Expect.isTrue (names "The Chapel Keeper" "Ysolde asks the keeper about the bell") "keeper"
              Expect.isFalse (names "Cave Rat" "Mira searches the crate") "rat in crate"
              Expect.isTrue (names "Customs Guard" "We try to calm the guards") "plural"
              Expect.isTrue (names "Old Tam" "Bram attacks old-tam") "id"
              Expect.isFalse (names "Pip" "Bram lights his pipe") "pip in pipe"
          }

          test "a hero's look never says that they are out or dead: their state does (#591)" {
              let bram = EntityRef.Character bramId
              let look target text = decide [] world (UpdateDescription(target, text))

              for text in
                  [ "unconscious and battered"
                    "Her color is returning, though she remains unconscious and deeply exhausted."
                    "is stable but remains unconscious"
                    "Bram is now dead."
                    "DEAD"
                    "lying lifeless and pale on the wet marble" ] do
                  Expect.equal (look bram text) (Ok []) text

              for text in
                  [ "pale and recovering from unconsciousness"
                    "a fresh scar across the brow"
                    "bruised and shaken from the creature's dying blow"
                    "watches the dead wolf, wary"
                    "no longer unconscious, but shaken"
                    "awake again after being knocked out"
                    "was unconscious, now on his feet"
                    "dead tired" ] do
                  Expect.equal (look bram text) (Ok [ DescriptionUpdated(bram, text) ]) text

              let tam = EntityRef.Character(CharacterId "old-tam")

              Expect.equal
                  (look tam "is unconscious")
                  (Ok [ DescriptionUpdated(tam, "is unconscious") ])
                  "of anybody else the look is all the log has"
          }

          test "ids from long names fit the 40-character limit, suffixes included" {
              let long = Slug.ofName "Studded Leather Armor Cave Dweller 2 Armor"
              let first = Slug.unique (fun _ -> false) long
              Expect.isTrue (Slug.isValid first) first
              Expect.equal first "studded-leather-armor-cave-dweller-2-arm" "cut to 40"

              let second = Slug.unique ((=) first) long
              Expect.equal second "studded-leather-armor-cave-dweller-2-a-2" "base cut to leave room for the suffix"
              // A cut that ends on a hyphen loses it, so no "--".
              let hyphenAt38 = String.replicate 37 "x" + "-yyyy"
              let taken = Slug.unique (fun _ -> false) hyphenAt38
              Expect.equal (Slug.unique ((=) taken) hyphenAt38) (String.replicate 37 "x" + "-2") "no double hyphen"
              Expect.equal (Slug.unique (fun _ -> false) "short-name") "short-name" "short ids unchanged"
          }

          test "a very easy check needs no roll; harder checks keep theirs" {
              let act difficulty =
                  { Actor = miraId
                    Intent = "Mira lights her torch"
                    Kind = Check("lighting a torch", AbilityCheck Dexterity, difficulty, Normal, None) }

              Expect.isTrue (Mechanics.settleTrivial world (act VeryEasy)).Kind.IsNoRoll "VeryEasy"
              Expect.equal (Mechanics.settleTrivial world (act Easy)) (act Easy) "Easy"

              let save =
                  { act VeryEasy with
                      Kind = Check("dodging", SavingThrow Dexterity, VeryEasy, Normal, None) }

              Expect.equal (Mechanics.settleTrivial world save) save "a save keeps its roll"
          }

          test "the rest verdict needs every order sure and enough mass; settling sets kinds, adds one, never removes" {
              let odds long short none = Some(Map [ "LONG", long; "SHORT", short; "NO", none ])

              Expect.equal
                  (Mechanics.restVerdict [ odds 0.99 0.0 0.01; odds 0.9 0.05 0.05; odds 0.85 0.1 0.05 ])
                  (Some LongRest)
                  "long"

              Expect.equal
                  (Mechanics.restVerdict [ odds 0.48 0.0 0.52; odds 1.0 0.0 0.0; odds 0.99 0.0 0.01 ])
                  None
                  "one order unsure"

              Expect.equal (Mechanics.restVerdict [ odds 0.99 0.0 0.01; None; odds 0.99 0.0 0.01 ]) None "missing odds"

              Expect.equal
                  (Mechanics.restVerdict [ odds 0.2 0.0 0.0; odds 0.2 0.0 0.0; odds 0.2 0.0 0.0 ])
                  None
                  "thin mass"

              let search =
                  { Actor = miraId
                    Intent = "Mira looks for a campsite"
                    Kind = Check("searching", SkillCheck Survival, Easy, Normal, None) }

              let added, wasAdded = Mechanics.settleRest world (Some LongRest) [ search ]
              Expect.isTrue wasAdded "added"
              Expect.equal (added |> List.map _.Kind) [ search.Kind; TakeRest LongRest ] "search kept, rest added"

              let short =
                  { search with
                      Kind = TakeRest ShortRest }

              let fixedKind, wasAdded2 = Mechanics.settleRest world (Some LongRest) [ short; short ]
              Expect.isFalse wasAdded2 "nothing added"
              Expect.equal (fixedKind |> List.map _.Kind) [ TakeRest LongRest; TakeRest LongRest ] "every rest set"

              Expect.equal (Mechanics.settleRest world None [ short ]) ([ short ], false) "no verdict: untouched"
          }

          test "a rest is added for a party that is all down, and running it wakes them" {
              let down =
                  [ miraId; bramId ]
                  |> List.fold
                      (fun current id ->
                          Evolve.fold
                              current
                              (Harm.damage current.Characters[id] current.Characters[id].Hp.Current Bludgeoning "fall"
                               @ [ DeathSaveRolled(id, DeathSaves.stable) ]))
                      world

              Expect.equal [ (mira' down).Life; (bram' down).Life ] [ Down; Down ] "both down (and stable, #26)"

              let groan =
                  { Actor = miraId
                    Intent = "Mira groans"
                    Kind = NoRoll "x" }

              let actions, added = Mechanics.settleRest down (Some LongRest) [ groan ]
              Expect.isTrue added "a rest is added"
              let outcome = Mechanics.run (Rng.fixedRolls [ 10 ]) down actions
              Expect.isTrue outcome.Rested "the party rested"
              Expect.equal [ (mira' outcome.World).Life; (bram' outcome.World).Life ] [ Alive; Alive ] "both wake"

              // Someone who can act is preferred for the rest when there is one.
              let oneDown = Evolve.fold world (Harm.damage (mira' world) 9 Bludgeoning "fall")
              let preferred, _ = Mechanics.settleRest oneDown (Some LongRest) [ groan ]
              Expect.equal (preferred |> List.last).Actor bramId "Bram, who can act"

              let dead = Evolve.fold world [ LifeChanged(miraId, Dead); LifeChanged(bramId, Dead) ]

              Expect.equal
                  (Mechanics.settleRest dead (Some LongRest) [ groan ])
                  ([ groan ], false)
                  "the dead do not rest"
          }

          test "moves in a refused shape are fixed by code (#131)" {
              let bram = CharacterId "bram"
              let tam = CharacterId "old-tam"
              let beach = world.PartyLocation
              let cave = LocationId "ledge-cave"
              let shape ops = Mechanics.shapeMoves world ops |> fun (keep, dropped, _) -> keep, dropped |> List.map _.Op

              Expect.equal (shape [ MoveParty beach ]) ([], [ MoveParty beach ]) "MoveParty to where the party is"
              Expect.equal (shape [ MoveParty cave ]) ([ MoveParty cave ], []) "a real move is kept"

              Expect.equal
                  (shape [ MoveCharacter(miraId, Place "cave") ] |> fst)
                  [ MoveParty(LocationId "cave") ]
                  "a member's move becomes MoveParty; Decide judges the place"

              Expect.equal
                  (shape [ MoveCharacter(miraId, Place "here"); MoveCharacter(bram, Place(Id.location beach)) ])
                  ([], [ MoveCharacter(miraId, Place "here"); MoveCharacter(bram, Place(Id.location beach)) ])
                  "a member moved here, or to where the party is: dropped"

              Expect.equal
                  (shape [ MoveCharacter(miraId, Place "ledge-cave"); MoveCharacter(bram, Place "ledge-cave") ])
                  ([ MoveParty cave ], [ MoveCharacter(bram, Place "ledge-cave") ])
                  "each member to the same place: the party moves once"

              Expect.equal
                  (shape [ MoveParty cave; MoveParty beach ])
                  ([ MoveParty cave; MoveParty beach ], [])
                  "a move back after a move is a real move"

              Expect.equal
                  (shape [ MoveCharacter(tam, Place "here") ])
                  ([ MoveCharacter(tam, Place "here") ], [])
                  "an NPC's move is untouched"

              let entered =
                  CreateLocation
                      { Name = "Tide Pool"
                        Description = "a pool"
                        Visual = "a pool"
                        ConnectTo = Some(Place "here")
                        WayThere = "along the rocks"
                        WayBack = "back"
                        PartyEntersNow = true }

              Expect.equal
                  (shape [ entered; MoveParty beach ])
                  ([ entered; MoveParty beach ], [])
                  "after entering a new place, a move back is kept"

              // Applied: the converted move takes the party up to the cave, with nothing rejected.
              let after, _ = apply world (shape [ MoveCharacter(miraId, Place "ledge-cave") ] |> fst)
              Expect.equal after.PartyLocation cave "the party moved"
          }

          test "AddCondition with 0 minutes is not refused: code picks the duration (#138)" {
              Expect.equal
                  (Decide.decide (ctx [ 1 ]) world (AddCondition(miraId, Frightened, Some 0)))
                  (Ok [ ConditionAdded(miraId, Frightened, Some(GameTime(World.minutes world.Clock + 1))) ])
                  "a minute, with no repair"
          }

          test "a fall is its own damage: bludgeoning Damage to the one who falls is dropped, other damage kept" {
              let bram = CharacterId "bram"
              let fall = Fall(miraId, 30, "slipped")
              let doubled = Damage(miraId, "hit the shingle", Nuisance, Bludgeoning)
              let burned = Damage(miraId, "torch oil", Nuisance, Fire)
              let other = Damage(bram, "rockfall", Nuisance, Bludgeoning)
              let keep, dropped = Mechanics.fallDamage [ fall; doubled; burned; other ]
              Expect.equal keep [ fall; burned; other ] "the fall, another kind of damage, someone else's damage"
              Expect.equal (dropped |> List.map _.Op) [ doubled ] "the doubled bludgeoning"
              Expect.equal (Mechanics.fallDamage [ doubled ]) ([ doubled ], []) "no fall: untouched"
              let short = Fall(miraId, 5, "stepped off the cart")

              Expect.equal
                  (Mechanics.fallDamage [ short; doubled ])
                  ([ short; doubled ], [])
                  "a 5-foot fall does no damage: the Damage stays"
          }

          test "the roll check asks only about Easy skill and ability checks, never Stealth or saves" {
              let act check difficulty =
                  { Actor = miraId
                    Intent = "x"
                    Kind = Check("x", check, difficulty, Normal, None) }

              Expect.isTrue (Mechanics.rollCheckCandidate world (act (SkillCheck Arcana) Easy)) "Easy Arcana"
              Expect.isTrue (Mechanics.rollCheckCandidate world (act (AbilityCheck Strength) Easy)) "Easy Strength"
              Expect.isFalse (Mechanics.rollCheckCandidate world (act (SkillCheck Stealth) Easy)) "Stealth"
              Expect.isFalse (Mechanics.rollCheckCandidate world (act (SavingThrow Dexterity) Easy)) "save"
              Expect.isFalse (Mechanics.rollCheckCandidate world (act (SkillCheck Arcana) Medium)) "Medium"
          }

          test "the roll is dropped only when both orders are sure, and kept on any missing or thin odds" {
              let reading =
                  { Actor = miraId
                    Intent = "Mira reads"
                    Kind = Check("recall", SkillCheck Arcana, Easy, Normal, None) }

              let settled odds = Mechanics.settleByOdds reading odds |> Option.map _.Kind.IsNoRoll
              Expect.equal (settled [ Some(0.02, 0.98); Some(0.1, 0.9) ]) (Some true) "both sure"
              Expect.equal (settled [ Some(0.02, 0.98); Some(0.5, 0.5) ]) None "one order unsure"
              Expect.equal (settled [ Some(0.02, 0.98); None ]) None "missing odds"
              Expect.equal (settled [ Some(0.001, 0.2); Some(0.001, 0.2) ]) None "too little mass"
              Expect.equal (settled []) None "no odds"
          }

          test "only characters the player names act, unless the text speaks for the group" {
              let act who intent =
                  { Actor = who
                    Intent = intent
                    Kind = NoRoll "x" }

              let both = [ act miraId "Mira calls out"; act bramId "Bram watches the treeline" ]
              let ids (actions: PlannedAction list) = actions |> List.map _.Actor

              Expect.equal
                  (ids (Mechanics.dropUnasked world "Mira calls out to see if anyone is about." both))
                  [ miraId ]
                  "unasked"

              Expect.equal (ids (Mechanics.dropUnasked world "We call out." both)) [ miraId; bramId ] "we"
              // A quoted "everyone" is Mira speaking, not the player speaking for the party (issue #69).
              Expect.equal
                  (ids (Mechanics.dropUnasked world "Mira shouts \"Everyone, down!\"" both))
                  [ miraId ]
                  "quoted group word"

              Expect.equal
                  (ids (Mechanics.dropUnasked world "Mira calls and Bram watches." both))
                  [ miraId; bramId ]
                  "both named"

              Expect.equal (ids (Mechanics.dropUnasked world "She calls out." both)) [ miraId; bramId ] "nobody named"

              // First person: the speaker is the unnamed member, and keeps their action (issue #6).
              let climb = [ act miraId "Mira climbs"; act bramId "Bram holds the rope" ]

              Expect.equal
                  (ids (Mechanics.dropUnasked world "I climb while Bram holds the rope." climb))
                  [ miraId; bramId ]
                  "the speaker's climb is kept"

              Expect.equal (ids (Mechanics.dropUnasked world "Bram, help me up." climb)) [ miraId; bramId ] "me"

              Expect.equal
                  (ids (Mechanics.dropUnasked world "Bram holds the rope." climb))
                  [ bramId ]
                  "no first person: dropped as before"

              // A quoted line is the character's voice, not the player's (issue #19).
              for input in [ "Bram says \"I will hold the rope.\""; "Bram grins: “Leave it to me.”" ] do
                  Expect.equal (ids (Mechanics.dropUnasked world input climb)) [ bramId ] input

              // The speaker names themself: no unnamed member is speaking.
              for input in
                  [ "I, Bram, hold the rope."
                    "I'm Bram. I hold the rope."
                    "I am Bram and I hold the rope."
                    "i'm bram, i hold the rope" ] do
                  Expect.equal (ids (Mechanics.dropUnasked world input climb)) [ bramId ] input

              // "I'm" followed by something that is not a name still speaks as the unnamed member, even when a name
              // comes a word later.
              for input in
                  [ "I'm helping Bram up while he holds the rope."
                    "I'm with Bram: I climb, he holds the rope."
                    "I am following Bram up the rope."
                    "I, with Bram's help, climb the rope." ] do
                  Expect.equal (ids (Mechanics.dropUnasked world input climb)) [ miraId; bramId ] input

              Expect.equal
                  (ids (Mechanics.dropUnasked world "I'm climbing while Bram holds the rope." climb))
                  [ miraId; bramId ]
                  "I'm climbing"

              let tam = CharacterId "old-tam"
              let withNpc = [ act miraId "Mira asks for directions"; act tam "Old Tam points the way" ]

              Expect.equal
                  (ids (Mechanics.dropUnasked world "Ask Old Tam for directions." withNpc))
                  [ miraId; tam ]
                  "an NPC named alone names no party member, so nothing is dropped"

              // Naming someone who gets no action of their own (the one acted on or with) drops nobody: the actor
              // is the unnamed "she" or "I".
              for input, intent in
                  [ "She throws the rope up to Bram.", "Mira throws the rope up to Bram"
                    "Give Bram the potion.", "Mira gives Bram the potion"
                    "I climb while Bram holds the rope.", "Mira climbs" ] do
                  let actions = [ act miraId intent ]
                  Expect.equal (ids (Mechanics.dropUnasked world input actions)) [ miraId ] input
          }

          test "in a fight, words for a member who is down give the others nothing (#116)" {
              let watch =
                  [ { Actor = bramId
                      Intent = "Bram watches the treeline"
                      Kind = Check("watching", SkillCheck Perception, Easy, Normal, None) } ]

              let miraDown =
                  { world with
                      Characters = world.Characters.Change(miraId, Option.map (fun mira -> { mira with Life = Down })) }

              let ids (actions: PlannedAction list) = actions |> List.map _.Actor
              let fallen input = ids (Mechanics.dropForTheFallen miraDown input watch)
              Expect.equal (fallen "Mira stabs at the wolf.") [] "only Mira named, and she is down"
              Expect.equal (fallen "Mira stabs and Bram swings.") [ bramId ] "Bram is named too"
              Expect.equal (fallen "We keep fighting.") [ bramId ] "group words"
              Expect.equal (fallen "I pull Mira back.") [ bramId ] "first person: the speaker can act"
              Expect.equal (fallen "Keep fighting.") [ bramId ] "nobody named"
              Expect.equal (fallen "Tend to Mira.") [ bramId ] "Mira is the one tended: Bram was asked"
              Expect.equal (fallen "Drag Mira clear of the wolves.") [ bramId ] "the same"
              Expect.equal (fallen "Mira's wound needs binding.") [ bramId ] "her wound, not her act"
              Expect.equal (fallen "Mira, hold on!") [ bramId ] "an address"

              Expect.equal
                  (ids (Mechanics.dropForTheFallen world "Mira stabs at the wolf." watch))
                  [ bramId ]
                  "Mira standing: left to dropUnasked"
          }

          test "a sheet with a skill or an expertise chosen twice is refused (issue #67)" {
              let twice =
                  { Fixture.mira with
                      Skills = [ Stealth; Stealth; Acrobatics; Perception ]
                      Expertise = [ Stealth; Perception ] }

              let errors =
                  Expect.wantError
                      (Setup.opening
                          { Fixture.opening with
                              Party = [ twice ] })
                      "refused"

              Expect.exists errors (fun error -> error.Contains "skill is chosen twice") "skills"

              let twiceExpert =
                  { Fixture.mira with
                      Expertise = [ Stealth; Stealth ] }

              let errors =
                  Expect.wantError
                      (Setup.opening
                          { Fixture.opening with
                              Party = [ twiceExpert ] })
                      "refused"

              Expect.exists errors (fun error -> error.Contains "expertise is chosen twice") "expertise"
          }

          test "an opening reports every bad character's errors at once (#248)" {
              let bad name =
                  { Fixture.mira with
                      Name = name
                      Skills = [ Stealth ] }

              let errors =
                  Expect.wantError
                      (Setup.opening
                          { Fixture.opening with
                              Party = [ bad "Ann"; bad "Bea" ] })
                      "refused"

              Expect.exists errors (fun error -> error.Contains "chooses") "skills count"
              Expect.isGreaterThan (List.length errors) 1 (sprintf "both characters: %A" errors)

              let errors = Expect.wantError (Setup.opening { Fixture.opening with Party = [] }) "no party"
              Expect.exists errors (fun error -> error.Contains "at least one") "empty party"
          }

          test "TransferItem reports an unknown item and an unknown holder together (#248)" {
              decide [ 1 ] world (TransferItem(ItemId "nothing", Destination "nowhere")) |> rejectedWith 2
          }

          test "the start place gets a valid id: cut to the limit, a fallback when the name gives none (#86)" {
              let startOf name =
                  let events =
                      Expect.wantOk
                          (Setup.opening
                              { Fixture.opening with
                                  StartName = name })
                          "valid"

                  let opened = Evolve.fold Evolve.empty events
                  Expect.isEmpty (Invariants.check Evolve.empty opened) $"no broken invariants for '{name}'"
                  Id.location opened.PartyLocation

              Expect.equal (startOf "Cliff Foot") "cliff-foot" "a short name is unchanged"
              let long = startOf "The Long Grey Shingle Beach Beneath The Weeping Cliffs Of Morrow"
              Expect.equal long "the-long-grey-shingle-beach-beneath-the" "cut to 40, no trailing hyphen"
              Expect.equal (startOf "北の森") "start" "no ASCII letters: the fallback"
          }

          test "a sheet wears one body armour and one shield at most (#86)" {
              let withGear gear =
                  { Fixture.bram with
                      Gear = Fixture.bram.Gear @ gear }

              let refusedFor spec =
                  Expect.wantError
                      (Setup.opening
                          { Fixture.opening with
                              Party = [ spec ] })
                      "refused"

              let plate =
                  { Name = "Plate"
                    Kind = Armor "plate-armor"
                    Count = 1
                    Equip = true }
                  : Setup.GearSpec

              Expect.exists (refusedFor (withGear [ plate ])) (fun error -> error.Contains "body armour") "two suits"

              let shield =
                  { Name = "Buckler"
                    Kind = Armor "shield"
                    Count = 1
                    Equip = true }
                  : Setup.GearSpec

              Expect.exists (refusedFor (withGear [ shield ])) (fun error -> error.Contains "shield") "two shields"

              let spare =
                  Setup.opening
                      { Fixture.opening with
                          Party = [ withGear [ { plate with Equip = false } ] ] }

              Expect.isOk spare "a spare suit carried, not worn, is fine"
          }

          test "a PC at 0 HP goes down and unconscious; an NPC dies" {
              let events = Harm.damage (mira' world) 9 Bludgeoning "fall"
              Expect.contains events (LifeChanged(miraId, Down)) ""
              Expect.contains events (ConditionAdded(miraId, Unconscious, None)) ""
              let events = Harm.damage (wolf world) 11 Slashing "sword"
              Expect.contains events (LifeChanged(CharacterId "wolf", Dead)) ""
          }

          test "going down adds Prone with Unconscious, once; waking leaves the PC Prone (#88)" {
              // SRD 5.2.1 Unconscious: "Inert. You have the Incapacitated and Prone conditions ... When this condition
              // ends, you remain Prone."
              let events = Harm.damage (mira' world) 9 Bludgeoning "fall"
              Expect.contains events (ConditionAdded(miraId, Prone, None)) "Prone with Unconscious"

              let alreadyProne =
                  { mira' world with
                      Conditions = Map [ Prone, None ] }

              let events = Harm.damage alreadyProne 9 Bludgeoning "rocks"

              Expect.isFalse
                  (events
                   |> List.exists (function
                       | ConditionAdded(_, Prone, _) -> true
                       | _ -> false))
                  "not twice"

              // A fall that downs her: one Prone, not two.
              match decide [ 6 ] world (Fall(miraId, 20, "off the wall")) with
              | Ok events ->
                  Expect.contains events (LifeChanged(miraId, Down)) "down"

                  Expect.equal
                      (events
                       |> List.filter (function
                           | ConditionAdded(_, Prone, _) -> true
                           | _ -> false))
                          .Length
                      1
                      "one Prone"
              | other -> failtestf "%A" other

              let down = Evolve.fold world (Harm.damage (mira' world) 9 Bludgeoning "fall")
              let healed = Evolve.fold down (Harm.heal (mira' down) 3)
              Expect.isTrue ((mira' healed).Conditions.ContainsKey Prone) "still Prone after waking"

              // A PC knocked out (not down) is Prone too.
              let knocked = Expect.wantOk (decide [ 1 ] world (AddCondition(miraId, Unconscious, Some 10))) "accepted"
              Expect.contains knocked (ConditionAdded(miraId, Prone, None)) "Prone with Unconscious"
          }

          test "a rest stands up a Prone member who is awake (#88)" {
              let down =
                  Evolve.fold
                      world
                      (Harm.damage (mira' world) 9 Bludgeoning "fall" @ [ DeathSaveRolled(miraId, DeathSaves.stable) ]) // stable: a rest wakes her (#26)

              let rested = Evolve.fold down (Rest.rest (Rng.fixedRolls [ 1 ]) down ShortRest)
              Expect.equal (mira' rested).Life Alive "awake"
              Expect.isFalse ((mira' rested).Conditions.ContainsKey Prone) "on her feet"
          }

          test "Healed records what was restored, not the roll (#88)" {
              let hurt = Evolve.fold world (Harm.damage (mira' world) 2 Slashing "cut") // 7 of 9

              match Harm.heal (mira' hurt) 7 with
              | Healed(_, amount, hp) :: _ ->
                  Expect.equal amount 2 "only 2 were missing"
                  Expect.equal hp.Current 9 "full"
              | other -> failtestf "%A" other
          }

          test "removing Exhaustion at level 0 changes nothing and emits nothing (#88)" {
              Expect.equal (decide [ 1 ] world (AddExhaustion(miraId, -1))) (Ok []) "no-op"
          }

          test "party level: the average of the living, rounded down (#88)" {
              // SRD 5.2.1 "Round Down": "Whenever you divide or multiply a number in the game, round down if you end up
              // with a fraction, even if the fraction is one-half or greater."
              let withLevels miraLevel bramLevel (miraLife: Life) =
                  { world with
                      Characters =
                          world.Characters
                              .Add(
                                  miraId,
                                  { mira' world with
                                      Level = miraLevel
                                      Life = miraLife }
                              )
                              .Add(bramId, { bram' world with Level = bramLevel }) }

              Expect.equal (Harm.partyLevel (withLevels 3 4 Alive)) 3 "3.5 rounds down"
              Expect.equal (Harm.partyLevel (withLevels 2 5 Alive)) 3 "3.5 rounds down"
              Expect.equal (Harm.partyLevel (withLevels 1 5 Dead)) 5 "the dead do not count"
              Expect.equal (Harm.partyLevel (withLevels 2 3 Down)) 2 "the downed still count"
          }

          test "a spent Hit Die heals at least 1 HP (#88)" {
              // SRD 5.2.1 Short Rest: "You regain Hit Points equal to the total (minimum of 1 Hit Point)."
              let frail =
                  { bram' world with
                      Abilities = { (bram' world).Abilities with Con = 6 } } // Con -2

              let withFrail =
                  { world with
                      Characters = world.Characters.Add(bramId, frail) }

              let hurt = Evolve.fold withFrail (Harm.damage frail 10 Slashing "cut") // 2 of 12
              let rested = Evolve.fold hurt (Rest.rest (Rng.fixedRolls [ 1 ]) hurt ShortRest)
              Expect.equal (bram' rested).Hp.Current 3 "1 - 2 on the die still heals 1"
          }

          test "massive damage kills a PC outright" {
              let events = Harm.damage (mira' world) 18 Bludgeoning "rockfall"
              Expect.contains events (LifeChanged(miraId, Dead)) "9 HP, 9 left over = max HP"
          }

          test "healing a downed PC brings them back" {
              let applied, _ = Decide.applyOps (ctx [ 9 ]) world [] |> fun (after, events, _) -> after, events
              let down = Evolve.fold applied (Harm.damage (mira' applied) 9 Bludgeoning "fall")
              let events = Harm.heal (mira' down) 3
              Expect.contains events (LifeChanged(miraId, Alive)) ""
              Expect.contains events (ConditionRemoved(miraId, Unconscious)) ""
          }

          test "every validation error is reported at once" {
              decide [ 1 ] world (SetFact("!!!", " ")) |> rejectedWith 2

              Expect.equal
                  (decide [ 1 ] world (SetFact("Climb_Path", "a fissure")))
                  (Ok [ FactSet("climb-path", "a fissure") ])
                  "normalised"
          }

          test "an old log's repeated lore is held once (#394)" {
              let told = [ LoreAdded "a"; LoreAdded "b"; LoreAdded "a" ]
              Expect.equal (Evolve.fold { world with Lore = [] } told).Lore [ "a"; "b" ] "in the order first told"
          }

          test "a character attacked this page cannot also take hazard damage" {
              let attacked =
                  { ctx [ 5 ] with
                      AttackedThisPage = Set [ CharacterId "wolf" ]
                      Denials = None
                      MayStopFighting = Set.empty
                      RoundPage = false
                      Budget = Decide.Budget.Unchecked }

              Decide.decide attacked world (Damage(CharacterId "wolf", "rocks", Nuisance, Bludgeoning))
              |> rejectedWith 1
          }

          test "hazard damage rolls the SRD tier" {
              match decide [ 7 ] world (Damage(miraId, "needle", Nuisance, Poison)) with
              | Ok(Damaged(_, 7, Poison, _, hp) :: _) -> Expect.equal hp.Current 2 "9 - 7"
              | other -> failtestf "%A" other
          }

          test "a fall rolls the SRD's 1d6 per 10 feet and leaves the creature Prone; under 10 feet does nothing" {
              match decide [ 3; 4 ] world (Fall(miraId, 25, "slid down the scree")) with
              | Ok [ Damaged(_, 7, Bludgeoning, _, hp); ConditionAdded(_, Prone, None); DamageRolled(OfHazard _, dice) ] ->
                  Expect.equal hp.Current 2 "9 - (3 + 4)"

                  Expect.equal
                      dice
                      [ { Sides = 6
                          Faces = [ 3; 4 ]
                          Modifier = 0
                          From = None } ]
                      "the dice are kept"
              | other -> failtestf "25 feet: %A" other

              match decide [ 6 ] world (Fall(miraId, 8, "tripped off a step")) with
              | Ok [] -> ()
              | other -> failtestf "8 feet: %A" other

              decide [ 1 ] world (Fall(miraId, -5, "upward")) |> rejectedWith 1
          }

          test "a fall that kills does not also add Prone" {
              // 9 HP Mira: 60 feet is 6d6; sixes give 36, overflow 27 >= max HP 9: dead outright.
              match decide [ 6 ] world (Fall(miraId, 60, "off the cliff")) with
              | Ok events ->
                  Expect.contains events (LifeChanged(miraId, Dead)) "dead"

                  Expect.isFalse
                      (events
                       |> List.exists (function
                           | ConditionAdded(_, Prone, _) -> true
                           | _ -> false))
                      "no Prone"
              | other -> failtestf "%A" other
          }

          test "the party never splits" {
              decide [ 1 ] world (MoveCharacter(miraId, Place "ledge-cave")) |> rejectedWith 1
          }

          test "somebody sent to where they already stand goes nowhere (#492)" {
              let stay = MoveCharacter(CharacterId "old-tam", Place "here")
              Expect.equal (decide [ 1 ] world stay) (Ok []) "nothing to tell"
          }

          test "the dead feel nothing about the party any more (#488)" {
              let tam = CharacterId "old-tam"

              let dead =
                  { world with
                      Characters =
                          world.Characters.Add(
                              tam,
                              { world.Characters[tam] with
                                  Life = Dead }
                          ) }

              for attitude in [ Friendly; Indifferent; Hostile ] |> List.except [ dead.Characters[tam].Attitude ] do
                  decide [ 1 ] dead (SetAttitude(tam, attitude)) |> rejectedWith 1
          }

          test "the party moves together along exits" {
              let moved, events = apply world [ MoveParty(LocationId "ledge-cave") ]
              Expect.equal moved.PartyLocation (LocationId "ledge-cave") ""
              Expect.equal (mira' moved).Location moved.PartyLocation ""
              Expect.equal (bram' moved).Location moved.PartyLocation ""
              Expect.equal events [ PartyMoved(LocationId "ledge-cave", [ miraId; bramId ]) ] ""
          }

          test "an unconnected place is out of reach" {
              let withIsle, _ =
                  apply
                      world
                      [ CreateLocation
                            { Name = "Far Isle"
                              Description = "d"
                              Visual = "v"
                              ConnectTo = None
                              WayThere = ""
                              WayBack = ""
                              PartyEntersNow = false } ]

              decide [ 1 ] withIsle (MoveParty(LocationId "far-isle")) |> rejectedWith 1
          }

          test "the party enters a new place only by a route from where it is (#83)" {
              let place name connectTo enters =
                  CreateLocation
                      { Name = name
                        Description = "d"
                        Visual = "v"
                        ConnectTo = connectTo |> Option.map Place
                        WayThere = "on"
                        WayBack = "back"
                        PartyEntersNow = enters }

              let built, _ =
                  apply world [ place "Far Isle" None false; place "Upper Ledge" (Some "ledge-cave") false ]

              decide [ 1 ] built (place "Isle Hut" (Some "far-isle") true) |> rejectedWith 1
              Expect.isOk (decide [ 1 ] built (place "Isle Hut" (Some "far-isle") false)) "made, but not entered"
              Expect.isOk (decide [ 1 ] built (place "Rock Pool" (Some "here") true)) "beside the party"
              let entered, _ = apply built [ place "Gull Nest" (Some "upper-ledge") true ]
              Expect.equal entered.PartyLocation (LocationId "gull-nest") "two hops away, by exits"
          }

          test "a place that is already there is not made again: the party goes to the one there is (#368)" {
              let place name connectTo enters =
                  CreateLocation
                      { Name = name
                        Description = "told again"
                        Visual = "v"
                        ConnectTo = connectTo |> Option.map Place
                        WayThere = "on"
                        WayBack = "back"
                        PartyEntersNow = enters }

              let cave = LocationId "ledge-cave"
              let entered, events = apply world [ place "The Ledge Cave" (Some "here") true ]
              Expect.equal entered.PartyLocation cave "the party is in the cave there is"
              Expect.equal events [ PartyMoved(cave, world.Party) ] "no second cave, and no second way to it"

              let named, events = apply world [ place "Ledge cave" (Some "here") false ]
              Expect.equal (named, events) (world, []) "only named again: nothing changes"

              // The arc's cast is matched by the same rule (#426, #484).
              let entry: CastEntry =
                  { Key = CastKey "k1"
                    Kind = CastPlace
                    Name = "The Ledge Cave"
                    Role = "where the bell is hidden"
                    Wants = None
                    Bound = None
                    Safe = false
                    Hub = None
                    Pronouns = None }

              for name in [ "The Ledge Cave"; "ledge cave" ] do
                  Expect.equal (StoryArc.namesake world { entry with Name = name }) (Some(Location cave)) name

              Expect.isNone (StoryArc.namesake world { entry with Name = "Ledge Cave 2" }) "numbers count"

              let here = world.Locations[world.PartyLocation]
              let stayed, events = apply world [ place here.Name (Some "here") true ]
              Expect.equal (stayed, events) (world, []) "the party's own place: it is there already"

              let far, _ = apply world [ place "Far Isle" None false ]
              let joined, _ = apply far [ place "Far Isle" (Some "here") true ]

              Expect.equal
                  joined.PartyLocation
                  (LocationId "far-isle")
                  "a known place with no way to it gets the way told"

              Expect.equal joined.Locations.Count far.Locations.Count "and is not made twice"

              decide [ 1 ] far (place "Far Isle" None true) |> rejectedWith 1

              let second, _ = apply world [ place "Ledge Cave 2" (Some "here") false ]
              Expect.isTrue (second.Locations.ContainsKey(LocationId "ledge-cave-2")) "a numbered name is another place"
          }

          test "the inside or the edge of a place is that place, here or next door (#560)" {
              let place name connectTo enters =
                  CreateLocation
                      { Name = name
                        Description = "told"
                        Visual = "v"
                        ConnectTo = Some(Place connectTo)
                        WayThere = "in"
                        WayBack = "out"
                        PartyEntersNow = enters }

              let gull = LocationId "the-gull"
              let outside, _ = apply world [ place "The Gull" "here" false ]

              for name in [ "The Gull Interior"; "Inside the Gull" ] do
                  let _, events = apply outside [ place name "here" true ]
                  Expect.equal events [ PartyMoved(gull, world.Party) ] $"next door: {name}"

              let inside, _ = apply outside [ MoveParty gull ]

              let stayed, events = apply inside [ place "The Gull Interior" "here" true ]
              Expect.equal (stayed, events) (inside, []) "in it already"

              for name in [ "Gull doorway"; "Entrance to the Gull"; "Edge of the Gull" ] do
                  let _, events = apply inside [ place name "here" true ]
                  Expect.isEmpty events $"where they stand: {name}"

                  let made, _ = apply outside [ place name "here" true ]
                  Expect.isFalse (outside.Locations.ContainsKey made.PartyLocation) $"next door it is not sure: {name}"

              // A saved story may hold both: then it is itself.
              let own = LocationId "the-gull-interior"

              let interior =
                  { inside.Locations[gull] with
                      Id = own
                      Name = "The Gull Interior"
                      Exits =
                          [ { To = gull
                              Label = "out"
                              Tags = Set.empty } ] }

              let both =
                  { inside with
                      Locations = inside.Locations |> Map.add own interior }

              let entered, _ = apply both [ AddExit(gull, own, "in"); place "The Gull Interior" "here" true ]

              Expect.equal entered.PartyLocation own "made before this rule"

              for name in
                  [ "The Gull Cellar"
                    "The Gull Threshold"
                    "Gull Alley Entrance"
                    "Interior"
                    "The Gull" + " 2 Interior" ] do
                  let made, _ = apply inside [ place name "here" true ]
                  Expect.isFalse (inside.Locations.ContainsKey made.PartyLocation) $"its own place: {name}"

              let far, _ = apply inside [ place "The Yard" "here" true; place "The Lane" "here" true ]
              let made, _ = apply far [ place "The Gull Interior" "here" true ]
              Expect.isFalse (far.Locations.ContainsKey made.PartyLocation) "two places off, it is not taken for it"
          }

          test "a new place is asked about only when it is made here and not gone into (#560)" {
              let make name connectTo enters =
                  CreateLocation
                      { Name = name
                        Description = "told"
                        Visual = "v"
                        ConnectTo = connectTo
                        WayThere = "on"
                        WayBack = "back"
                        PartyEntersNow = enters }

              let here = Some(Place "here")
              let isAsked world ops op = (PartOf.asked world ops op).IsSome
              let ledger = make "Customs Ledger" here false

              Expect.isTrue (isAsked world [ ledger ] ledger) "made and not gone into"
              Expect.isTrue (isAsked world [] (make "Customs Ledger" None false)) "joined to nothing is joined to here"

              let entered = make "The Yard" here true
              Expect.isFalse (isAsked world [ entered ] entered) "gone into"
              Expect.isFalse (isAsked world [ ledger; entered ] ledger) "the page takes them on"

              let yard, _ = apply world [ entered ]
              let start = world.PartyLocation

              Expect.isFalse
                  (isAsked yard [] (make "The Lane" (Some(Place(Id.location start))) false))
                  "joined to somewhere else"

              Expect.isFalse (isAsked yard [] (make "The Yard" here false)) "there already"
              Expect.isFalse (isAsked yard [] (make "The Yard Interior" here false)) "its inside, by its name"

              let told =
                  { yard with
                      Locations =
                          yard.Locations
                          |> Map.add
                              yard.PartyLocation
                              { yard.Locations[yard.PartyLocation] with
                                  Description = "A cave mouth sits above." } }

              Expect.isFalse (isAsked told [] (make "The Cave Mouth" here false)) "told of before"
          }

          test "no place of its own: a part and a thing together are sure in both orders (#560)" {
              let odds same thing other = Some(Map [ PartOf.same, same; PartOf.thing, thing; PartOf.other, other ])
              Expect.isTrue (PartOf.isNoPlace [ odds 0.5 0.45 0.05; odds 0.92 0.0 0.08 ]) "sure"
              Expect.isFalse (PartOf.isNoPlace [ odds 0.99 0.0 0.01; odds 0.6 0.2 0.2 ]) "one order is not"
              Expect.isFalse (PartOf.isNoPlace [ odds 1.0 0.0 0.0; None ]) "odds missing"
          }

          test "two inns each have a Common Room; the far one is not taken for the near one (#368)" {
              let place name description connectTo enters =
                  CreateLocation
                      { Name = name
                        Description = description
                        Visual = "v"
                        ConnectTo = Some(Place connectTo)
                        WayThere = "on"
                        WayBack = "back"
                        PartyEntersNow = enters }

              let room = LocationId "common-room"
              let room2 = LocationId "common-room-2"

              let first, _ =
                  apply
                      world
                      [ place "The Gull" "An inn." "here" false
                        place "Common Room" "Low beams and pipe smoke." "the-gull" false
                        place "The Anchor" "Another inn." "here" true ]

              let second, _ = apply first [ place "Common Room" "Bright lamps and a fiddler." "the-anchor" true ]

              Expect.equal second.PartyLocation room2 "the Anchor's own room, not the Gull's"
              Expect.equal second.Locations[room] first.Locations[room] "and no way across the map to the first"

              let again, _ =
                  apply second [ place "The Common Room" "Lamps, and the fiddler has gone." "the-anchor" true ]

              Expect.equal again second "each inn's room is known from its own door"

              let gull, _ = apply second [ MoveParty(LocationId "the-gull") ]

              let back, _ = apply gull [ place "Common Room" "Smoke and low beams." "the-gull" true ]

              Expect.equal back.PartyLocation room "and the Gull's from the Gull"

              let far, _ = apply first [ place "Common Room" "Low beams and pipe smoke." "the-anchor" true ]

              Expect.equal far.PartyLocation room "farther off, only one told in the very same words"
          }

          test "a known place two ways off, or known by its words, is not made a second time in its land (#626)" {
              let place name description connectTo enters =
                  CreateLocation
                      { Name = name
                        Description = description
                        Visual = "v"
                        ConnectTo = Some(Place connectTo)
                        WayThere = "on"
                        WayBack = "back"
                        PartyEntersNow = enters }

              let square = Id.location world.PartyLocation
              let market = LocationId "eel-market"

              // The market and the toll house are both next door to the square; the attic is behind the toll house.
              let town, _ =
                  apply
                      world
                      [ place "Eel Market" "Wet stalls under canvas by the water. Gulls." square false
                        place "Toll House" "A brick box." square false
                        place "Attic" "Dust." "toll-house" true ]

              let twin name description connectTo enters = apply town [ place name description connectTo enters ]

              let went, events = twin "The Eel Market" "Loud and slippery." "toll-house" true
              Expect.equal went.PartyLocation market "two ways off: the party is in the one there is"
              Expect.equal events [ PartyMoved(market, world.Party) ] "with no second market, and no new way to it"

              let named, events = twin "Eel Market" "Loud and slippery." "toll-house" false
              Expect.equal (named, events) (town, []) "only named: nothing changes"

              let far, _ =
                  twin "Eel Market" "Wet stalls under canvas by the canal. The fog is thick here." "attic" true

              Expect.equal far.PartyLocation market "three ways off, begun with the same words"

              let other, _ = twin "Eel Market" "A cellar with one tank." "attic" true
              Expect.equal other.PartyLocation (LocationId "eel-market-2") "three ways off, told of otherwise: another"

              let describe text (world: World) =
                  { world with
                      Locations =
                          world.Locations
                          |> Map.add
                              market
                              { world.Locations[market] with
                                  Description = text } }

              let untold = describe "Eel Market" town
              let found, _ = apply untold [ place "Eel Market" "A cellar with one tank." "attic" true ]
              Expect.equal found.PartyLocation market "nothing told of it yet but its name"

              let region name places : Region =
                  { Name = name
                    Places = Set places
                    World = None
                    Weather = None }

              let lands =
                  { untold with
                      Regions =
                          [ region "Marsh" [ market ]
                            region "Hills" (untold.Locations |> Map.remove market |> _.Keys) ] }

              let abroad, _ =
                  apply lands [ place "Eel Market" "Wet stalls under canvas by the water. Fog." "toll-house" true ]

              Expect.equal abroad.PartyLocation (LocationId "eel-market-2") "each land may have its own"

              let locked (location: Location) =
                  { location with
                      Exits =
                          location.Exits
                          |> List.map (fun way ->
                              if way.To = market || location.Id = market then
                                  { way with Tags = Set [ "locked" ] }
                              else
                                  way) }

              let shut =
                  { town with
                      Locations = town.Locations |> Map.map (fun _ location -> locked location)
                      Shut =
                          [ { One = LocationId square
                              Other = market
                              Seen = "A locked gate."
                              Open = "An open gate."
                              Until = Opener.Held(ItemId "brass-token") } ] }

              decide [ 1 ] shut (place "Eel Market" "Loud." "toll-house" true) |> rejectedWith 1
          }

          test "new things get ids from their names, uniquely" {
              // The first Old Tam is dead, so a second may be made (a living one is refused, #55).
              let buried = Evolve.fold world [ LifeChanged(CharacterId "old-tam", Dead) ]
              let withSecond, _ = apply buried [ npc "Old Tam" None ]
              Expect.isTrue (withSecond.Characters.ContainsKey(CharacterId "old-tam-2")) "second Old Tam"
          }

          test "an NPC from a stat block gets its gear, equipped" {
              let withGuard, _ = apply world [ npc "Gate Guard" (Some "guard") ]
              let guard = withGuard.Characters[CharacterId "gate-guard"]
              Expect.equal guard.ArmorClass 16 ""
              Expect.equal (guard.Equipped.Count) 3 "chain shirt, shield, spear"
          }

          test "a thing named by an id is named in words" {
              let named name =
                  let made, _ =
                      apply
                          world
                          [ CreateItem
                                { Name = name
                                  Description = ""
                                  Category = ItemCategory.Gear
                                  SrdKey = None
                                  Worth = None
                                  Destination = Destination "here"
                                  Quantity = 1 } ]

                  (made.Items.Values |> Seq.find (fun item -> not (world.Items.ContainsKey item.Id))).Name

              Expect.equal (named "mud-stained-punt") "mud stained punt" "an id"
              Expect.equal (named "Half-burnt Letter") "Half-burnt Letter" "a name with a hyphen"
          }

          test "an item changes hands only within one place (#54)" {
              let tamId = CharacterId "old-tam"

              let gift name destination =
                  CreateItem
                      { Name = name
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination destination
                        Quantity = 1 }

              // Old Tam with a lamp and a pouch holding a coin; a mirror lies here and a bone in the cave.
              let stocked, _ =
                  apply
                      world
                      [ gift "Lamp" "old-tam"
                        gift "Pouch" "old-tam"
                        gift "Coin" "pouch"
                        gift "Mirror" "here"
                        gift "Bone" "ledge-cave" ]

              Expect.isOk (decide [ 1 ] stocked (TransferItem(ItemId "lamp", Destination "mira"))) "both here"
              Expect.isOk (decide [ 1 ] stocked (TransferItem(ItemId "mirror", Destination "mira"))) "picked up here"
              decide [ 1 ] stocked (TransferItem(ItemId "bone", Destination "mira")) |> rejectedWith 1
              decide [ 1 ] stocked (TransferItem(ItemId "mira-rope", Destination "ledge-cave")) |> rejectedWith 1

              let apart, _ = apply stocked [ MoveCharacter(tamId, Place "ledge-cave") ]
              decide [ 1 ] apart (TransferItem(ItemId "lamp", Destination "mira")) |> rejectedWith 1
              decide [ 1 ] apart (TransferItem(ItemId "coin", Destination "mira")) |> rejectedWith 1
              decide [ 1 ] apart (TransferItem(ItemId "mira-rope", Destination "old-tam")) |> rejectedWith 1
              decide [ 1 ] apart (TransferItem(ItemId "mira-rope", Destination "pouch")) |> rejectedWith 1

              Expect.isOk
                  (decide [ 1 ] apart (TransferItem(ItemId "bone", Destination "old-tam")))
                  "Tam picks up the bone"

              Expect.isOk
                  (decide [ 1 ] apart (TransferItem(ItemId "coin", Destination "ledge-cave")))
                  "Tam drops the coin"
          }

          test "a thing within reach when the page began can be taken after the party has left (#370)" {
              let gift name destination =
                  CreateItem
                      { Name = name
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination destination
                        Quantity = 1 }

              let stocked, _ =
                  apply
                      world
                      [ gift "Mirror" "here"; gift "Bone" "ledge-cave"; gift "Lamp" "old-tam"; gift "Pouch" "mira" ]

              let leave = MoveParty(LocationId "ledge-cave")
              let take item toward = TransferItem(ItemId item, Destination toward)
              let refused ops = (Decide.applyInOrder (ctx [ 4 ]) stocked ops).Rejected |> List.map _.Op

              let holderAfter ops item = (Decide.applyInOrder (ctx [ 4 ]) stocked ops).World.Items[ItemId item].Holder

              let mira = HeldBy(CharacterId "mira")
              Expect.equal (holderAfter [ leave; take "mirror" "mira" ] "mirror") mira "left, then taken"
              Expect.equal (holderAfter [ take "mirror" "mira"; leave ] "mirror") mira "taken, then left"

              Expect.equal
                  (holderAfter [ leave; take "mirror" "pouch" ] "mirror")
                  (InContainer(ItemId "pouch"))
                  "into a member's pouch"

              Expect.equal (holderAfter [ leave; take "lamp" "mira" ] "lamp") mira "given as they left"

              // Never within reach: in the cave while the party stayed, or passed on by someone who then took it away.
              Expect.equal (refused [ take "bone" "mira" ]) [ take "bone" "mira" ] "in another place"

              let away = [ MoveCharacter(CharacterId "old-tam", Place "ledge-cave"); take "lamp" "mira" ]

              Expect.equal (refused away) [ take "lamp" "mira" ] "Tam took the lamp away"

              // Only the party takes: nothing is left behind, or given to others, from afar.
              for toward in [ "old-tam"; "cliff-foot" ] do
                  Expect.equal (refused [ leave; take "mira-rope" toward ]) [ take "mira-rope" toward ] toward

              // The next page begins in the cave, so the mirror is out of reach.
              let gone, _ = apply stocked [ leave ]
              decide [ 1 ] gone (take "mirror" "mira") |> rejectedWith 1
          }

          test "a thing put by id in an older place lies in the new place the answer took the party into (#519)" {
              let make name destination =
                  CreateItem
                      { Name = name
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination destination
                        Quantity = 1 }

              let nook enters =
                  CreateLocation
                      { Name = "Guard Nook"
                        Description = "A nook."
                        Visual = "a nook in the rock"
                        ConnectTo = Some(Place "here")
                        WayThere = "round the pillar"
                        WayBack = "back"
                        PartyEntersNow = enters }

              let after start ops = Decide.applyInOrder (ctx [ 4 ]) start ops
              let lies ops = (after world ops).World.Items[ItemId "journal"].Holder
              let nookId, foot = LocationId "guard-nook", world.PartyLocation
              let inOld = make "Journal" (Id.location foot)

              Expect.equal (lies [ nook true; inOld ]) (InLocation nookId) "the place they left, by its id"
              Expect.equal (lies [ nook true; make "Journal" "ledge-cave" ]) (InLocation nookId) "a third place"
              Expect.equal (lies [ nook true; make "Journal" "here" ]) (InLocation nookId) "here, after the move"

              // Written before the move, it was found before they left.
              Expect.equal (lies [ make "Journal" "here"; nook true ]) (InLocation foot) "here, before the move"
              Expect.equal (lies [ inOld; nook true ]) (InLocation foot) "by its id, before the move"

              // They did not go in, or the place was known: its id could be written.
              Expect.equal (lies [ nook false; inOld ]) (InLocation foot) "a place made, not entered"
              Expect.equal (lies [ MoveParty(LocationId "ledge-cave"); inOld ]) (InLocation foot) "a known place"

              // Written as a new place, but it was there: the answer did not know its id either (#560).
              let inner =
                  CreateLocation
                      { Name = "Ledge Cave Interior"
                        Description = "Dark."
                        Visual = "a dark cave"
                        ConnectTo = Some(Place "here")
                        WayThere = "in"
                        WayBack = "out"
                        PartyEntersNow = true }

              let cave = LocationId "ledge-cave"
              Expect.equal (lies [ inner; inOld ]) (InLocation cave) "the inside of a place next door"
              Expect.equal (lies [ inner; MoveParty foot; inOld ]) (InLocation foot) "out again"

              // Taken on again, back or to another new place, the id says where the thing is.
              Expect.equal (lies [ nook true; inOld; MoveParty foot ]) (InLocation foot) "back again"

              // Somebody's hands and a container are no place.
              Expect.equal (lies [ nook true; make "Journal" "mira" ]) (HeldBy(CharacterId "mira")) "held"

              Expect.equal
                  (lies [ make "Box" "here"; nook true; make "Journal" "box" ])
                  (InContainer(ItemId "box"))
                  "in a box"

              // On the next page the nook has an id like any place.
              let there = (after world [ nook true ]).World

              Expect.equal
                  (after there [ inOld ]).World.Items[ItemId "journal"].Holder
                  (InLocation foot)
                  "the next page"
          }

          test "containers cannot contain themselves" {
              let withContainers, _ =
                  apply
                      world
                      [ for name in [ "Sack"; "Box" ] ->
                            CreateItem
                                { Name = name
                                  Description = ""
                                  Category = ItemCategory.Gear
                                  SrdKey = None
                                  Worth = None
                                  Destination = Destination "here"
                                  Quantity = 1 } ]

              let packed, _ = apply withContainers [ TransferItem(ItemId "sack", Destination "box") ]
              decide [ 1 ] packed (TransferItem(ItemId "box", Destination "sack")) |> rejectedWith 1
              decide [ 1 ] packed (TransferItem(ItemId "box", Destination "box")) |> rejectedWith 1
          }

          test "XP levels the party up with fixed HP" {
              let levelled, events = apply world [ for _ in 1..6 -> AwardXp("deeds", Low) ]
              Expect.equal (bram' levelled).Level 2 "300 XP"
              Expect.equal (bram' levelled).Hp.Max 20 "12 + (10/2 + 1 + 2)"
              Expect.contains events (LevelGained(bramId, 2, { Current = 20; Max = 20; Temp = 0 })) ""
          }

          test "one award can raise two levels, HP growing each time" {
              let nearLevel =
                  { world with
                      Characters = world.Characters.Add(bramId, { bram' world with Xp = 899 }) }

              let gains =
                  Xp.awardXp nearLevel Low
                  |> List.choose (function
                      | LevelGained(character, level, hp) when character = bramId -> Some(level, hp.Max)
                      | _ -> None)

              Expect.equal gains [ 2, 20; 3, 28 ] "12, +8, +8"
          }

          test "a short rest spends Hit Dice one at a time until little is missing" {
              let fighter = bram' world

              let withDice =
                  { world with
                      Characters =
                          world.Characters.Add(
                              bramId,
                              { fighter with
                                  HitDice =
                                      { fighter.HitDice with
                                          Current = 3
                                          Max = 3 } }
                          ) }

              let hurt = Evolve.fold withDice (Harm.damage (bram' withDice) 10 Slashing "cut")
              let rested = Evolve.fold hurt (Rest.rest (Rng.fixedRolls [ 1 ]) hurt ShortRest)
              Expect.equal (bram' rested).Hp.Current 8 "2 + 3 + 3, then 4 missing is under half a d10 + 1"
              Expect.equal (bram' rested).HitDice.Current 1 "two dice spent"
          }

          test "a named person already present is not created again, and the error names their id (#55)" {
              let refusal op =
                  match decide [ 1 ] world op with
                  | Error errors -> String.concat " | " errors
                  | Ok events -> failtestf "expected a refusal, got %A" events

              Expect.stringContains (refusal (npc "Old Tam" None)) "'old-tam'" "the same name"
              Expect.stringContains (refusal (npc "old tam" None)) "'old-tam'" "case does not matter"
              Expect.stringContains (refusal (npc "The Old Tam 2" None)) "'old-tam'" "nor numbers, fillers or order"

              // A party member counts too, and anyone not dead.
              Expect.stringContains (refusal (npc "Bram" None)) "'bram'" "a player character"
              Expect.isOk (decide [ 1 ] world (npc "Tamsin" None)) "a different name is fine"
          }

          test "the guard lets through kinds and crowds, the dead, and people elsewhere (#55)" {
              // "Wolf" is a kind, not a name: another wolf may come.
              Expect.isOk (decide [ 1 ] world (npc "Wolf" (Some "wolf"))) "a second wolf"
              Expect.isOk (decide [ 1 ] world (npc "Hooded Figure" None)) "a role"

              let tam = world.Characters[CharacterId "old-tam"]
              let dead = Evolve.fold world [ LifeChanged(tam.Id, Dead) ]
              Expect.isOk (decide [ 1 ] dead (npc "Old Tam" None)) "the dead are not present"

              let away =
                  Evolve.fold
                      world
                      [ CharacterMoved(
                            tam.Id,
                            world.Locations.Keys |> Seq.find (fun place -> place <> world.PartyLocation)
                        ) ]

              Expect.isOk (decide [ 1 ] away (npc "Old Tam" None)) "someone elsewhere is a different matter"
          }
          test "a new character's kit gets distinct ids for things with the same name" {
              let pip: Op =
                  CreateCharacter
                      { Name = "Pip"
                        Pronouns = None
                        Concept = "Pip"
                        Visual = "Pip"
                        Description = ""
                        StatBlock = Some "commoner"
                        Attitude = Friendly
                        Place = Place "here"
                        Carrying = [ "Rope"; "Rope" ] }

              let _, events = apply world [ pip ]

              let ids =
                  events
                  |> List.choose (function
                      | ItemCreated item when item.Name = "Rope" -> Some item.Id
                      | _ -> None)

              Expect.equal ids.Length 2 "two ropes (the stat block brings its own gear too)"
              Expect.equal (ids |> List.distinct).Length 2 "distinct"
              Expect.isFalse (ids |> List.exists world.Items.ContainsKey) "none clash with Mira's rope"
          }

          test "a new character's kit never shares the character's id, and blank kit names are refused" {
              let carrying name things : Op =
                  CreateCharacter
                      { Name = name
                        Pronouns = None
                        Concept = name
                        Visual = name
                        Description = ""
                        StatBlock = None
                        Attitude = Friendly
                        Place = Place "here"
                        Carrying = things }

              // "Rope" is free as an id in the fixture (Mira's is "mira-rope"): the character takes it.
              let after, events = apply world [ carrying "Rope" [ "Rope" ] ]
              Expect.isTrue (after.Characters.ContainsKey(CharacterId "rope")) "the character is 'rope'"

              let ropes =
                  events
                  |> List.choose (function
                      | ItemCreated item when item.Name = "Rope" -> Some(Id.item item.Id)
                      | _ -> None)

              Expect.equal ropes [ "rope-2" ] "the rope takes the next id"
              Expect.isEmpty (Invariants.check world after) "no broken invariants"

              decide [ 1 ] world (carrying "Pip" [ ""; "!!!"; "Rope" ]) |> rejectedWith 2
          }

          test "the invariants catch one id used by two kinds" {
              let item = world.Items[ItemId "mira-rope"]

              let clash =
                  { world with
                      Items = world.Items.Add(ItemId "mira", { item with Id = ItemId "mira" }) }

              Expect.isNonEmpty (Invariants.check world clash) "mira is a character and an item"
          }

          test "conditions expire when time passes" {
              let poisoned, _ = apply world [ AddCondition(miraId, Poisoned, Some 60) ]
              let later, events = apply poisoned [ AdvanceTime 61 ]
              Expect.contains events (ConditionRemoved(miraId, Poisoned)) ""
              Expect.isFalse ((mira' later).Conditions.ContainsKey Poisoned) ""
          }

          test "a downed PC stays unconscious until healed: a timed Unconscious keeps no expiry (#82)" {
              let down = Evolve.fold world (Harm.damage (mira' world) 9 Bludgeoning "fall")
              Expect.equal (mira' down).Life Down "down"

              let events = Expect.wantOk (decide [ 1 ] down (AddCondition(miraId, Unconscious, Some 10))) "accepted"
              Expect.equal events [ ConditionAdded(miraId, Unconscious, None) ] "the minutes are ignored"
              let later, _ = apply (Evolve.fold down events) [ AdvanceTime 20 ]
              Expect.equal ((mira' later).Conditions.TryFind Unconscious) (Some None) "still unconscious, no expiry"

              // A PC who is up can still be knocked out for a time (and is Prone with it, #88).
              Expect.equal
                  (Expect.wantOk (decide [ 1 ] world (AddCondition(miraId, Unconscious, Some 10))) "accepted")
                  [ ConditionAdded(miraId, Unconscious, Some(GameTime(World.minutes world.Clock + 10)))
                    ConditionAdded(miraId, Prone, None) ]
                  "timed when up"
          }

          test "a timed Unconscious on a downed PC (old state) never expires, and a rest removes it once (#82)" {
              let down =
                  Evolve.fold
                      world
                      (Harm.damage (mira' world) 9 Bludgeoning "fall" @ [ DeathSaveRolled(miraId, DeathSaves.stable) ]) // stable: a rest wakes her (#26)

              let timed =
                  Evolve.fold
                      down
                      [ ConditionAdded(miraId, Unconscious, Some(GameTime(World.minutes down.Clock + 10))) ]

              Expect.isNonEmpty (Invariants.check world timed) "the invariant catches it"

              let advanced = Clock.advanceTime timed 20
              Expect.isFalse (advanced |> List.contains (ConditionRemoved(miraId, Unconscious))) "no expiry while down"

              for kind in [ ShortRest; LongRest ] do
                  let rested = Rest.rest (Rng.fixedRolls [ 3 ]) timed kind
                  Expect.equal (List.distinct rested) rested $"{kind}: no event twice"

                  Expect.equal
                      (rested |> List.filter ((=) (ConditionRemoved(miraId, Unconscious))) |> List.length)
                      1
                      $"{kind}: woken once"
          }

          test "a downed PC cannot stand up: RemoveCondition Prone is refused until healed (#94)" {
              let down = Evolve.fold world (Harm.damage (mira' world) 9 Bludgeoning "fall")

              match decide [ 1 ] down (RemoveCondition(miraId, Prone)) with
              | Error [ message ] -> Expect.stringContains message "stays Prone" "a clear reason"
              | other -> failtestf "expected one rejection, got %A" other

              // Healed, she is awake and may stand (waking leaves her Prone).
              let healed = Evolve.fold down (Harm.heal (mira' down) 3)
              Expect.isOk (decide [ 1 ] healed (RemoveCondition(miraId, Prone))) "standing up once awake"

              // An awake Prone PC was never blocked.
              let prone =
                  { mira' world with
                      Conditions = Map [ Prone, None ] }

              let proneWorld =
                  { world with
                      Characters = world.Characters.Add(miraId, prone) }

              Expect.isOk (decide [ 1 ] proneWorld (RemoveCondition(miraId, Prone))) "awake and Prone"
          }

          test "the invariants: Down implies Unconscious until healed (#82)" {
              let down = Evolve.fold world (Harm.damage (mira' world) 9 Bludgeoning "fall")
              Expect.isEmpty (Invariants.check world down) "a real down is fine"
              let awake = Evolve.fold down [ ConditionRemoved(miraId, Unconscious) ]
              Expect.isNonEmpty (Invariants.check world awake) "down but not unconscious"
          }

          test "a timed Prone from before the fall does not expire while down (#94, review)" {
              let tripped =
                  Evolve.fold world [ ConditionAdded(miraId, Prone, Some(GameTime(World.minutes world.Clock + 1))) ]

              let down = Evolve.fold tripped (Harm.damage (mira' tripped) 9 Bludgeoning "fall")
              Expect.isEmpty (Invariants.check world down) "down and Prone"

              let advanced = Clock.advanceTime down 5
              Expect.isFalse (advanced |> List.contains (ConditionRemoved(miraId, Prone))) "no expiry while down"
              Expect.isEmpty (Invariants.check world (Evolve.fold down advanced)) "still Prone"
          }

          test "the invariants: Down implies Prone (#94)" {
              let down = Evolve.fold world (Harm.damage (mira' world) 9 Bludgeoning "fall")
              Expect.isEmpty (Invariants.check world down) "a real down is Prone"
              let standing = Evolve.fold down [ ConditionRemoved(miraId, Prone) ]
              Expect.isNonEmpty (Invariants.check world standing) "down but not Prone"
          }

          test "going down makes a timed Prone untimed, so it cannot run out while down (#99 skirmish)" {
              let until = GameTime(World.minutes world.Clock + 1)

              let shoved =
                  { mira' world with
                      Conditions = Map [ Prone, Some until ] }

              let shovedWorld =
                  { world with
                      Characters = world.Characters.Add(miraId, shoved) }

              let events = Harm.damage shoved 9 Piercing "a bite"
              Expect.contains events (ConditionAdded(miraId, Prone, None)) "Prone with no end"
              let down = Evolve.fold shovedWorld events
              Expect.equal (mira' down).Conditions[Prone] None "untimed"
              Expect.isEmpty (Invariants.check shovedWorld down) "sound"
          }

          test "a long rest restores HP and lasts until morning" {
              let hurt = Evolve.fold world (Harm.damage (bram' world) 5 Slashing "cut")
              let before = World.minutes hurt.Clock
              let events = Rest.rest (Rng.fixedRolls [ 1 ]) hurt LongRest
              Expect.isFalse (events |> List.exists _.IsHealingRolled) "a long rest rolls no healing dice"
              let rested = Evolve.fold hurt events
              Expect.equal (bram' rested).Hp.Current 12 ""
              Expect.equal (World.minutes rested.Clock) (before + 480 + 260) "eight hours end at 01:40; up at 06:00"
          }

          test "a short rest spends Hit Dice" {
              let hurt = Evolve.fold world (Harm.damage (bram' world) 8 Slashing "cut")
              let rested = Evolve.fold hurt (Rest.rest (Rng.fixedRolls [ 6 ]) hurt ShortRest)
              Expect.equal (bram' rested).Hp.Current 12 "4 + 6 + 2, capped at 12"
              Expect.equal (bram' rested).HitDice.Current 0 ""
          }

          test "equipment changes recompute AC; a shield replaces a shield" {
              let fighter = bram' world
              let shield = fighter.Equipped |> Seq.find (fun item -> world.Items[item].Kind = Armor "shield")
              let unequipped, _ = apply world [ Unequip(bramId, shield) ]
              Expect.equal (bram' unequipped).ArmorClass 16 ""
              let reequipped, _ = apply unequipped [ Equip(bramId, shield) ]
              Expect.equal (bram' reequipped).ArmorClass 18 ""
          }

          test "giving away an equipped item unequips it" {
              let fighter = bram' world
              let shield = fighter.Equipped |> Seq.find (fun item -> world.Items[item].Kind = Armor "shield")
              let given, _ = apply world [ TransferItem(shield, Destination "mira") ]
              Expect.isFalse ((bram' given).Equipped.Contains shield) ""
              Expect.equal (bram' given).ArmorClass 16 ""
          }

          test "destroying an equipped shield recomputes AC" {
              let shield = ItemId "bram-shield"
              Expect.isTrue ((bram' world).Equipped.Contains shield) "the fixture's shield is equipped"
              let smashed, _ = apply world [ DestroyItem(shield, "split by an axe") ]
              Expect.isFalse ((bram' smashed).Equipped.Contains shield) "unequipped"
              Expect.equal (bram' smashed).ArmorClass 16 "chain mail alone"
              Expect.isEmpty (Invariants.check world smashed) "no broken invariants"
          }

          test "destroying a container leaves its contents with the container's holder" {
              let sack: Op =
                  CreateItem
                      { Name = "Sack"
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "mira"
                        Quantity = 1 }

              let packed, _ = apply world [ sack; TransferItem(ItemId "mira-rope", Destination "sack") ]

              Expect.equal
                  packed.Items[ItemId "mira-rope"].Holder
                  (InContainer(ItemId "sack"))
                  "the rope is in the sack"

              let burst, _ = apply packed [ DestroyItem(ItemId "sack", "torn open") ]
              Expect.equal burst.Items[ItemId "mira-rope"].Holder (HeldBy miraId) "the rope falls to Mira"

              Expect.isOk
                  (decide [ 1 ] burst (TransferItem(ItemId "mira-rope", Destination "bram")))
                  "the rope can still be used"

              Expect.isEmpty (Invariants.check world burst) "no broken invariants"
          }

          test "the reserved tag 'destroyed' cannot be set on an item" {
              decide [ 1 ] world (SetTag(Item(ItemId "mira-rope"), "destroyed")) |> rejectedWith 1
              decide [ 1 ] world (SetTag(Item(ItemId "mira-rope"), "Destroyed")) |> rejectedWith 1
              Expect.isOk (decide [ 1 ] world (SetTag(Location(LocationId "ledge-cave"), "destroyed"))) "a place may be"
          }

          test "the invariants catch a PC whose AC is out of date" {
              let stale =
                  { world with
                      Characters = world.Characters.Add(bramId, { bram' world with ArmorClass = 99 }) }

              Expect.isNonEmpty (Invariants.check world stale) "stale AC"
          }

          test "mechanics: an attack's damage is applied once, and angers the target" {
              let action =
                  { Actor = bramId
                    Intent = "Bram strikes the wolf"
                    Kind = Attack(CharacterId "wolf", None) }

              let unarmed = Mechanics.run (Rng.fixedRolls [ 15 ]) world [ action ]

              let shieldBash =
                  { action with
                      Kind = Attack(CharacterId "wolf", Some(ItemId "bram-shield")) }

              let bashed = Mechanics.run (Rng.fixedRolls [ 15; 2 ]) world [ shieldBash ]
              // Improvised (SRD): Str +3, no proficiency, 1d4 + 3 bludgeoning: 2 + 3 = 5.
              match bashed.Rolls with
              | [ Attacked(_, _, "Shield", roll, _, true, false, 5) ] -> Expect.equal roll.Modifier 3 "no proficiency"
              | other -> failtestf "shield bash: %A" other

              Expect.equal (unarmed.World.Characters[CharacterId "wolf"]).Hp.Current 7 "unarmed: 11 - (1 + Str 3)"
              Expect.equal (unarmed.World.Characters[CharacterId "wolf"]).Attitude Hostile ""
              Expect.isTrue (unarmed.Attacked.Contains(CharacterId "wolf")) ""
          }

          test "a stable downed PC wakes with 1 HP on a short rest, then spends Hit Dice" {
              let down =
                  Evolve.fold
                      world
                      (Harm.damage (mira' world) 9 Bludgeoning "fall" @ [ DeathSaveRolled(miraId, DeathSaves.stable) ]) // stable: a rest wakes her (#26)

              Expect.equal (mira' down).Life Down ""
              let rested = Evolve.fold down (Rest.rest (Rng.fixedRolls [ 3 ]) down ShortRest)
              Expect.equal (mira' rested).Life Alive ""
              Expect.isFalse ((mira' rested).Conditions.ContainsKey Unconscious) ""
              Expect.equal (mira' rested).Hp.Current 5 "1 + (3 + Con 1)"
          }

          test "mechanics: an attack forced onto a bystander is refused" {
              // "attack the wolf" with no wolf: the id enum lands on Old Tam, who is not hostile and not named.
              let action =
                  { Actor = bramId
                    Intent = "Bram charges the wolf"
                    Kind = Attack(CharacterId "old-tam", None) }

              let outcome = Mechanics.run (Rng.fixedRolls [ 15 ]) world [ action ]

              match outcome.Rolls with
              | [ Refused _ ] -> Expect.equal (outcome.World.Characters[CharacterId "old-tam"]).Hp.Current 4 "unhurt"
              | other -> failtestf "%A" other

              let named =
                  { action with
                      Intent = "Bram punches Old Tam" }

              match (Mechanics.run (Rng.fixedRolls [ 15 ]) world [ named ]).Rolls with
              | [ Attacked _ ] -> ()
              | other -> failtestf "naming him allows it: %A" other
          }

          test "a refused blow tells what was aimed at, never somebody whom the words do not name" {
              let tam = CharacterId "old-tam"

              let away =
                  Evolve.fold
                      world
                      [ LocationCreated
                            { world.Locations[world.PartyLocation] with
                                Id = LocationId "far-shed"
                                Exits = [] }
                        CharacterMoved(tam, LocationId "far-shed") ]

              let reason current intent =
                  let blow =
                      { Actor = bramId
                        Intent = intent
                        Kind = Attack(tam, None) }

                  match (Mechanics.run (Rng.fixedRolls [ 15 ]) current [ blow ]).Rolls with
                  | [ Refused(_, reason) ] -> reason
                  | other -> failtestf "%A" other

              let dead = Evolve.fold world [ LifeChanged(tam, Dead) ]

              for current in [ world; away; dead ] do
                  Expect.equal
                      (reason current "Bram hacks at the roots")
                      "no attack is made: nobody here is its target (Bram hacks at the roots)"
                      "Old Tam was not aimed at"

              Expect.equal (reason away "Bram punches Old Tam") "Old Tam is not here" "he was"
              Expect.equal (reason dead "Bram punches Old Tam") "Old Tam is already dead" "and here"
          }

          test "a destroyed weapon gives no attack line, and an attack with it is refused (#84)" {
              let sword = ItemId "bram-longsword"
              let rope = ItemId "mira-rope"
              let broken, _ = apply world [ DestroyItem(sword, "snapped"); DestroyItem(rope, "burned") ]
              Expect.equal broken.Items[sword].Holder (HeldBy bramId) "the remains are still in hand"

              Expect.equal
                  (Sheet.attackWith broken (bram' broken) (Some sword)).Name
                  "Unarmed Strike"
                  "not the longsword"

              Expect.equal
                  (Sheet.attackWith broken (mira' broken) (Some rope)).Name
                  "Unarmed Strike"
                  "not an improvised rope"

              let swing =
                  { Actor = bramId
                    Intent = "Bram swings his sword at the wolf"
                    Kind = Attack(CharacterId "wolf", Some sword) }

              let outcome = Mechanics.run (Rng.fixedRolls [ 15; 5 ]) broken [ swing ]

              match outcome.Rolls with
              | [ Refused _ ] -> Expect.equal (outcome.World.Characters[CharacterId "wolf"]).Hp.Current 11 "unhurt"
              | other -> failtestf "%A" other
          }

          test "mechanics: a downed character cannot act" {
              let down = Evolve.fold world (Harm.damage (mira' world) 9 Bludgeoning "fall")

              let outcome =
                  Mechanics.run
                      (Rng.fixedRolls [ 10 ])
                      down
                      [ { Actor = miraId
                          Intent = "Mira sneaks"
                          Kind = NoRoll "sneaking" } ]

              match outcome.Rolls with
              | [ Refused _ ] -> ()
              | other -> failtestf "%A" other
          }

          test "mechanics: a rest given to a downed character still rests the party" {
              // Heldout gate, 9 Dec (compass s2 p11): "We sleep in the lee of the cliff" put the LongRest on the
              // downed Mira; it was refused and the party never slept.
              let down =
                  Evolve.fold
                      world
                      (Harm.damage (mira' world) 9 Bludgeoning "fall" @ [ DeathSaveRolled(miraId, DeathSaves.stable) ]) // stable: a rest wakes her (#26)

              let sleep =
                  { Actor = miraId
                    Intent = "Mira sleeps"
                    Kind = TakeRest LongRest }

              let outcome = Mechanics.run (Rng.fixedRolls [ 10 ]) down [ sleep ]

              match outcome.Rolls with
              | [ Unrolled _ ] -> ()
              | other -> failtestf "%A" other

              Expect.isTrue outcome.Rested ""
              Expect.equal (mira' outcome.World).Life Alive "woken by the night's sleep"
              Expect.equal (mira' outcome.World).Hp.Current 1 "no long rest for one at 0 (#587)"
          }

          test "mechanics: the dead do not rest" {
              let dead = Evolve.fold world [ LifeChanged(miraId, Dead) ]

              let outcome =
                  Mechanics.run
                      (Rng.fixedRolls [ 10 ])
                      dead
                      [ { Actor = miraId
                          Intent = "Mira rests"
                          Kind = TakeRest ShortRest } ]

              match outcome.Rolls with
              | [ Refused _ ] -> Expect.isFalse outcome.Rested ""
              | other -> failtestf "%A" other
          } ]

[<Tests>]
let nameCueTests =
    let names name text = Cues.namesSomeone name (Slug.ofName name) text

    testList
        "name cues and minted ids (#157)"
        [ test "a shared common word does not name someone: 'the old tree' is not Old Tam" {
              Expect.isFalse (names "Old Tam" "Mira climbs the old tree") "old tree"
              Expect.isFalse (names "Old Tam" "Bram stares at the young oak by the old mill") "old mill"
              Expect.isFalse (names "Young Pell" "Mira watches the young heron") "young"
          }

          test "the distinctive word, or the whole name, still names them" {
              Expect.isTrue (names "Old Tam" "Mira asks Tam about the nets") "Tam"
              Expect.isTrue (names "Old Tam" "Mira asks Old Tam about the nets") "Old Tam"
              Expect.isTrue (names "Old Tam" "Mira asks old tam about the nets") "any case"
              Expect.isTrue (names "Old Tam" "Mira thanks tam's wife") "Tam's is still Tam"
              Expect.isTrue (names "Old Man Kaelen" "Mira greets Kaelen") "last word"
              Expect.isTrue (names "The Chapel Keeper" "Ysolde asks the keeper about the bell") "keeper"
              Expect.isTrue (names "Customs Guard" "We try to calm the guards") "plural"
          }

          test "a name made only of common words is still named by them" {
              Expect.isTrue (names "Old One" "Mira bows to the old one") "one name, two words"
              Expect.isTrue (names "Old" "Mira bows to Old") "a lone common word"
          }

          test "an entity named Here never gets the id 'here'" {
              Expect.equal (Slug.unique (fun _ -> false) "here") "here-2" "reserved"
              Expect.equal (Slug.unique ((=) "here-2") "here") "here-3" "next free"
              Expect.equal (Slug.unique (fun _ -> false) "heresy") "heresy" "a near miss is free"
              Expect.equal (Slug.unique (fun _ -> false) "here-be-dragons") "here-be-dragons" "so is a longer name"

              let built, _ = apply world [ npc "Here" None ]
              Expect.isFalse (built.Characters.ContainsKey(CharacterId "here")) "no character 'here'"
              Expect.isTrue (built.Characters.ContainsKey(CharacterId "here-2")) "here-2 instead"
          } ]
