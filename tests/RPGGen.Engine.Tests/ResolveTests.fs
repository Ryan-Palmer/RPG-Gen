/// The resolve step's bookkeeping, without a model: page timings and counts.
module RPGGen.Engine.Tests.ResolveTests

open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let call agent resampled : Llm.CallRecord =
    { Agent = agent
      Seconds = 1.0
      FirstTokenSeconds = None
      InputTokens = None
      OutputTokens = None
      Resampled = resampled
      Salvaged = false
      Retried = None }

let resolution: Resolution =
    { Beat = "beat"
      Time = Moments 6
      Ops = []
      Reply = None
      Illustration = { Shot = "shot"; Mood = "mood" }
      Summary = "summary" }

let private applied: Resolve.Attempt =
    { Resolution = resolution
      World = Evolve.empty
      Events = []
      Rejected = []
      MustGo = false
      IsTooDear = false
      Dropped = []
      SumChanged = false
      Untold = [] }

let resolved (repairCall: Llm.CallRecord option) : Resolve.Resolved =
    { Resolution = resolution
      World = Evolve.empty
      Events = []
      Rejected = []
      Dropped = []
      SumChanged = false
      Repaired = repairCall.IsSome
      FirstOps = []
      First = applied
      ResolveCall = call "resolve" false
      RepairCall = repairCall
      RepairSeconds = repairCall |> Option.map _.Seconds |> Option.defaultValue 0.0
      SettleCalls = []
      MoveChecks = []
      MoveMade = false
      TurnGaps = RoundTurns.Gaps.None
      KeptSettleCalls = []
      InTheWay = None
      GaveWay = false
      Stopped = []
      Doubts = [] }

/// The fixture world of the Core tests is not visible here: the compass opening will do.
let private world =
    match Setup.opening Samples.compass with
    | Ok events -> Evolve.fold Evolve.empty events
    | Error errors -> failwithf "%A" errors

