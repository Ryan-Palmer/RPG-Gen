/// Dangers that arrive after a warning (#286, docs/design/dangers.md): who may be one, the warning, the answer, the
/// strike and every way it is let go, on the fixture story with its wolf turned Hostile.
module RPGGen.Core.Tests.DangersTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private wolfId = CharacterId "wolf"
let private here = LocationId "cliff-foot"
let private cave = LocationId "ledge-cave"
let private hostile = AttitudeChanged(wolfId, Hostile)

let private page number events : Page =
    { NotebookTests.blank with
        Number = number
        Events = events
        Narration = $"Page {number}." }

let private roundPage number = { page number [] with Round = Some 1 }

/// The opening (with these events after it), then the pages, each after the notebook step `Dangers.after` takes when
/// its answer is `sure`.
let private play (opening: Event list) (turns: (Page * bool) list) =
    turns
    |> List.fold
        (fun pages (next: Page, sure) ->
            let pages = pages @ [ next ]
            let danger, events = Dangers.after pages (Dangers.question pages) sure
            let notebook = (Evolve.ofPages pages).Notebook

            List.truncate (pages.Length - 1) pages
            @ [ { next with
                    Plotted = Some { notebook with Danger = danger }
                    Arced = Some events } ])
        [ { NotebookTests.blank with
              Events = setupEvents @ opening } ]

let private stageAfter pages = (Evolve.ofPages pages).Notebook.Danger |> Option.map _.Stage

let private success who =
    Checked(
        CharacterId who,
        SkillCheck Stealth,
        12,
        { Faces = [ 15 ]
          Kept = 15
          Modifier = 0
          Total = 15
          Advantage = Normal },
        true
    )

let private stalker = CharacterId "grey-stalker"

/// A clock's new foe on its way after page 1, not shown and so not made yet.
let private coming =
    let make =
        Some
            { Name = "Grey Stalker"
              Look = "a lean grey wolf"
              Kind = FoeKind "wolf" }

    play [] []
    @ [ { page 1 [] with
            Plotted =
                Some
                    { DmNotebook.Empty with
                        Danger =
                            Some
                                { Foe = stalker
                                  Stage = DangerStage.Coming("it finds their trail", 0, make) } } } ]

/// Play on from `pages` with these (page, sure) turns.
let private playOn pages turns =
    turns
    |> List.fold
        (fun pages (next: Page, sure) ->
            let pages = pages @ [ next ]
            let danger, events = Dangers.after pages (Dangers.question pages) sure

            List.truncate (pages.Length - 1) pages
            @ [ { next with
                    Plotted =
                        Some
                            { DmNotebook.Empty with
                                Danger = danger }
                    Arced = Some events } ])
        pages

