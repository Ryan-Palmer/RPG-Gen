/// Combat state as a fold over its events (#95, docs/combat-rounds.md §4): the fight lives only in the log, so a
/// replay, a tear-out and a fork taken mid-fight all give the same world.
module RPGGen.Core.Tests.CombatTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private tamId = CharacterId "old-tam"

let private combatant id side initiative zone =
    { Id = id
      Side = side
      Initiative = initiative
      Zone = zone }

let private fight =
    { Round = 1
      Order = [ combatant miraId PartySide 18 None; combatant wolfId FoeSide 12 (Some Near) ]
      Timers = []
      StartedOnPage = 3
      Fled = None
      Edges = None }

let private combatOf (world: World) = world.Combat |> Option.defaultWith (fun () -> failtest "a fight is in progress")

let private orderOf (world: World) = (combatOf world).Order |> List.map _.Id

/// A page holding `events` (the rest is irrelevant to the fold).
let private page number events : Page =
    { Number = number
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
      Events = events
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

// ---------- generators: combat events over the fixture's people (and one who does not exist) ----------

let private ids = [ miraId; bramId; wolfId; tamId; CharacterId "ghost" ]

let private genCombatant =
    gen {
        let! id = Gen.elements ids
        let! side = Gen.elements [ PartySide; FoeSide ]
        let! initiative = Gen.choose (1, 25)
        let! zone = Gen.elements [ None; Some Close; Some Near; Some Far ]
        return combatant id side initiative zone
    }

let private genTally =
    gen {
        let! successes = Gen.choose (0, 3)
        let! failures = Gen.choose (0, 3)

        return
            { Successes = successes
              Failures = failures }
    }

let private genTimer =
    gen {
        let! who = Gen.elements ids
        let! condition = Gen.elements [ Prone; Stunned; Grappled; Frightened ]
        let! ends = Gen.choose (1, 12)

        return
            { Who = who
              Condition = condition
              EndsAfterRound = ends }
    }

let private genCombat =
    gen {
        let! round = Gen.choose (1, 6)
        let! order = Gen.choose (0, 4) |> Gen.bind (fun count -> Gen.listOfLength count genCombatant)
        let! timers = Gen.choose (0, 2) |> Gen.bind (fun count -> Gen.listOfLength count genTimer)
        let! started = Gen.choose (1, 20)

        return
            { Round = round
              Order = order
              Timers = timers
              StartedOnPage = started
              Fled = None
              Edges = None }
    }

let private genEvent =
    let who = Gen.elements ids

    Gen.frequency
        [ 2, genCombat |> Gen.map FightBegan
          3, Gen.choose (1, 10) |> Gen.map RoundBegan
          3, genCombatant |> Gen.map CombatantJoined
          2,
          Gen.map2
              (fun id how -> CombatantLeft(id, how))
              who
              (Gen.elements [ LeftHow.Fled; LeftHow.Yielded; LeftHow.Paid ])
          2, Gen.map2 (fun id zone -> ZoneChanged(id, zone)) who (Gen.elements [ Close; Near; Far ])
          2, genTimer |> Gen.map RoundTimerSet
          2, genTimer |> Gen.map (fun timer -> RoundTimerCleared(timer.Who, timer.Condition))
          3, Gen.map2 (fun id tally -> DeathSaveRolled(id, tally)) who genTally
          2, Gen.map2 (fun id life -> LifeChanged(id, life)) who (Gen.elements [ Alive; Down; Dead ])
          1,
          Gen.elements [ FightEnd.Won; FightEnd.Fled; FightEnd.Surrendered; FightEnd.PartyFell; FightEnd.BoughtOff ]
          |> Gen.map FightEnded ]

/// A log after the fixture's setup page: 1-6 pages of combat events, the cuts between pages anywhere.
let private genPages =
    gen {
        let! count = Gen.choose (1, 6)

        let! pages =
            Gen.listOfLength count (Gen.choose (0, 6) |> Gen.bind (fun length -> Gen.listOfLength length genEvent))

        return page 0 setupEvents :: (pages |> List.mapi (fun index events -> page (index + 1) events))
    }

type private CombatArb =
    static member Pages() = Arb.fromGen genPages

let private config =
    { FsCheckConfig.defaultConfig with
        arbitrary = [ typeof<CombatArb> ]
        maxTest = 300 }

[<Tests>]
let tests =
    testList
        "combat"
        [ test "a fight folds in from its events and is gone when it ends" {
              let began = Evolve.fold world [ FightBegan fight ]
              Expect.equal began.Combat (Some fight) "copied in as rolled"

              let next = Evolve.fold began [ RoundBegan 2 ]
              Expect.equal (combatOf next).Round 2 "the round the next page plays"

              let ended = Evolve.fold next [ FightEnded FightEnd.Won ]
              Expect.isNone ended.Combat "no fight after it ends"
          }

          test "a newcomer joins after everyone with the same or a higher total, and only once" {
              let began = Evolve.fold world [ FightBegan fight ]
              let bram = Evolve.fold began [ CombatantJoined(combatant bramId PartySide 12 None) ]
              Expect.equal (orderOf bram) [ miraId; wolfId; bramId ] "an equal total goes after the wolf"

              let tam = Evolve.fold bram [ CombatantJoined(combatant tamId FoeSide 20 (Some Far)) ]
              Expect.equal (orderOf tam) [ tamId; miraId; wolfId; bramId ] "a higher total goes first"

              let again = Evolve.fold tam [ CombatantJoined(combatant tamId FoeSide 1 (Some Far)) ]
              Expect.equal again tam "a second join changes nothing"
          }

          test "leaving, zones, timers and death saves" {
              let began = Evolve.fold world [ FightBegan fight ]

              let moved = Evolve.fold began [ ZoneChanged(wolfId, Close) ]

              Expect.equal
                  ((combatOf moved).Order |> List.find (fun one -> one.Id = wolfId)).Zone
                  (Some Close)
                  "the wolf closes"

              let left = Evolve.fold moved [ CombatantLeft(wolfId, LeftHow.Fled) ]
              Expect.equal (orderOf left) [ miraId ] "a fled foe leaves the order"

              let prone =
                  { Who = wolfId
                    Condition = Prone
                    EndsAfterRound = 2 }

              let timed = Evolve.fold began [ RoundTimerSet prone; RoundTimerSet { prone with EndsAfterRound = 4 } ]

              Expect.equal
                  (combatOf timed).Timers
                  [ { prone with EndsAfterRound = 4 } ]
                  "one timer per character and condition"

              let cleared = Evolve.fold timed [ RoundTimerCleared(wolfId, Prone) ]
              Expect.isEmpty (combatOf cleared).Timers "cleared"

              let tally = { Successes = 1; Failures = 2 }
              let saving = Evolve.fold began [ DeathSaveRolled(bramId, tally) ]
              Expect.equal saving.Characters[bramId].DeathSaves (Some tally) "the tally after the roll, on the sheet"

              Expect.equal
                  (Evolve.fold saving [ FightEnded FightEnd.Won ]).Characters[bramId].DeathSaves
                  (Some tally)
                  "the tally outlives the fight (#110)"

              for life in [ Alive; Down; Dead ] do
                  Expect.isNone
                      (Evolve.fold saving [ LifeChanged(bramId, life) ]).Characters[bramId].DeathSaves
                      $"{life}: the tally ends (a new fall starts at 0/0)"
          }

          test "outside a fight, combat events change nothing" {
              for event in
                  [ RoundBegan 3
                    CombatantJoined(combatant bramId PartySide 9 None)
                    CombatantLeft(wolfId, LeftHow.Yielded)
                    ZoneChanged(wolfId, Far)
                    RoundTimerSet
                        { Who = wolfId
                          Condition = Prone
                          EndsAfterRound = 2 }
                    RoundTimerCleared(wolfId, Prone)
                    FightEnded FightEnd.Fled ] do
                  Expect.equal (Evolve.evolve world event) world $"{event}"
          }

          test "an NPC keeps the stat block it was made from" {
              Expect.equal (wolf world).StatBlock (Some "wolf") "the wolf"
              Expect.equal world.Characters[tamId].StatBlock (Some "commoner") "none asked for: a commoner"
              Expect.isNone (mira' world).StatBlock "a PC has none"
          }

          testPropertyWithConfig
              config
              "the world after any page is the fold of the pages up to it (tear-out)"
              (fun (pages: Page list) ->
                  let worlds =
                      pages
                      |> List.scan (fun current page -> Evolve.fold current page.Events) Evolve.empty
                      |> List.tail

                  for count in 1 .. pages.Length do
                      Expect.equal (Evolve.ofPages (List.take count pages)) worlds[count - 1] $"pages 0..{count - 1}"

                  Expect.equal
                      (Evolve.ofPages pages)
                      (Evolve.fold Evolve.empty (pages |> List.collect _.Events))
                      "the whole log")

          testPropertyWithConfig
              config
              "a fork taken at any page, mid-fight or not, replays the parent's world there and on"
              (fun (pages: Page list) ->
                  for at in 0 .. pages.Length - 1 do
                      let forked = Evolve.ofPages (List.take (at + 1) pages)

                      // The fork goes on as the parent did: the same pages after it give the same world, fight included.
                      let rest = List.skip (at + 1) pages

                      Expect.equal
                          (Evolve.fold forked (rest |> List.collect _.Events))
                          (Evolve.ofPages pages)
                          $"forked at {at}")

          test "invariants: combatants exist, stand with the party and appear once" {
              let began = Evolve.fold world [ FightBegan fight ]
              Expect.isEmpty (Invariants.check world began) "a sound fight"

              let ghost = Evolve.fold began [ CombatantJoined(combatant (CharacterId "ghost") FoeSide 5 (Some Near)) ]
              Expect.contains (Invariants.check began ghost) "combatant ghost is missing" "missing"

              let away = Evolve.fold began [ CharacterMoved(wolfId, LocationId "ledge-cave") ]
              Expect.contains (Invariants.check began away) "Wolf fights from elsewhere" "elsewhere"

              let twice =
                  Evolve.fold
                      world
                      [ FightBegan
                            { fight with
                                Order = fight.Order @ [ combatant wolfId FoeSide 3 None ] } ]

              Expect.contains (Invariants.check world twice) "wolf is in the order of battle 2 times" "twice"

              let fled = Evolve.fold away [ CombatantLeft(wolfId, LeftHow.Fled) ]
              Expect.isEmpty (Invariants.check began fled) "a foe who left may be elsewhere"
          }

          test "invariants: death saves only for downed party members, each count 0 to 3" {
              let downed id (current: World) =
                  let character = current.Characters[id]

                  { current with
                      Characters =
                          current.Characters.Add(
                              id,
                              { character with
                                  Life = Down
                                  Hp = { character.Hp with Current = 0 }
                                  Conditions = Map [ Unconscious, None; Prone, None ] }
                          ) }

              let began = Evolve.fold world [ FightBegan fight ] |> downed bramId |> downed wolfId
              let deathSaves (after: World) = Invariants.check began after |> List.filter _.Contains("death saves")

              Expect.isEmpty
                  (deathSaves (Evolve.fold began [ DeathSaveRolled(bramId, { Successes = 3; Failures = 2 }) ]))
                  "Bram is down"

              Expect.isEmpty
                  (deathSaves (
                      Evolve.fold
                          began
                          [ FightEnded FightEnd.Won; DeathSaveRolled(bramId, { Successes = 1; Failures = 0 }) ]
                  ))
                  "outside a fight too"

              Expect.isNonEmpty
                  (deathSaves (Evolve.fold began [ DeathSaveRolled(bramId, { Successes = 0; Failures = 3 }) ]))
                  "three failures is death, not a tally"

              Expect.isNonEmpty
                  (deathSaves (Evolve.fold began [ DeathSaveRolled(miraId, { Successes = 1; Failures = 0 }) ]))
                  "Mira stands"

              Expect.isNonEmpty
                  (deathSaves (Evolve.fold began [ DeathSaveRolled(wolfId, { Successes = 1; Failures = 0 }) ]))
                  "a foe makes none"
          }

          test "page invariants: one fight at a time, a foe when it begins, the fallen take no turn" {
              let roll =
                  { Faces = [ 15 ]
                    Kept = 15
                    Modifier = 2
                    Total = 17
                    Advantage = Normal }

              Expect.isEmpty (Invariants.checkPage world (page 3 [ FightBegan fight ])) "a sound start"

              Expect.equal
                  (Invariants.checkPage
                      world
                      (page
                          3
                          [ FightBegan
                                { fight with
                                    Order = [ combatant miraId PartySide 18 None ] } ]))
                  [ "page 3: a fight began with no foe" ]
                  "no foe"

              let running = Evolve.fold world [ FightBegan fight ]

              Expect.equal
                  (Invariants.checkPage running (page 4 [ FightBegan fight ]))
                  [ "page 4: a fight began while one was running" ]
                  "a second fight"

              Expect.isEmpty
                  (Invariants.checkPage world (page 4 [ FightEnded FightEnd.Won; FightBegan fight ]))
                  "one ends, the next begins"

              let fallen =
                  { running with
                      Characters = running.Characters.Add(bramId, { bram' running with Life = Down }) }

              let attack = Attacked(bramId, wolfId, "Longsword", roll, 13, true, false, 6)

              let roundPage =
                  { page 4 [] with
                      Round = Some 2
                      Rolls = [ attack ] }

              Expect.equal
                  (Invariants.checkPage fallen roundPage)
                  [ "page 4: Bram takes a turn while Down" ]
                  "a downed attacker"

              let saves =
                  { roundPage with
                      Rolls =
                          [ DeathSave(bramId, roll, { Successes = 1; Failures = 0 })
                            Checked(bramId, SavingThrow Constitution, 10, roll, true)
                            Skipped(bramId, "down") ] }

              Expect.isEmpty (Invariants.checkPage fallen saves) "a death save, a save and a skipped turn are not turns"

              Expect.isEmpty
                  (Invariants.checkPage fallen { roundPage with Round = None })
                  "outside a round page this is not checked"
          }

          test "the generated logs reach mid-fight states" {
              let samples = sampled 200 genPages

              let midFight =
                  samples |> Array.filter (fun pages -> (Evolve.ofPages pages).Combat.IsSome) |> Array.length

              Expect.isGreaterThan midFight 40 $"{midFight}/200 logs end mid-fight"
          } ]