let context () : Decide.Context =
    { Rng = Rng.fixedRolls [ 4 ]
      AttackedThisPage = Set.empty
      Denials = None
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

let answer ops = { resolution with Ops = ops }

/// The refused ops that would have changed nothing (#325).
let private idleOf (attempt: Resolve.Attempt) = Nets.droppedAs "idledropped" attempt.Dropped

/// `Resolve.attempt` on a page whose mechanics rolled nothing: `world` before and after them. `actions`: the page's.
let private attemptWith events actions context (world: World) (rested: bool) raw =
    let mechanics: Mechanics.Outcome =
        { World = world
          Rolls = []
          Events = events
          Attacked = Set.empty
          Rested = rested
          Played = [] }

    Resolve.attempt context world mechanics [] actions "" raw

let attempt context world rested raw = attemptWith [] [] context world rested raw

/// The compass opening with Old Tam (friendly) on the beach, and his promise of 20 gold when `promised`.
let withTam (promised: bool) =
    let tam =
        CreateCharacter
            { Name = "Old Tam"
              Pronouns = None
              Concept = "an old fisherman"
              Visual = "old fisherman"
              Description = ""
              StatBlock = None
              Attitude = Friendly
              Place = Place "here"
              Carrying = [] }

    let promise = PromiseReward(CharacterId "old-tam", 20, None, "carrying his nets")

    let after, _, rejected =
        Decide.applyOps (context ()) world (tam :: (if promised then [ promise ] else []))

    Expect.isEmpty rejected "Old Tam is here"
    after

let private quest =
    { Id = QuestId "the-nets"
      Title = "The Nets"
      Goal = "carry Old Tam's nets"
      Status = Active
      Notes = [] }

[<Tests>]
let tests =
    testList
        "resolve bookkeeping"
        [ test
              "a reward brought down is told in the beat, code writes the summary, and the kept ops are what was paid (#312)" {
              let started = Evolve.evolve (withTam false) (QuestStarted quest)
              let mira = CharacterId "mira"
              let finished = CompleteQuest(quest.Id, "the nets are home")

              let onPage () =
                  { context () with
                      Denials = Some(Denials.ofPage started []) }

              let most = (PageLimit.limits started).Reward
              let raw = answer [ finished; ChangeGold(mira, most * 20) ]
              let paid = attempt (onPage ()) started false raw
              Expect.isEmpty paid.Rejected "nothing is refused, so no repair is asked for"
              Expect.isTrue paid.SumChanged "so the reply (#379) is not told"

              Expect.equal
                  paid.Resolution.Ops
                  [ CompleteQuest(quest.Id, "the reward is settled"); ChangeGold(mira, most) ]
                  "the ops as paid"

              Expect.equal
                  paid.Resolution.Beat
                  $"{raw.Beat} The coin and treasure the party gains here come to {Gold.words most} in all, and no larger sum is paid."
                  "the beat"

              Expect.stringStarts paid.Resolution.Summary "The party finished \"The Nets\"." "the summary"
              Expect.isFalse (paid.Resolution.Summary.Contains raw.Summary) "not the storyteller's"

              // An op that changes nothing (#325) beside a refused one: each keeps its own place when the sum comes down.
              let look = UpdateDescription(Location started.PartyLocation, "Quiet now.")
              let stranger = SetAttitude(CharacterId "nobody", Friendly)
              let mixed = answer [ look; finished; stranger; ChangeGold(mira, most * 20) ]
              let both = attempt (onPage ()) started false mixed
              Expect.equal both.World.Characters paid.World.Characters "the same sum is paid"
              Expect.equal (both.Rejected |> List.map _.Op) [ stranger ] "only the refused op is rejected"
              Expect.equal (idleOf both).Length 1 "the look is dropped"
              Expect.isFalse (List.contains look both.Resolution.Ops) "and gone from the page"

              let fair = answer [ finished; ChangeGold(mira, 50) ]
              Expect.equal (attempt (onPage ()) started false fair).Resolution fair "a fair reward changes nothing"
              Expect.isFalse (attempt (onPage ()) started false fair).SumChanged "nor the reply"
          }

          test "a page that tells of a deal which the hero cannot pay for says that it is not made (#597)" {
              let mira = CharacterId "mira"

              let onPage =
                  { context () with
                      Denials = Some(Denials.ofPage world []) }

              let bundle =
                  CreateItem
                      { Name = "The Whole Stall"
                        Description = "a bundle"
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "mira"
                        Quantity = 1 }

              let words = "But the gold is not enough: that deal is not made, and what it was for is not handed over."
              let sold gold = attempt onPage world false (answer [ ChangeGold(mira, -gold); bundle ])
              let purse = world.Characters[mira].Purse
              let dear = sold (purse + 15)
              Expect.equal dear.Resolution.Beat $"beat {words}" "the page"
              Expect.equal dear.Resolution.Summary $"summary {words}" "and what later pages read"
              Expect.equal dear.World.Items world.Items "nothing is made"
              Expect.equal (sold purse).Resolution.Beat "beat" "a deal that is paid"

              // The first answer charged her the reward; the repair pays it, and makes a purse of it too (quest-12).
              let started = Evolve.evolve world (QuestStarted quest)

              let repair =
                  { onPage with
                      Denials =
                          Some
                              { Denials.ofPage started [] with
                                  Short = [ mira ] } }

              let share =
                  CreateItem
                      { Name = "Mira's Share"
                        Description = "a pouch"
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        Worth = Some 30
                        Destination = Destination "mira"
                        Quantity = 1 }

              let ends = CompleteQuest(quest.Id, "the nets are home")
              let paid = attempt repair started false (answer [ ends; ChangeGold(mira, 30); share ])
              Expect.equal paid.Resolution.Beat "beat" "she was paid, so no deal failed"
              Expect.equal paid.World.Characters[mira].Purse (purse + 30) "and once"
          }

          test "resampled counts the repair call too" {
              let timings repairCall = Resolve.pageTimings (call "interpret" false) [] (resolved repairCall) None 3.0

              Expect.equal (timings (Some(call "repair" true))).["resampled"] 1.0 "a resampled repair"
              Expect.equal (timings (Some(call "repair" false))).["resampled"] 0.0 "a clean repair"
              Expect.equal (timings None).["resampled"] 0.0 "no repair"
              Expect.equal (timings (Some(call "repair" true))).["repair"] 1.0 "the repair's seconds"
          }

          test "resampled counts every structured call that was resampled" {
              let timings =
                  Resolve.pageTimings
                      (call "interpret" true)
                      [ call "objects" true; call "restadded" false ]
                      { resolved None with
                          ResolveCall = call "resolve" true }
                      None
                      3.0

              Expect.equal timings["resampled"] 3.0 "interpret, resolve, objects"
              Expect.equal timings["restadded"] 1.0 "the marker"
          }

          test "salvaged counts the structured calls whose loop was salvaged (#187)" {
              let salvaged agent = { call agent true with Salvaged = true }

              let timings repairCall =
                  Resolve.pageTimings
                      (call "interpret" false)
                      [ call "objects" true ]
                      { resolved repairCall with
                          ResolveCall = salvaged "resolve" }
                      None
                      3.0

              Expect.equal (timings None).["salvaged"] 1.0 "the Resolver's answer"
              Expect.equal (timings (Some(salvaged "repair"))).["salvaged"] 2.0 "and its repair"
              Expect.equal (timings None).["resampled"] 2.0 "a salvaged call was resampled too"
          }

          test "a hurt friend sleeps through the party's long rest and wakes healed" {
              let tam = CharacterId "old-tam"
              let whole = (withTam false).Characters[tam]
              let hurt = { whole.Hp with Current = 1 }
              let before = Evolve.fold (withTam false) [ Damaged(tam, 1, Cold, "the sea", hurt) ]
              let slept = attemptWith [ LongRestEnded before.Clock ] [] (context ()) before true (answer [])
              Expect.equal slept.World.Characters[tam].Hp.Current whole.Hp.Max "healed"
              Expect.exists slept.Events _.IsHealed "and in the page's events"
              Expect.equal (attempt (context ()) before false (answer [])).World.Characters[tam].Hp hurt "no night"
          }

          test
              "a Damage op beside the same character's Fall is dropped: neither requested nor rejected, counted as falldropped" {
              let mira = CharacterId "mira"
              let fall = Fall(mira, 30, "slipped from the cliff")

              let first =
                  attempt (context ()) world false (answer [ fall; Damage(mira, "the fall", Deadly, Bludgeoning) ])

              Expect.equal first.Resolution.Ops [ fall ] "only the fall is requested"

              Expect.equal
                  first.Dropped
                  [ "falldropped", Damage(mira, "the fall", Deadly, Bludgeoning) ]
                  "dropped by code"

              Expect.isEmpty first.Rejected "no rule rejected anything"

              let timings =
                  Resolve.pageTimings
                      (call "interpret" false)
                      []
                      { resolved None with
                          Dropped = first.Dropped }
                      None
                      1.0

              Expect.equal timings["falldropped"] 1.0 "the count marker"
          }

          test "a StartQuest for a job on offer is dropped: only the taken question starts it (#272)" {
              let hook: Hook =
                  { Key = HookKey "h1"
                    Title = "The Lost Net"
                    Goal = "Find the net"
                    Holder = ContactPlace world.PartyLocation
                    Pay = Fair
                    Taken = None
                    Place = None }

              let offered = { world with Hooks = [ hook ] }
              let job = StartQuest("The Lost Net", "Find the net")
              let first = attempt (context ()) offered false (answer [ job; SetFact("tide", "out") ])
              Expect.equal first.Resolution.Ops [ SetFact("tide", "out") ] "not requested"
              Expect.equal first.Dropped [ "ruledropped", job ] "dropped by code"
              Expect.isFalse (first.Events |> List.exists _.IsQuestStarted) "no quest"
          }

          test
              "in a round a hero who strikes with a sword keeps it; off a round page the page's words are enough (#399)" {
              let tams = withTam false

              let sword =
                  tams.Items.Values
                  |> Seq.find (fun item -> item.Name = "Shortsword" && item.Holder = HeldBy(CharacterId "mira"))

              let take = TransferItem(sword.Id, Destination "old-tam")

              let struck =
                  { answer [ take ] with
                      Beat = "Mira's shortsword finds its mark." }

              let round events intent =
                  let order: PlannedAction =
                      { Actor = CharacterId "mira"
                        Intent = intent
                        Kind = Attack(CharacterId "old-tam", Some sword.Id) }

                  attemptWith events [ order ] { context () with RoundPage = true } tams false struck

              let thrown = round [] "Mira hurls her shortsword at Old Tam."
              Expect.equal thrown.World.Items[sword.Id].Holder (HeldBy(CharacterId "old-tam")) "she threw it"
              let yielded = round [ FightEnded FightEnd.Surrendered ] "Mira strikes at Old Tam."
              Expect.isEmpty yielded.Untold "a party that gives up may lose its arms"
              let round = round [] "Mira strikes at Old Tam with her shortsword."
              Expect.equal round.World.Items[sword.Id].Holder sword.Holder "hers"
              Expect.equal round.Dropped [ "untolddropped", take ] "counted"
              Expect.equal (round.Untold |> List.map _.Op) [ take ] "and shown to the DM"

              let slips =
                  { struck with
                      Beat = "Mira falls. Her shortsword slips from her fingers." }

              let order: PlannedAction =
                  { Actor = CharacterId "mira"
                    Intent = "Mira strikes at Old Tam with her shortsword."
                    Kind = Attack(CharacterId "old-tam", Some sword.Id) }

              let fallen = attemptWith [] [ order ] { context () with RoundPage = true } tams false slips
              Expect.isEmpty fallen.Untold "the round itself tells that it slipped"
              Expect.isEmpty (attempt (context ()) tams false struck).Untold "judged by the words alone"
          }

          test "a thing that somebody took up in the round and died with is not made again in their hands (#565)" {
              let tams = withTam false
              let tam = CharacterId "old-tam"

              let pin: Item =
                  { Id = ItemId "belaying-pin"
                    Name = "Belaying Pin"
                    Kind = Gear
                    Description = ""
                    Holder = HeldBy tam
                    Quantity = 1
                    Tags = Set.empty }

              let events = [ ItemCreated pin; TookUp(tam, OwnThing.Thing pin.Id); LifeChanged(tam, Dead) ]

              let again =
                  CreateItem
                      { Name = "Belaying Pin"
                        Description = "A heavy wooden pin."
                        Category = ItemCategory.Weapon
                        SrdKey = Some "club"
                        Worth = None
                        Destination = Destination "old-tam"
                        Quantity = 1 }

              let page roundPage =
                  attemptWith
                      events
                      []
                      { context () with
                          RoundPage = roundPage }
                      (Evolve.fold tams events)
                      false
                      (answer [ again ])

              let pins (attempt: Resolve.Attempt) =
                  attempt.World.Items.Values |> Seq.filter (fun item -> item.Name = pin.Name) |> Seq.length

              Expect.equal (pins (page true)) 1 "one pin"
              Expect.isEmpty (page true).Rejected "and no repair is asked for"
              Expect.equal (pins (page false)) 2 "only on a round"
          }

          test "a weapon that code has laid on the ground in a round does not go to the foe (#535)" {
              let tams = withTam false
              let mira = CharacterId "mira"

              let sword =
                  tams.Items.Values |> Seq.find (fun item -> item.Name = "Shortsword" && item.Holder = HeldBy mira)

              let thrown =
                  [ ItemTransferred(sword.Id, InLocation tams.PartyLocation)
                    WeaponThrown sword.Id
                    Unequipped(mira, sword.Id) ]

              let began =
                  FightBegan
                      { Round = 1
                        Order = []
                        Timers = []
                        StartedOnPage = 3
                        Fled = None
                        Edges = None }

              let after = Evolve.fold tams (began :: thrown)

              let order: PlannedAction =
                  { Actor = mira
                    Intent = "Mira hurls her shortsword at Old Tam."
                    Kind = Attack(CharacterId "old-tam", Some sword.Id) }

              let take = TransferItem(sword.Id, Destination "old-tam")

              let struck =
                  { answer [ take ] with
                      Beat = "Mira's shortsword flies and sticks in his shoulder." }

              let page events = attemptWith events [ order ] { context () with RoundPage = true } after false struck
              let kept = page thrown
              Expect.equal kept.World.Items[sword.Id].Holder (InLocation tams.PartyLocation) "it lies there"
              Expect.equal (kept.Untold |> List.map _.Op) [ take ] "shown to the DM"
              Expect.isEmpty kept.Rejected "and no repair is asked for"
              Expect.isEmpty (page (thrown @ [ FightEnded FightEnd.Surrendered ])).Untold "a party that gives up"

              let told events = Slice.facts { tams with Combat = None } after events |> String.concat "; "

              Expect.stringContains
                  (told (List.filter (_.IsWeaponThrown >> not) thrown))
                  "left at"
                  "put down off a fight"

              Expect.stringContains (told (began :: thrown)) "Shortsword: now on the ground here" "thrown in one"

              let again = Slice.facts after after (Throws.returned after @ thrown) |> String.concat "; "

              Expect.stringContains again "Shortsword: now on the ground here" "thrown again in the next round"
              Expect.isFalse (again.Contains "left at") "not left behind"
          }

          test "a MoveParty to where the party is is dropped: neither requested nor rejected, counted as shapedropped" {
              let here = MoveParty world.PartyLocation
              let first = attempt (context ()) world false (answer [ here; SetFact("tide", "out") ])

              Expect.equal first.Resolution.Ops [ SetFact("tide", "out") ] "requested: the op that was applied"
              Expect.isEmpty first.Rejected "no rule rejected anything"
              Expect.equal first.Dropped [ "shapedropped", here ] "dropped by code"

              let timings =
                  Resolve.pageTimings
                      (call "interpret" false)
                      []
                      { resolved None with
                          Dropped = first.Dropped }
                      None
                      1.0

              Expect.equal timings["shapedropped"] 1.0 "the count marker"
          }

          test "refused ops that would change nothing are dropped, not repaired, and counted as idledropped (#325)" {
              let mira = CharacterId "mira"
              let tam = CharacterId "old-tam"
              let here = Location world.PartyLocation
              let dead = Evolve.fold (withTam false) [ LifeChanged(tam, Dead) ]

              let idle =
                  [ UpdateDescription(here, "The air is thick with the smell of salt.")
                    ChangeGold(mira, 0)
                    RemoveCondition(mira, Prone)
                    AddCondition(tam, Prone, Some 10)
                    Fall(tam, 30, "the ledge gives way")
                    Damage(tam, "steam", Nuisance, Fire) ]

              let first = attempt (context ()) dead false (answer (SetFact("tide", "out") :: idle))
              Expect.isEmpty first.Rejected "nothing to repair"
              Expect.equal (idleOf first) idle "each is dropped"
              Expect.equal first.Resolution.Ops [ SetFact("tide", "out") ] "and not requested"
              Expect.equal first.Events [ SecondsPassed 6; FactSet("tide", "out") ] "nothing else happened"

              let timings =
                  Resolve.pageTimings
                      (call "interpret" false)
                      []
                      { resolved None with
                          Dropped = first.Dropped }
                      None
                      1.0

              Expect.equal timings["idledropped"] 6.0 "the count marker"
          }

          test "a hero's thing that nobody spoke of stays theirs: no repair, and shown with the rejected ops (#284)" {
              let take = TransferItem(ItemId "mira-dagger", Destination "old-tam")
              let words = answer [ SetFact("tide", "out"); take ]

              let shared =
                  attempt
                      (context ())
                      (withTam false)
                      false
                      { words with
                          Beat = "Mira breaks her bread and hands Old Tam the bigger half." }

              Expect.isEmpty shared.Rejected "nothing to repair"
              Expect.equal shared.Resolution.Ops [ SetFact("tide", "out") ] "not among the ops that stand"
              Expect.equal (shared.Untold |> List.map _.Op) [ take ] "left out, with its reason"
              Expect.stringContains shared.Untold.Head.Errors.Head "Dagger" "the reason names the thing"
              Expect.equal shared.World.Items[ItemId "mira-dagger"].Holder (HeldBy(CharacterId "mira")) "still hers"
              Expect.equal (Nets.droppedAs "untolddropped" shared.Dropped) [ take ] "counted"

              let given =
                  attempt
                      (context ())
                      (withTam false)
                      false
                      { words with
                          Beat = "Mira hands Old Tam her dagger." }

              Expect.isEmpty given.Untold "told, so it goes"
              Expect.equal given.World.Items[ItemId "mira-dagger"].Holder (HeldBy(CharacterId "old-tam")) "his now"
          }

          test "a summary that tells of a hero's thing that stayed theirs is put right (#468)" {
              let summary ops beat text =
                  (attempt
                      (context ())
                      (withTam false)
                      false
                      { answer ops with
                          Beat = beat
                          Summary = text })
                      .Resolution.Summary

              let bread = "Mira breaks her bread and hands on the bigger half."
              let tells = "Mira handed over her dagger."

              for target in [ "old-tam"; "bram" ] do
                  let take = TransferItem(ItemId "mira-dagger", Destination target)
                  let name = world.Items[ItemId "mira-dagger"].Name
                  Expect.equal (summary [ take ] bread tells) $"{tells} Mira keeps {name}." target
                  Expect.equal (summary [ take ] bread "They ate.") "They ate." "nothing to put right"
                  Expect.equal (summary [ take ] "Mira hands over her dagger." tells) tells "it was told, so it went"
          }

          test "nor does it go to another hero: asked for bread, she keeps her dagger (#457)" {
              let take = TransferItem(ItemId "mira-dagger", Destination "bram")

              let handed beat =
                  attempt
                      (context ())
                      (withTam false)
                      false
                      { answer [ SetFact("tide", "out"); take ] with
                          Beat = beat }

              let shared = handed "Mira breaks her bread and hands Bram the bigger half."
              Expect.isEmpty shared.Rejected "nothing to repair"
              Expect.equal shared.Resolution.Ops [ SetFact("tide", "out") ] "not among the ops that stand"
              Expect.equal (shared.Untold |> List.map _.Op) [ take ] "left out, with its reason"
              Expect.equal shared.World.Items[ItemId "mira-dagger"].Holder (HeldBy(CharacterId "mira")) "still hers"
              Expect.equal (Nets.droppedAs "untolddropped" shared.Dropped) [ take ] "counted"

              let given = handed "Mira hands Bram her dagger."
              Expect.isEmpty given.Untold "told, so it goes"
              Expect.equal given.World.Items[ItemId "mira-dagger"].Holder (HeldBy(CharacterId "bram")) "his now"
          }

          test "a thing taken and made again is dropped once, under its own counter (#411)" {
              let horn destination =
                  CreateItem
                      { Name = "Signal Horn"
                        Description = "A brass horn."
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination destination
                        Quantity = 1 }

              let before = Evolve.fold world (attempt (context ()) world false (answer [ horn "here" ])).Events
              let take = TransferItem(ItemId "signal-horn", Destination "mira")

              let exploring =
                  { context () with
                      Denials = Some(Denials.ofPage before []) }

              let first = attempt exploring before false (answer [ horn "mira"; take ])
              Expect.isEmpty first.Rejected "nothing to repair"
              Expect.equal (Nets.droppedAs "copydropped" first.Dropped) [ horn "mira" ] "the made one"
              Expect.isEmpty (Nets.droppedAs "moneydropped" first.Dropped) "it is no money"
              Expect.equal first.Resolution.Ops [ take ] "the page asks for the horn once"

              let horns = first.World.Items.Values |> Seq.filter (fun item -> item.Name = "Signal Horn") |> Seq.length
              Expect.equal horns 1 "one horn in the world"
          }

          test "a thing lying there that is only made is taken instead, and the page asks for that (#424)" {
              let horn destination =
                  CreateItem
                      { Name = "Signal Horn"
                        Description = "A brass horn."
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination destination
                        Quantity = 1 }

              let before = Evolve.fold world (attempt (context ()) world false (answer [ horn "here" ])).Events
              let xp = AwardXp("They found it.", Low)

              let exploring =
                  { context () with
                      Denials = Some(Denials.ofPage before []) }

              // The award is applied after the rest, so the positions are the page's own.
              let first = attempt exploring before false (answer [ xp; horn "mira" ])
              Expect.isEmpty first.Rejected "nothing to repair"
              Expect.equal (Nets.droppedAs "madetaken" first.Dropped) [ horn "mira" ] "the made one"

              Expect.equal
                  first.Resolution.Ops
                  [ xp; TransferItem(ItemId "signal-horn", Destination "mira") ]
                  "the page asks for the horn itself"

              let horns = first.World.Items.Values |> Seq.filter (fun item -> item.Name = "Signal Horn")
              Expect.hasLength horns 1 "one horn in the world"
          }

          test "coin that repeats a treasure is dropped, and nobody is told of it (#413)" {
              let mira = CharacterId "mira"

              let silver =
                  CreateItem
                      { Name = "Dropped Silver"
                        Description = "A few silver coins in the sand."
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        Worth = Some 3
                        Destination = Destination "here"
                        Quantity = 1 }

              let before = Evolve.fold world (attempt (context ()) world false (answer [ silver ])).Events
              let take = TransferItem(ItemId "dropped-silver", Destination "mira")

              let exploring =
                  { context () with
                      Denials = Some(Denials.ofPage before []) }

              let first = attempt exploring before false (answer [ take; ChangeGold(mira, 3) ])
              Expect.isEmpty first.Rejected "nothing to repair"
              Expect.equal (Nets.droppedAs "moneydropped" first.Dropped) [ ChangeGold(mira, 3) ] "the coin"
              Expect.isEmpty (idleOf first) "under its own counter"
              Expect.equal first.Resolution.Ops [ take ] "the page asks for the silver alone"

              let told events =
                  Slice.playersFacts (PlayersView.seenOn [] events "" first.World) before first.World events
                  |> String.concat " "

              let facts = told first.Events
              Expect.stringContains facts "Dropped Silver" "the storyteller reads of the silver"
              Expect.isFalse (facts.Contains "3 gold") "and of no coin"
              Expect.stringContains (told [ GoldChanged(mira, 3) ]) "3 gold" "as it would of coin that stood"
          }

          test "the same lore again is dropped, not stored and not repaired (#394)" {
              let known = Evolve.fold world [ LoreAdded "The tide comes twice a night." ]
              let again, news = AddLore "The tide comes twice a night.", AddLore "The bell is older than the town."
              let first = attempt (context ()) known false (answer [ again; news; news ])
              Expect.isEmpty first.Rejected "nothing to repair"
              Expect.equal (idleOf first) [ again; news ] "the known line, and the new one said twice"
              Expect.equal first.Events [ SecondsPassed 6; LoreAdded "The bell is older than the town." ] "told once"
          }

          test "refused ops that say something are still repaired (#325)" {
              let mira = CharacterId "mira"
              let bram = CharacterId "bram"
              let dead = Evolve.fold world [ LifeChanged(bram, Dead) ]

              let telling =
                  [ Heal(bram, "a prayer to raise him", Full)
                    SetFact("Old Tam took a bribe to leave the chapel door unlatched", "true")
                    Heal(mira, "tending Bram's wounds", Full)
                    SetTag(
                        Location world.PartyLocation,
                        "A scrap of parchment here tells of 'the drum-beat of the dead' rising from the depths"
                    )
                    RemoveCondition(bram, Unconscious)
                    ChangeGold(mira, -10000)
                    RemoveCondition(CharacterId "nobody", Prone) ]

              let first = attempt (context ()) dead false (answer telling)
              Expect.equal (first.Rejected |> List.map _.Op) telling "each is refused"
              Expect.isEmpty (idleOf first) "none is dropped"
          }

          test "of two equal ops, the first counts and the repeat is dropped (#325)" {
              let mira = CharacterId "mira"
              let prone = Evolve.fold world [ ConditionAdded(mira, Prone, None) ]
              let up = RemoveCondition(mira, Prone)
              let first = attempt (context ()) prone false (answer [ up; SetFact("tide", "out"); up ])
              Expect.isEmpty first.Rejected "nothing to repair"
              Expect.equal first.Resolution.Ops [ up; SetFact("tide", "out") ] "asked once"
              Expect.equal (idleOf first) [ up ] "the repeat"

              // The first of two may be the idle one: the order of what is left is the order applied.
              let tam = CharacterId "old-tam"
              let down, up = AddCondition(tam, Prone, None), RemoveCondition(tam, Prone)
              let fell = attempt (context ()) (withTam false) false (answer [ up; down; up ])
              Expect.equal fell.Resolution.Ops [ down; up ] "the later one stands"
              Expect.isFalse (fell.World.Characters[tam].Conditions.ContainsKey Prone) "and he is up"
          }

          test
              "someone made twice in one answer is made once, and later ops find them; one from before is repaired (#325)" {
              let tam = CharacterId "old-tam"

              let made concept =
                  CreateCharacter
                      { Name = "Old Tam"
                        Pronouns = None
                        Concept = concept
                        Visual = "old fisherman"
                        Description = ""
                        StatBlock = None
                        Attitude = Friendly
                        Place = Place "here"
                        Carrying = [] }

              let once = made "an old fisherman"
              let later = [ AddCondition(tam, Prone, Some 1); SetAttitude(tam, Indifferent) ]
              let twice = attempt (context ()) world false (answer (once :: once :: later))
              Expect.isEmpty twice.Rejected "nothing to repair"
              Expect.equal (idleOf twice) [ once ] "the second making"
              Expect.equal twice.Resolution.Ops (once :: later) "the later ops stand"
              Expect.equal twice.World.Characters[tam].Attitude Indifferent "and found him"
              Expect.equal twice.World.Characters.Count (world.Characters.Count + 1) "one Old Tam"

              let changed = attempt (context ()) world false (answer [ once; made "dead" ])
              Expect.equal (changed.Rejected |> List.map _.Op) [ made "dead" ] "what the second one adds is not lost"

              let again = attempt (context ()) (withTam false) false (answer [ once ])
              Expect.equal (again.Rejected |> List.map _.Op) [ once ] "nor is someone from before"
          }

          test "a pack's second creature, refused for the encounter budget, is repaired (#325)" {
              let bear =
                  CreateCharacter
                      { Name = "Brown Bear"
                        Pronouns = None
                        Concept = "a hungry bear"
                        Visual = "brown bear"
                        Description = ""
                        StatBlock = Some "brown-bear"
                        Attitude = Hostile
                        Place = Place "here"
                        Carrying = [] }

              let context =
                  { context () with
                      Budget = Decide.budgetFor Encounter.defaultTier [] }

              let first = attempt context world false (answer [ bear; bear ])
              Expect.equal (first.Rejected |> List.map _.Op) [ bear ] "the beat may tell of two"
              Expect.isEmpty (idleOf first) "not dropped"
          }

          test "the end of the wrong condition is repaired (#325)" {
              let tam = CharacterId "old-tam"
              let bound = Evolve.fold (withTam false) [ ConditionAdded(tam, Restrained, None) ]
              let freed = RemoveCondition(tam, Grappled)
              let first = attempt (context ()) bound false (answer [ freed ])
              Expect.equal (first.Rejected |> List.map _.Op) [ freed ] "he is still bound"
          }

          test
              "the page's time passes before its ops: a running condition ends, a new one starts at the page's end (#1)" {
              let mira = CharacterId "mira"
              let tam = CharacterId "old-tam"
              let world = withTam false

              let stunned =
                  Evolve.fold world [ ConditionAdded(mira, Stunned, Some(GameTime(World.minutes world.Clock + 1))) ]

              let page =
                  attempt
                      (context ())
                      stunned
                      false
                      { answer [ AddCondition(tam, Poisoned, Some 1); AddCondition(mira, Frightened, Some 1) ] with
                          Time = Minutes 1 }

              Expect.equal
                  page.Events
                  [ TimeAdvanced 1
                    ConditionRemoved(mira, Stunned)
                    ConditionAdded(tam, Poisoned, Some(GameTime(World.minutes world.Clock + 2))) ]
                  "time, the stun ends, then the poison for a minute from now; the hero's fright is dropped (#281)"

              let moments = attempt (context ()) world false (answer [])
              Expect.equal moments.Events [ SecondsPassed 6 ] "the shortest page still moves the clock"

              let rested = attempt (context ()) world true { answer [] with Time = Hours 8 }
              Expect.isEmpty rested.Events "a rest page keeps the rest's time"
          }

          test "a round timer carried to the clock at a fight's end is no page fact (#142)" {
              let mira = CharacterId "mira"
              let poisoned = Evolve.fold world [ ConditionAdded(mira, Poisoned, None) ]

              let carried =
                  [ SecondsPassed 12; ConditionTimed(mira, Poisoned, GameTime 1062); FightEnded FightEnd.Won ]

              Expect.equal
                  (Slice.facts poisoned (Evolve.fold poisoned carried) carried)
                  [ "the fight is won" ]
                  "Mira is not Poisoned again"
          }

          test "a payment with loose coin beside it: the rules reject the coin, the payment kept (#251)" {
              let promised = withTam true

              let context =
                  { context () with
                      Denials = Some(Denials.ofPage promised []) }

              let pay = PayPromise(PromiseId "old-tam-1", CharacterId "mira", 20, [])
              let loose = ChangeGold(CharacterId "mira", 20)
              let kept = attempt context promised false (answer [ pay; loose ])
              Expect.equal (kept.Rejected |> List.map _.Op) [ loose ] "the loose coin is rejected"
              Expect.contains kept.Events (PromiseKept(PromiseId "old-tam-1")) "the payment stands"
          }

          test "paid care is offered only with a hurt member and someone here to tend them (#250)" {
              let schemaOf scene = Schema.forType<Resolution>(Schema.Ids.ofWorld scene)

              let hurtMember (scene: World) =
                  let mira = scene.Characters[CharacterId "mira"]

                  { scene with
                      Characters =
                          scene.Characters.Add(
                              mira.Id,
                              { mira with
                                  Hp =
                                      { mira.Hp with
                                          Current = mira.Hp.Max - 2 } }
                          ) }

              for name, scene in [ "nobody hurt", withTam false; "nobody to tend them", hurtMember world ] do
                  Expect.isFalse ((schemaOf scene).Contains "TendWound") $"{name}: not in the schema"
                  Expect.equal (Prompts.careNote scene) "" $"{name}: no note"

              let scene = hurtMember (withTam false)

              Expect.stringContains
                  (schemaOf scene)
                  """"healer":{"type":"string","enum":["old-tam"]}"""
                  "only Old Tam may be the healer"

              Expect.stringContains (Prompts.careNote scene) "Old Tam [old-tam]" "the note names him"
          }

          test "care refused costs nothing: neither the first answer nor its repair charges, though he walks off (#250)" {
              let mira = CharacterId "mira"
              let tam = CharacterId "old-tam"
              let gold (attempt: Resolve.Attempt) = attempt.World.Characters[mira].Purse

              let scene =
                  let here = withTam false
                  let bram = here.Characters[CharacterId "bram"]

                  { here with
                      Characters =
                          here.Characters.Add(
                              bram.Id,
                              { bram with
                                  Hp = { bram.Hp with Current = 3 } }
                          ) }

              let no: Asked.Answer =
                  { Ask =
                      { Person = tam
                        Favour = Asked.Favour.Deed
                        Open = true
                        Named = true }
                    Yes = false }

              let context =
                  { context () with
                      Denials =
                          Some
                              { Denials.ofPage scene [] with
                                  Answer = Some no } }

              let pay = ChangeGold(mira, -1)
              let tend = TendWound(HealerId "old-tam", CharacterId "bram", mira, 1)
              let leaves = MoveCharacter(tam, Place "ledge-cave")
              let first = attempt context scene false (answer (Care.once [ pay; tend; leaves ]))
              Expect.equal (gold first) (scene.Characters[mira].Purse) "the first answer charges nothing"

              for name, ops in [ "drops both", [ leaves ]; "the same again", Care.once [ pay; tend; leaves ] ] do
                  let repair = attempt context scene false (answer ops)
                  Expect.equal (gold (Resolve.better first repair)) (scene.Characters[mira].Purse) name
          }

          test "a deal that the purse cannot pay is not made, whichever of the two answers has it" {
              let mira, tam = CharacterId "mira", CharacterId "old-tam"
              let gold (attempt: Resolve.Attempt) = attempt.World.Characters[mira].Purse
              let here = withTam false

              let scene =
                  Evolve.fold
                      here
                      [ GoldChanged(mira, 5 - here.Characters[mira].Purse)
                        ItemCreated
                            { Id = ItemId "tam-longsword"
                              Name = "Longsword"
                              Kind = Weapon "longsword"
                              Description = ""
                              Holder = HeldBy tam
                              Quantity = 1
                              Tags = Set.empty } ]

              let mechanics: Mechanics.Outcome =
                  { World = scene
                    Rolls = []
                    Events = []
                    Attacked = Set.empty
                    Rested = false
                    Played = [] }

              // Named, so that nobody else pays a part.
              let buys = Resolve.attempt (context ()) scene mechanics [] [] "Mira buys the longsword."

              let coin = [ ChangeGold(mira, -2); ChangeGold(tam, 2) ]

              let deal = buys (answer (TransferItem(ItemId "tam-longsword", Destination "mira") :: coin))

              let coinAlone = buys (answer (SetFact("!!!", "x") :: coin))
              Expect.equal (deal.IsTooDear, gold deal) (true, 5) "15 gold, from a purse of 5"
              Expect.stringContains deal.Resolution.Beat "only 5 gold, too little to pay 15 gold" "the page is told"
              Expect.equal (coinAlone.IsTooDear, gold coinAlone) (false, 3) "two gold for nothing"

              for first, repair in [ deal, coinAlone; coinAlone, deal ] do
                  Expect.isTrue (obj.ReferenceEquals(Resolve.better first repair, deal)) "no thing and no coin"
          }

          test "a repair the rules accept more of is kept" {
              let first = attempt (context ()) world true (answer [ SetFact("!!!", "x") ])
              let repair = attempt (context ()) world true (answer [ SetFact("camp", "made") ])

              Expect.equal first.Rejected.Length 1 "the bad fact key"
              let kept = Resolve.better first repair
              Expect.isTrue (obj.ReferenceEquals(kept, repair)) "the repair is better"

              Expect.isTrue
                  (obj.ReferenceEquals(Resolve.better repair first, repair))
                  "and the first is not better than it"
          }

          test "a repair without the refused blow is kept, though it has fewer ops (#578)" {
              let mira = CharacterId "mira"

              let scene = withTam false

              let blow = Damage(mira, "Old Tam's strike", Nuisance, Bludgeoning)
              let wound = UpdateDescription(EntityRef.Character mira, "a bruise on her arm")
              let first = attempt (context ()) scene false (answer [ blow; wound ])
              Expect.equal (first.Rejected |> List.map _.Op) [ blow ] "the blow is refused"

              let obeyed = attempt (context ()) scene false (answer [])
              Expect.isTrue (obj.ReferenceEquals(Resolve.better first obeyed, obeyed)) "the repair, with no wound"

              let same = attempt (context ()) scene false (answer [ blow ])
              Expect.isTrue (obj.ReferenceEquals(Resolve.better first same, first)) "the same blow again wins nothing"

              // The striker may walk off in the same answer.
              let leaves = MoveCharacter(CharacterId "old-tam", Place "ledge-cave")
              let left = attempt (context ()) scene false (answer [ blow; wound; leaves ])
              Expect.isTrue (obj.ReferenceEquals(Resolve.better left obeyed, obeyed)) "the striker has left"

              // Any other refusal: an empty repair still replaces nothing.
              let badFact = attempt (context ()) scene false (answer [ SetFact("!!!", "x"); wound ])
              Expect.isTrue (obj.ReferenceEquals(Resolve.better badFact obeyed, badFact)) "a bad fact key"
          }

          test "a hero's new look is left out with its reason, and asks for no repair" {
              let look = UpdateDescription(EntityRef.Character(CharacterId "mira"), "awake again, and pale")
              let fact = SetFact("fog", "unnatural")
              let made = attempt (context ()) (withTam false) false (answer [ look; fact ])
              Expect.equal (made.Untold |> List.map _.Op) [ look ] "for the DM screen"
              Expect.isEmpty made.Rejected "no repair"
              Expect.equal made.Resolution.Ops [ fact ] "the rest stands"
          }

          test
              "a hurt that is applied already is real, so a short repair does not replace the page that tells it (#578)" {
              let mira = CharacterId "mira"
              let scene = withTam false

              let attacked =
                  { context () with
                      AttackedThisPage = Set.singleton mira }

              let wound = UpdateDescription(EntityRef.Character mira, "a bruise on her arm")

              for reason in [ "Old Tam's strike"; "falling rocks" ] do
                  let again = Damage(mira, reason, Nuisance, Bludgeoning)
                  let first = attempt attacked scene false (answer [ again; wound ])
                  Expect.equal (first.Rejected |> List.map _.Op) [ again ] "refused: the damage is applied already"
                  let short = attempt attacked scene false (answer [])
                  Expect.isTrue (obj.ReferenceEquals(Resolve.better first short, first)) reason
          }

          test "net counters: markers and settle markers are counted by name in the page timings (#259)" {
              let marked =
                  [ call "attacker" false
                    call "attacker" false
                    Shared.marker "attackchanged"
                    { Shared.marker "magiccheck" with
                        Seconds = 0.5 }
                    Shared.marker "magicasked"
                    Shared.marker "magicrefused"
                    Shared.marker "rollasked"
                    Shared.marker "ownerasked"
                    Shared.marker "ownerother"
                    Shared.marker "rulingasked"
                    Shared.marker "rulingused" ]

              let timings =
                  Resolve.pageTimings
                      (call "interpret" false)
                      marked
                      { resolved None with
                          // The first answer demoted someone and dropped a slip; the kept repair asked again and
                          // demoted them again: asked counts both passes, what changed counts the kept one.
                          SettleCalls =
                              [ Shared.marker "hostileasked"
                                Shared.marker "hostiledemoted"
                                Shared.marker "slipasked"
                                Shared.marker "slipchanged"
                                Shared.marker "hostileasked"
                                Shared.marker "hostiledemoted"
                                Shared.marker "questasked" ]
                          KeptSettleCalls =
                              [ Shared.marker "hostileasked"
                                Shared.marker "hostiledemoted"
                                Shared.marker "questasked" ] }
                      None
                      3.0

              let expected =
                  [ "attackasked", 2.0
                    "attacker", 2.0
                    "attackchanged", 1.0
                    "magiccheck", 0.5
                    "magicasked", 1.0
                    "magicrefused", 1.0
                    "rollasked", 1.0
                    "rollsettled", 0.0
                    "ownerasked", 1.0
                    "ownerother", 1.0
                    "rulingasked", 1.0
                    "rulingused", 1.0
                    "hostileasked", 2.0
                    "hostiledemoted", 1.0
                    "questasked", 1.0
                    "questheld", 0.0
                    "slipasked", 1.0
                    "slipchanged", 0.0 ]

              for key, value in expected do
                  Expect.equal (timings.TryFind key) (Some value) key

              Expect.equal timings["resampled"] 0.0 "markers are never resampled calls"
          }

          testTask "a closed question stops at the first order that does not hold alone, a failed one included (#326)" {
              let words = [ "YES"; "NO" ]
              let yes, no = Some(Map [ "YES", 0.99; "NO", 0.01 ]), Some(Map [ "YES", 0.01; "NO", 0.99 ])

              let asked answers =
                  answers
                  |> Shared.untilShort (Odds.allAtLeast 0.9 words "YES") (fun odds ->
                      System.Threading.Tasks.Task.FromResult(odds, ()))

              let! holding = asked [ yes; yes; yes ]
              Expect.hasLength holding 3 "every order holds"
              let! short = asked [ yes; no; yes ]
              Expect.hasLength short 2 "the second does not"
              let! failed = asked [ None; yes ]
              Expect.hasLength failed 1 "the first gave no odds"
          }

          testTask
              "an op that takes a thing nobody spoke of asks for no repair, and is on the page with its reason (#284)" {
              let take = TransferItem(ItemId "mira-dagger", Destination "here")
              let sent = System.Collections.Concurrent.ConcurrentQueue<unit>()

              // The answer leaves Mira's dagger on the ground, and no words say so; every later call is an HTTP error.
              let http =
                  new HttpClient(
                      { new HttpMessageHandler() with
                          override _.SendAsync(_, _) =
                              sent.Enqueue()

                              let content = Json.serialize (answer [ AddLore "The rope is sound."; take ])

                              let completion =
                                  Json.serialize
                                      {| id = "x"
                                         ``object`` = "chat.completion"
                                         created = 0
                                         model = Llm.defaults.Model
                                         choices =
                                          [ {| index = 0
                                               finish_reason = "stop"
                                               message =
                                                {| role = "assistant"
                                                   content = content |} |} ] |}

                              let status, body =
                                  if sent.Count = 1 then
                                      HttpStatusCode.OK, completion
                                  else
                                      HttpStatusCode.BadRequest, "{}"

                              Task.FromResult(
                                  new HttpResponseMessage(
                                      status,
                                      Content = new StringContent(body, Encoding.UTF8, "application/json")
                                  )
                              ) }
                  )

              let mechanics: Mechanics.Outcome =
                  { World = world
                    Rolls = []
                    Events = []
                    Attacked = Set.empty
                    Rested = false
                    Played = [] }

              let! kept =
                  Resolve.resolveStep
                      (Shared.create http Llm.defaults)
                      world
                      mechanics
                      []
                      "Mira coils the rope"
                      [ { Actor = world.Party.Head
                          Intent = "coils the rope"
                          Kind = NoRoll "easy" } ]
                      (Rng.fixedRolls [ 4 ])
                      ignore
                      CancellationToken.None

              let (page: Resolve.Resolved) = Expect.wantOk kept "the page is kept"
              Expect.equal sent.Count 1 "one call: no repair"
              Expect.isFalse page.Repaired "not marked as repaired"
              Expect.equal (page.Rejected |> List.map _.Op) [ take ] "the DM screen's list of rejected ops has it"
              Expect.contains page.Resolution.Ops take "beside the ops asked for"

              Expect.equal
                  page.World.Items[ItemId "mira-dagger"].Holder
                  (HeldBy(CharacterId "mira"))
                  "and it stays hers"
          }

          testTask "a repair call that throws keeps the first answer (#341)" {
              let sent = System.Collections.Concurrent.ConcurrentQueue<unit>()

              // The first call answers with one op the rules refuse; every later call is an HTTP error.
              let http =
                  new HttpClient(
                      { new HttpMessageHandler() with
                          override _.SendAsync(_, _) =
                              sent.Enqueue()

                              let content =
                                  Json.serialize (
                                      answer [ AddLore "The rope is sound."; ChangeGold(world.Party.Head, -10000) ]
                                  )

                              let completion =
                                  Json.serialize
                                      {| id = "x"
                                         ``object`` = "chat.completion"
                                         created = 0
                                         model = Llm.defaults.Model
                                         choices =
                                          [ {| index = 0
                                               finish_reason = "stop"
                                               message =
                                                {| role = "assistant"
                                                   content = content |} |} ] |}

                              let status, body =
                                  if sent.Count = 1 then
                                      HttpStatusCode.OK, completion
                                  else
                                      HttpStatusCode.BadRequest, "{}"

                              Task.FromResult(
                                  new HttpResponseMessage(
                                      status,
                                      Content = new StringContent(body, Encoding.UTF8, "application/json")
                                  )
                              ) }
                  )

              let mechanics: Mechanics.Outcome =
                  { World = world
                    Rolls = []
                    Events = []
                    Attacked = Set.empty
                    Rested = false
                    Played = [] }

              let! kept =
                  Resolve.resolveStep
                      (Shared.create http Llm.defaults)
                      world
                      mechanics
                      []
                      "Mira pays for the rope and coils it"
                      [ { Actor = world.Party.Head
                          Intent = "coils the rope"
                          Kind = NoRoll "easy" } ]
                      (Rng.fixedRolls [ 4 ])
                      ignore
                      CancellationToken.None

              let (page: Resolve.Resolved) = Expect.wantOk kept "the page is kept"
              Expect.isGreaterThan sent.Count 1 "a repair was asked for"
              Expect.hasLength page.Rejected 1 "with the first answer's refusal"
              Expect.equal page.Resolution.Beat resolution.Beat "and its beat"
          }

          test "a hero's potion that a Heal was poured from is used up, with no repair (#530)" {
              let mira = CharacterId "mira"
              let potion = ItemId "potion-of-healing"

              let holding =
                  attempt
                      (context ())
                      world
                      false
                      (answer
                          [ CreateItem
                                { Name = "Potion of Healing"
                                  Description = ""
                                  Category = ItemCategory.Treasure
                                  SrdKey = None
                                  Worth = None
                                  Destination = Destination "mira"
                                  Quantity = 1 } ])
                  |> _.World

              let hp = holding.Characters[mira].Hp
              let hurt = Evolve.fold holding [ Damaged(mira, 5, Bludgeoning, "a fall", { hp with Current = 1 }) ]
              let pour = Heal(mira, "a healing potion", Light)

              let page = attempt (context ()) hurt false (answer [ pour ])
              Expect.isEmpty page.Rejected "no repair"
              Expect.isEmpty page.Dropped "nothing dropped"
              Expect.isGreaterThan page.World.Characters[mira].Hp.Current 1 "healed"
              Expect.contains page.Events (ItemDestroyed(potion, Potions.pouredReason)) "used up in the page's events"
              Expect.isTrue (page.World.Items[potion].Tags.Contains "destroyed") "and in its world"

              // On a round page too, though a round destroys no gear of a hero (#221): it was drunk.
              for name, context, ops in
                  [ "written twice", context (), [ pour; pour ]
                    "in a fight", { context () with RoundPage = true }, [ pour ] ] do
                  let page = attempt context hurt false (answer ops)
                  Expect.isGreaterThan page.World.Characters[mira].Hp.Current 1 $"{name}: healed"
                  Expect.isTrue (page.World.Items[potion].Tags.Contains "destroyed") $"{name}: used up"

              // Bought and drunk by a hero who is not hurt: it heals nothing, and it is gone.
              let bought =
                  CreateItem
                      { Name = "Potion of Healing"
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "mira"
                        Quantity = 1 }

              let page = attempt (context ()) world false (answer [ bought; pour ])
              Expect.isEmpty page.Rejected "drunk though not hurt: no repair"
              Expect.equal page.World.Characters[mira].Hp world.Characters[mira].Hp "and nothing healed"
              Expect.isTrue (page.World.Items[potion].Tags.Contains "destroyed") "and used up"

              let kept (page: Resolve.Attempt) = not (page.World.Items[potion].Tags.Contains "destroyed")
              Expect.isTrue (kept (attempt (context ()) holding false (answer [ pour ]))) "a refused Heal pours none"

              let bound = Heal(mira, "her wound is bound", Light)
              Expect.isTrue (kept (attempt (context ()) hurt false (answer [ bound ]))) "nor does a bandage"
          } ]
