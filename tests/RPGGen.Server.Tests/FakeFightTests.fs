/// The fake engine's canned fight and how a round shows (#102): the three round pages fold cleanly and keep Core's
/// invariants; the story view gives each round's dice a side, a turn and a round, and an order of battle in words;
/// the bound book heads a round page "Round N" and prints its notes grouped by turn.
module RPGGen.Server.Tests.FakeFightTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private inputs =
    [ "The wolves come out of the dusk: Mira draws her sword"
      "Mira strikes the grey wolf again"
      "Mira finishes the scarred wolf" ]

/// The fixture's opening, then the three round pages the fake fight writes after it.
let private fight: Store.Story =
    let opening = Fixture.story.Pages.Head

    let pages =
        inputs
        |> List.fold
            (fun (pages: Page list) input ->
                match FakeFight.next (Evolve.ofPages pages) pages.Length input with
                | Some(Ok page) -> pages @ [ page ]
                | Some(Error reason) -> failwith reason
                | None -> failwith $"no fight page for {input}")
            [ opening ]

    { Fixture.story with Pages = pages }

let private page number = fight.Pages[number]
let private view = StoryView.ofStory fight
let private dice number = view.Dice |> List.find (fun dice -> dice.Number = number)

[<Tests>]
let tests =
    testList
        "fake fight"
        [ test "only words about wolves start it, and the fixture's own turns are not fights" {
              let world = Evolve.ofPages [ Fixture.story.Pages.Head ]
              Expect.isNone (FakeFight.next world 1 "We search the old pier") "an ordinary turn"
              Expect.isSome (FakeFight.next world 1 "Wolves!") "the trigger"
              Expect.isTrue (Fixture.story.Pages |> List.forall _.Round.IsNone) "no round pages in the canned story"
          }

          test "three round pages that keep every invariant, and the fight is won" {
              fight.Pages
              |> List.pairwise
              |> List.iter (fun (previous, next) ->
                  let before =
                      Evolve.ofPages (fight.Pages |> List.takeWhile (fun page -> page.Number <= previous.Number))

                  let after = Evolve.fold before next.Events
                  Expect.isEmpty (Invariants.check before after) $"world after page {next.Number}"
                  Expect.isEmpty (Invariants.checkPage before next) $"page {next.Number}")

              Expect.equal (fight.Pages |> List.map _.Round) [ None; Some 1; Some 2; Some 3 ] "rounds 1 to 3"
              let world = Evolve.ofPages fight.Pages
              Expect.isNone world.Combat "the fight is over"
              Expect.contains (page 3).Events (FightEnded FightEnd.Won) "won"
              Expect.isTrue ((page 3).Events |> List.exists _.IsXpGained) "fight XP from Core"
              Expect.equal world.Characters[bram].Life Down "Bram is still down"
          }

          test "an avalanche kills the whole party by Core's rules and keeps every invariant (#126)" {
              let pages = Fixture.story.Pages
              let before = Evolve.ofPages pages
              Expect.isFalse (World.partyDead before) "alive at first"
              Expect.isNone (FakeFight.next before pages.Length "We walk on") "an ordinary turn"

              match FakeFight.next before pages.Length "An avalanche!" with
              | Some(Ok page) ->
                  Expect.isNone page.Round "not a fight page"
                  Expect.isEmpty (Invariants.checkPage before page) "the page is sound"
                  let after = Evolve.fold before page.Events
                  Expect.isEmpty (Invariants.check before after) "the world is sound"
                  Expect.isTrue (World.partyDead after) "the whole party is dead"

                  Expect.isTrue
                      (FakeFight.next after (pages.Length + 1) "Another avalanche" |> Option.exists _.IsError)
                      "nobody left to bury"
              | other -> failtestf "%A" other
          }

          test "a second fight gets its own wolf ids and plays through" {
              let finished = Evolve.ofPages fight.Pages
              let opening = fight.Pages.Length

              let again =
                  inputs
                  |> List.fold
                      (fun (pages: Page list) input ->
                          match FakeFight.next (Evolve.ofPages pages) pages.Length input with
                          | Some(Ok page) -> pages @ [ page ]
                          | Some(Error reason) -> failwith reason
                          | None -> failwith $"no fight page for {input}")
                      fight.Pages

              let world = Evolve.ofPages again
              let wolves = world.Characters.Values |> Seq.filter (fun character -> character.Name.EndsWith "Wolf")
              Expect.equal (Seq.length wolves) 4 "four wolves in all"
              Expect.equal (wolves |> Seq.map _.Id |> Seq.distinct |> Seq.length) 4 "no id used twice"
              Expect.isNone world.Combat "the second fight is won too"

              Expect.isEmpty (Invariants.check finished world) "the whole story stays sound"

              again
              |> List.skip opening
              |> List.iteri (fun index next ->
                  let before = Evolve.ofPages (again |> List.take (opening + index))
                  Expect.isEmpty (Invariants.checkPage before next) $"page {next.Number}")
          }

          test "round 1: initiative, a foe closing in, a defaulted member" {
              let round = page 1
              Expect.equal round.Defaulted (Some [ bram ]) "Bram had no order"

              Expect.equal
                  (round.Rolls
                   |> List.choose (function
                       | Initiative(who, _, total) -> Some(who, total)
                       | _ -> None))
                  [ [ mira ], 18; [ CharacterId "grey-wolf"; CharacterId "scarred-wolf" ], 14; [ bram ], 4 ]
                  "one shared roll for the wolves"

              Expect.isTrue (round.Rolls |> List.exists _.IsClosed) "the scarred wolf closes"
          }

          test "round 2: a skipped turn and a death save" {
              let round = page 2
              Expect.contains round.Rolls (Skipped(CharacterId "grey-wolf", "dead")) "the slain wolf loses its turn"

              Expect.isTrue
                  (round.Rolls
                   |> List.exists (function
                       | DeathSave(who, _, _) -> who = bram
                       | _ -> false))
                  "Bram's death save"

              // Core's rules (#26): a 13 is one success, kept on his sheet after the fight is won.
              let after = Evolve.ofPages fight.Pages
              Expect.isNone after.Combat "the fight is over"

              Expect.equal
                  after.Characters[bram].DeathSaves
                  (Some { Successes = 1; Failures = 0 })
                  "the tally outlives it"
          }

          test "round dice carry side, turn and round; other pages' do not" {
              let first = dice 1
              Expect.equal first.Round (Some 1) "the page's round"
              let initiative = first.Rolls |> List.filter (fun roll -> roll.Outcome = "initiative")

              Expect.equal
                  (initiative |> List.map _.Who)
                  [ "Mira"; "Grey Wolf, Scarred Wolf"; "Bram" ]
                  "initiative first"

              Expect.isTrue (initiative |> List.forall _.Turn.IsNone) "initiative is no one's turn"
              Expect.equal (initiative |> List.map _.Side) [ Some "party"; Some "foe"; Some "party" ] "sides"

              let turns = first.Rolls |> List.choose _.Turn

              Expect.equal
                  turns
                  [ "mira"; "grey-wolf"; "scarred-wolf" ]
                  "turns in initiative order (Bram's dodge rolls nothing)"

              Expect.isTrue (first.Rolls |> List.forall (fun roll -> roll.Round = Some 1)) "every roll knows its round"

              Expect.isTrue
                  (first.Rolls |> List.exists (fun roll -> roll.Outcome = "closed" && roll.Faces.IsEmpty))
                  "a closed turn has no die"

              let opening = dice 0
              Expect.isNone opening.Round "no round off a fight"
              Expect.isNone opening.Order "no order of battle off a fight"

              let ordinary = StoryView.ofStory Fixture.story

              Expect.isTrue
                  (ordinary.Dice
                   |> List.forall (fun dice ->
                       dice.Rolls
                       |> List.forall (fun roll -> roll.Side.IsNone && roll.Turn.IsNone && roll.Round.IsNone)))
                  "ordinary pages' dice are unchanged"
          }

          test "a saving throw forced on someone stays in the turn that forced it" {
              let save =
                  Checked(
                      bram,
                      SavingThrow Constitution,
                      12,
                      { Faces = [ 9 ]
                        Kept = 9
                        Modifier = 2
                        Total = 11
                        Advantage = Normal },
                      false
                  )

              let withSave =
                  { fight with
                      Pages =
                          fight.Pages
                          |> List.map (fun page ->
                              if page.Number = 1 then
                                  let rolls = page.Rolls

                                  let greyBite =
                                      rolls
                                      |> List.findIndex (function
                                          | Attacked(who, _, _, _, _, _, _, _) -> who = CharacterId "grey-wolf"
                                          | _ -> false)

                                  { page with
                                      Rolls = List.insertAt (greyBite + 1) save rolls }
                              else
                                  page) }

              let rolls = (StoryView.ofStory withSave).Dice[1].Rolls
              let saveView = rolls |> List.find (fun roll -> roll.What = "Constitution saving throw")
              Expect.equal saveView.Turn (Some "grey-wolf") "part of the wolf's turn"
              Expect.equal saveView.Side (Some "party") "but Bram's seal"

              Expect.equal
                  (rolls |> List.choose _.Turn |> List.distinct)
                  [ "mira"; "grey-wolf"; "scarred-wolf" ]
                  "no extra turn"
          }

          test "a foe's save against the ward of Sanctuary stands in its own turn" {
              let save =
                  Checked(
                      CharacterId "grey-wolf",
                      SavingThrow Wisdom,
                      13,
                      { Faces = [ 9 ]
                        Kept = 9
                        Modifier = 1
                        Total = 10
                        Advantage = Normal },
                      true
                  )

              let ward =
                  FeatureStarted(
                      bram,
                      { Feature = Spelled("sanctuary", CharacterId "mira")
                        Ends = None
                        EndsAfterRound = None }
                  )

              let withSave =
                  { fight with
                      Pages =
                          fight.Pages
                          |> List.map (fun page ->
                              if page.Number = 1 then
                                  let greyBite =
                                      page.Rolls
                                      |> List.findIndex (function
                                          | Attacked(who, _, _, _, _, _, _, _) -> who = CharacterId "grey-wolf"
                                          | _ -> false)

                                  { page with
                                      Rolls = List.insertAt greyBite save page.Rolls
                                      // Gone when the page ends: the badges of old pages stay where they were.
                                      Events =
                                          page.Events
                                          @ [ ward
                                              FeatureEnded(
                                                  bram,
                                                  Spelled("sanctuary", CharacterId "mira"),
                                                  "it is over"
                                              ) ] }
                              else
                                  page) }

              let rolls = (StoryView.ofStory withSave).Dice[1].Rolls
              let saveView = rolls |> List.find (fun roll -> roll.What = "Wisdom saving throw")
              Expect.equal saveView.Turn (Some "grey-wolf") "the wolf's own turn"
          }

          test "a hero with no order is marked with what code had them do (#301)" {
              let marks (story: Store.Story) (number: int) =
                  (StoryView.ofStory story).Dice
                  |> List.find (fun dice -> dice.Number = number)
                  |> _.Order
                  |> Option.defaultValue []
                  |> List.choose (fun combatant -> combatant.Defaulted |> Option.map (fun did -> combatant.Name, did))

              Expect.equal (marks fight 1) [ "Bram", "kept on guard" ] "no last attack to repeat"
              Expect.equal (marks fight 2) [] "Mira was named, Bram went down"

              // Round 2 as Core plays it with no orders at all, after `lastRound`.
              let before = fight.Pages |> List.truncate 2

              let coreRound (lastRound: PlannedAction list) =
                  let play =
                      Combat.playRoundWith None 3UL 2 (Evolve.ofPages before) [] lastRound []
                      |> Option.defaultWith (fun () -> failwith "no fight to play")

                  let round =
                      { page 1 with
                          Number = 2
                          Actions = play.Orders
                          Rolls = play.Outcome.Rolls
                          Defaulted = Some play.Defaulted
                          Events = play.Outcome.Events }

                  marks
                      { fight with
                          Pages = before @ [ round ] }
                      2

              Expect.equal
                  (coreRound (page 1).Actions)
                  [ "Mira", "pressed the attack"; "Bram", "kept on guard" ]
                  "Mira's last foe still stands; Bram had no attack to repeat"

              Expect.equal (coreRound []) [ "Mira", "kept on guard"; "Bram", "kept on guard" ] "nothing to repeat"

              // An attack cantrip is repeated like a blow (#423), with an attack roll of the caster's or a save of the foe's.
              let start =
                  let world = Evolve.ofPages before
                  let caster = world.Characters[mira]
                  let known = Set [ "fire-bolt"; "sacred-flame" ]

                  { world with
                      Characters =
                          world.Characters.Add(
                              mira,
                              { caster with
                                  Class = Some "cleric"
                                  Spells = Some known }
                          ) }

              for spell in Set.toList start.Characters[mira].Spells.Value do
                  let last =
                      { Actor = mira
                        Intent = "Mira casts at the wolf"
                        Kind = Cast(SpellId spell, [ CharacterId "scarred-wolf" ]) }

                  let play =
                      Combat.playRoundWith None 3UL 2 start [] [ last ] []
                      |> Option.defaultWith (fun () -> failwith "no fight to play")

                  let round =
                      { page 1 with
                          Number = 2
                          Actions = play.Orders
                          Rolls = play.Outcome.Rolls
                          Defaulted = Some play.Defaulted
                          Events = play.Outcome.Events }

                  let shown (page: Page) =
                      (StoryView.pageDice id (Evolve.fold start page.Events) start page).Order
                      |> Option.defaultValue []
                      |> List.tryPick (fun combatant -> if combatant.Name = "Mira" then combatant.Defaulted else None)

                  Expect.equal (shown round) (Some "pressed the attack") $"{spell}: {play.Outcome.Rolls}"

                  let fell =
                      { round with
                          Rolls = Skipped(mira, "down") :: (round.Rolls |> List.filter (_.IsAttacked >> not)) }

                  Expect.isNone (shown fell) $"{spell}: a lost turn has no mark"

              let lost =
                  { page 1 with
                      Rolls =
                          (page 1).Rolls
                          |> List.map (function
                              | Unrolled who when who = bram -> Skipped(who, "stunned")
                              | roll -> roll) }

              Expect.equal (marks { fight with Pages = [ page 0; lost ] } 1) [] "a lost turn is no guard"
          }

          test "the order of battle: names in initiative order, health in words, the defaulted marked" {
              let words (number: int) =
                  (dice number).Order
                  |> Option.defaultValue []
                  |> List.map (fun combatant -> combatant.Name, combatant.Side, combatant.Health)

              Expect.equal
                  (words 1)
                  [ "Mira", "party", "unhurt"
                    "Grey Wolf", "foe", "bloodied"
                    "Scarred Wolf", "foe", "unhurt"
                    "Bram", "party", "hurt" ]
                  "round 1"

              Expect.equal
                  (words 2 |> List.map (fun (name, _, health) -> name, health))
                  [ "Mira", "unhurt"; "Grey Wolf", "dead"; "Scarred Wolf", "unhurt"; "Bram", "down" ]
                  "round 2"

              Expect.equal
                  (words 3 |> List.map (fun (name, _, health) -> name, health))
                  [ "Mira", "unhurt"; "Grey Wolf", "dead"; "Scarred Wolf", "dead"; "Bram", "down" ]
                  "a won fight still shows its order"
          }

          test "each foe's distance as the page ends, in the prompts' words; none for the party or the dead (#198)" {
              let zones (number: int) =
                  (dice number).Order
                  |> Option.defaultValue []
                  |> List.map (fun combatant -> combatant.Name, combatant.Zone)

              Expect.equal
                  (zones 1)
                  [ "Mira", None; "Grey Wolf", Some "close"; "Scarred Wolf", Some "a move away"; "Bram", None ]
                  "round 1: the scarred wolf closed from far off"

              Expect.equal
                  (zones 2)
                  [ "Mira", None; "Grey Wolf", None; "Scarred Wolf", Some "close"; "Bram", None ]
                  "round 2"
          }

          test "a fight saved before zones shows no distance (#198)" {
              // Round 1 as a story from before zones would hold it: no zone in the order, no zone changes.
              let unzoned =
                  (page 1).Events
                  |> List.choose (function
                      | FightBegan combat ->
                          Some(
                              FightBegan
                                  { combat with
                                      Order = combat.Order |> List.map (fun combatant -> { combatant with Zone = None }) }
                          )
                      | ZoneChanged _ -> None
                      | event -> Some event)

              let before = Evolve.ofPages (fight.Pages |> List.take 1)
              let order = (StoryView.pageDice id before before { page 1 with Events = unzoned }).Order

              Expect.equal
                  (order |> Option.defaultValue [] |> List.map _.Zone |> List.distinct)
                  [ None ]
                  "no distance for anyone"

              Expect.isFalse
                  (System.Text.Json.JsonSerializer.Serialize(order, Json.options).Contains "Zone")
                  "no Zone field when there is none"
          }

          test "no hit points, seed or hidden state reach the order of battle" {
              let json = System.Text.Json.JsonSerializer.Serialize((dice 1).Order, Json.options)
              Expect.isFalse (json.Contains "Hp") "no hit points"
              Expect.isFalse (json.Contains "Initiative") "no initiative totals beyond the dice"
          }

          test "a hidden combatant is left out of the order of battle" {
              let hidden =
                  { fight with
                      Pages =
                          fight.Pages
                          |> List.map (fun page ->
                              if page.Number = 1 then
                                  { page with
                                      Events =
                                          page.Events
                                          @ [ TagSet(EntityRef.Character(CharacterId "scarred-wolf"), "hidden") ] }
                              else
                                  page) }

              let order = (StoryView.ofStory hidden).Dice[1].Order |> Option.defaultValue [] |> List.map _.Name
              Expect.equal order [ "Mira"; "Grey Wolf"; "Bram" ] "the hidden wolf is not shown"
          }

          test "the bound book: Round N, the order of battle, and notes grouped by turn" {
              let html =
                  Bound.document
                      { Pictures = (fun _ -> None)
                        Download = None }
                      view

              let first = Fixture.section "page-1" html
              Expect.stringContains first "<p class=\"round-head\">Round 1</p>" "the round over the action"

              Expect.stringContains
                  first
                  "Order of battle: Mira (unhurt), Grey Wolf (bloodied, close), Scarred Wolf (unhurt, a move away), Bram (hurt)"
                  "the order"

              Expect.stringContains
                  first
                  "<div class=\"turn turn-initiative\"><p class=\"turn-head\">Initiative</p>"
                  "initiative first, headed"
              // The three note branches round pages brought (#95): initiative, a closed turn, a skipped turn.
              Expect.stringContains first "Grey Wolf, Scarred Wolf</span>, initiative: 12 +2 = 14." "an initiative note"

              Expect.stringContains
                  first
                  "Scarred Wolf</span> closes on Bram (the turn spent closing the distance)."
                  "a closed note"

              Expect.stringContains first "<div class=\"turn turn-foe\">" "a foe's turn set apart"

              let second = Fixture.section "page-2" html
              Expect.stringContains second "Grey Wolf</span> loses the turn (dead)." "a skipped note"

              Expect.stringContains
                  second
                  "Bram</span>, death saving throw: 13 +0 = 13 against DC 10."
                  "a death save reads like a roll"

              let initiativeAt = first.IndexOf "turn-initiative"
              let miraTurnAt = first.IndexOf "Mira</span>, attacks"
              Expect.isLessThan initiativeAt miraTurnAt "initiative before the turns"
              Expect.isFalse ((Fixture.section "page-0" html).Contains "round-head") "no round head off a fight"
          } ]