[<Tests>]
let tests =
    testList
        "dangers"
        [ test
              "a foe already there: the page that shows the threat warns, no answer comes, then the page ends in a fight" {
              let warned = play [ hostile ] [ page 1 [], true ]
              Expect.equal (stageAfter warned) (Some(DangerStage.Warned 1)) "the page was the warning"
              Expect.isFalse (Dangers.strikes warned (Evolve.ofPages warned) []) "never on the page after the warning"

              let unanswered = play [ hostile ] [ page 1 [], true; page 2 [], true ]
              Expect.equal (stageAfter unanswered) (Some(DangerStage.Striking(1, 0))) "a sure no: it strikes next"
              let now = Evolve.ofPages unanswered
              Expect.isTrue (Dangers.strikes unanswered now []) "the page being written ends with the attack"

              let began, _ = Combat.ambush 7UL 3 now (Dangers.attack now)

              match began with
              | FightBegan fight :: _ ->
                  Expect.isTrue (fight.Order |> List.exists (fun one -> one.Id = wolfId)) "the wolf is in it"
              | other -> failwithf "no fight: %A" other

              let over = play [ hostile ] [ page 1 [], true; page 2 [], true; page 3 began, true ]
              Expect.equal (stageAfter over) (Some(DangerStage.Over 3)) "the danger ends with the fight"
          }

          test "an answer, or an answer nobody is sure of, ends it, and no new one comes for three pages" {
              let turns = [ page 1 [], true; page 2 [], false ]
              Expect.equal (stageAfter (play [ hostile ] turns)) (Some(DangerStage.Over 2)) "let go"

              let later = play [ hostile ] (turns @ [ for number in 3..5 -> page number [], true ])

              Expect.equal (stageAfter later) (Some(DangerStage.Over 2)) "rests on pages 3, 4 and 5"

              Expect.equal
                  (stageAfter (playOn later [ page 6 [], true ]))
                  (Some(DangerStage.Warned 6))
                  "and may come again on page 6"
          }

          test "a page that shows no threat begins nothing" {
              Expect.equal (stageAfter (play [ hostile ] [ page 1 [], false ])) None "no danger"
              Expect.isNone (Dangers.question (play [] [ page 1 [], true ])) "nothing asked when no one is Hostile"
              Expect.isNone (Dangers.question (play [ hostile ] [])) "nor after the opening"
          }

          test "the strike holds back for a won roll or a hero down, twice at most" {
              let ready = play [ hostile ] [ page 1 [], true; page 2 [], true ]
              let now = Evolve.ofPages ready
              Expect.isFalse (Dangers.strikes ready now [ success "mira" ]) "a hero won a roll"
              Expect.isTrue (Dangers.strikes ready now [ success "wolf" ]) "the foe's own roll is no answer"
              let down = Evolve.fold now [ LifeChanged(CharacterId "bram", Down) ]
              Expect.isFalse (Dangers.strikes ready down []) "a hero is down"
              Expect.isEmpty (Dangers.attack down) "nor if the page put one down"

              let once = playOn ready [ page 3 [], true ]
              Expect.equal (stageAfter once) (Some(DangerStage.Striking(1, 1))) "held back once"
              Expect.equal (stageAfter (playOn once [ page 4 [], true ])) (Some(DangerStage.Over 4)) "then let go"
          }

          test "it ends when the party has left, the foe is won over, the place is safe or a fight was fought" {
              let ends events = stageAfter (play [ hostile ] [ page 1 [], true; page 2 events, true ])

              let over = Some(DangerStage.Over 2)

              Expect.equal (ends [ PartyMoved(cave, [ CharacterId "mira"; CharacterId "bram" ]) ]) over "the party left"

              Expect.equal (ends [ AttitudeChanged(wolfId, Indifferent) ]) over "won over"
              Expect.equal (ends [ LifeChanged(wolfId, Down) ]) over "down"
              Expect.equal (ends [ PlaceJudged(here, true) ]) over "a safe place"

              let ready = play [ hostile ] [ page 1 [], true; page 2 [], true ]
              let left = Evolve.fold (Evolve.ofPages ready) [ CharacterMoved(wolfId, cave) ]
              Expect.isEmpty (Dangers.attack left) "the foe left on the strike page itself"

              let fought = playOn (play [ hostile ] [ page 1 [], true ]) [ roundPage 2, true; page 3 [], true ]
              Expect.equal (stageAfter fought) (Some(DangerStage.Over 3)) "the party attacked first: it had its fight"
              Expect.isNone (Dangers.question (fought @ [ page 4 []; page 5 [] ])) "and none begins this soon after"
          }

          test "only a small fight, never the story's own people, never in a safe place" {
              let asks events = Dangers.question (play (hostile :: events) [] @ [ page 1 [] ])

              Expect.isSome (asks []) "a wolf (50 XP) fits half of 100"

              let two =
                  { wolf world with
                      Id = CharacterId "wolf-2"
                      Attitude = Hostile }

              Expect.isNone (asks [ CharacterCreated two ]) "two do not"
              Expect.isNone (asks [ PlaceJudged(here, true) ]) "a safe place"
              Expect.isNone (asks [ LifeChanged(CharacterId "bram", Down) ]) "a hero down"

              let casters =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.map (fun _ one ->
                              if one.Kind = PlayerCharacter then { one with Class = Some "wizard" } else one) }

              Expect.isFalse (Dangers.suits casters (Some "skeleton")) "no skeleton against casters alone"
              Expect.isTrue (Dangers.suits casters (Some "wolf")) "a wolf is fair"
              Expect.isTrue (Dangers.suits world (Some "skeleton")) "with a fighter there it is fair too"
          }

          test "a foe in the next place counts only when the page names it, and is then moved here" {
              let away = [ hostile; CharacterMoved(wolfId, cave) ]
              Expect.isNone (Dangers.question (play away [] @ [ page 1 [] ])) "not on the page"

              let named =
                  { page 1 [] with
                      Narration = "The Wolf stands over them, hackles up." }

              let warned = play away [ named, true ]
              Expect.equal (stageAfter warned) (Some(DangerStage.Warned 1)) "the page was the warning"
              Expect.equal (wolf (Evolve.ofPages warned)).Location here "and the world has it here too"
          }

          test "a clock's foe is asked for again until a page shows it, three pages at most, then let go" {
              let shown = playOn coming [ page 2 [], false; page 3 [], true ]
              Expect.equal (stageAfter shown) (Some(DangerStage.Warned 3)) "the second page showed it"

              let twice = playOn coming [ page 2 [], false; page 3 [], false ]

              Expect.equal
                  (stageAfter twice
                   |> Option.bind (fun stage ->
                       match stage with
                       | DangerStage.Coming(_, tries, _) -> Some tries
                       | _ -> None))
                  (Some 2)
                  "one page left to show it"

              let never = playOn twice [ page 4 [], false ]
              Expect.equal (stageAfter never) (Some(DangerStage.Over 4)) "let go"
              Expect.isFalse ((Evolve.ofPages never).Characters.ContainsKey stalker) "and never made"
          }

          test "a clock's foe is judged by the world as it is when the clock fills, not when it was written" {
              let wolfComes = Arrival.Someone wolfId

              let stalkerComes =
                  Arrival.NewFoe
                      { Name = "Grey Stalker"
                        Look = "a lean grey wolf"
                        Kind = FoeKind "wolf" }

              let clock filled comes : ProgressClock =
                  { Name = "the-hunt"
                    Owner = None
                    Steps = [ "it wakes"; "it comes" ]
                    Comes = Some comes
                    Filled = filled
                    Every = 1
                    Waited = 0
                    Stopped = false }

              let withClock filled comes =
                  { DmNotebook.Empty with
                      Clocks = [ clock filled comes ] }

              // The clock is written at the opening and fills after a page with these events.
              let arriving comes events =
                  let opening = play (if comes = wolfComes then [ hostile ] else []) [] |> List.head

                  let pages =
                      [ { opening with
                            Plotted = Some(withClock 1 comes) }
                        { page 1 events with
                            Plotted = Some(withClock 2 comes) } ]

                  Dangers.arriving (withClock 1 comes) pages (Evolve.ofPages pages) |> Option.isSome

              let far = LocationId "far-away"

              let farPlace =
                  LocationCreated
                      { Id = far
                        Name = "Far Away"
                        Description = ""
                        Visual = ""
                        Exits = []
                        Tags = Set.empty }

              for name, comes, events, expected in
                  [ "there", wolfComes, [], true
                    "a new one", stalkerComes, [], true
                    "no room beside a foe already here", stalkerComes, [ hostile ], false
                    "dead", wolfComes, [ LifeChanged(wolfId, Dead) ], false
                    "down", wolfComes, [ LifeChanged(wolfId, Down) ], false
                    "befriended", wolfComes, [ AttitudeChanged(wolfId, Friendly) ], false
                    "held", wolfComes, [ ConditionAdded(wolfId, Restrained, None) ], false
                    "in the next place", wolfComes, [ CharacterMoved(wolfId, cave) ], true
                    "left far behind", wolfComes, [ farPlace; CharacterMoved(wolfId, far) ], false
                    "a new one left far behind", stalkerComes, [ farPlace; PartyMoved(far, []) ], false
                    "a party too weak for it now", stalkerComes, [ LifeChanged(CharacterId "bram", Dead) ], false ] do
                  Expect.equal (arriving comes events) expected name
          }

          test "a fight that starts first ends the danger at once: no strike, no note, nothing asked" {
              for pages in
                  [ play [ hostile ] [ page 1 [], true; page 2 [], true ]
                    play [ hostile ] [ page 1 [], true ]
                    coming ] do
                  let number = pages.Length
                  Expect.isSome (Dangers.live pages (Evolve.ofPages pages)) "in play before the fight"
                  let fought = pages @ [ roundPage number; roundPage (number + 1) ]
                  let now = Evolve.ofPages fought
                  Expect.isFalse (Dangers.strikes fought now []) "no second fight"
                  Expect.isNone (Dangers.live fought now) "and nobody is told of it"
                  Expect.isNone (Dangers.question (fought @ [ page (number + 2) [] ])) "nor asked"
          }

          test "a foe that is gone is in no note" {
              let warned = play [ hostile ] [ page 1 [], true ]
              let fell = Evolve.fold (Evolve.ofPages warned) [ LifeChanged(wolfId, Dead) ]
              Expect.isNone (Dangers.live warned fell) "dead"
          }

          test "a page nobody judged brings no strike" {
              let ready = play [ hostile ] [ page 1 [], true; page 2 [], true ]
              let lost = ready @ [ page 3 [] ]
              Expect.isTrue (Dangers.strikes ready (Evolve.ofPages ready) []) "judged: it strikes"
              Expect.isFalse (Dangers.strikes lost (Evolve.ofPages lost) []) "page 3's plot step was lost"
          }

          test "a hidden foe threatens no one, and a foe the page warned of is known to the players by any name" {
              let hidden = [ hostile; TagSet(Character wolfId, "hidden") ]
              Expect.isNone (Dangers.question (play hidden [] @ [ page 1 [] ])) "hidden"

              let made =
                  { wolf world with
                      Id = stalker
                      Name = "Grey Stalker"
                      Attitude = Hostile }

              let shown stage =
                  play [] []
                  @ [ { page 1 [] with
                          Narration = "Something lean and grey comes at them."
                          Arced = Some [ CharacterCreated made ]
                          Plotted =
                              Some
                                  { DmNotebook.Empty with
                                      Danger = stage |> Option.map (fun stage -> { Foe = stalker; Stage = stage }) } } ]

              let unknown pages = (PlayersView.unrevealed pages "" (Evolve.ofPages pages)).Contains(Character stalker)

              Expect.isTrue (unknown (shown None)) "made and not named: unknown"
              Expect.isFalse (unknown (shown (Some(DangerStage.Warned 1)))) "warned of: known"
          }

          test "only sure answers count, in both orders" {
              let odds yes no = Some(Map [ "YES", yes; "NO", no ])
              Expect.isTrue (Dangers.unanswered [ odds 0.05 0.9; odds 0.1 0.9 ]) "a sure no"
              Expect.isFalse (Dangers.unanswered [ odds 0.05 0.9; odds 0.4 0.6 ]) "unsure in one order: no strike"
              Expect.isFalse (Dangers.unanswered [ odds 0.05 0.9; None ]) "a lost answer: no strike"
              Expect.isTrue (Dangers.threatened [ odds 0.9 0.1; odds 0.95 0.05 ]) "a sure threat"
              Expect.isFalse (Dangers.threatened [ odds 0.9 0.1; odds 0.5 0.5 ]) "an unsure one is no warning"
          } ]
