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

let private failing: D20 =
    { Faces = [ 3 ]
      Kept = 3
      Modifier = 0
      Total = 3
      Advantage = Normal }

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
        [ test "a waiting event is held by a danger that can still go on, and by none that is over (#288)" {
              let warned = play [ hostile ] [ page 1 [], true ]
              let world = Evolve.ofPages warned
              Expect.isTrue (Arrival.busy warned world) "warned"

              let over =
                  { world with
                      Notebook.Danger =
                          world.Notebook.Danger
                          |> Option.map (fun danger ->
                              { danger with
                                  Stage = DangerStage.Over 1 }) }

              Expect.isFalse (Arrival.busy warned over) "over: the notebook keeps it, and it holds nothing"

              // The notebook does not move on a round page, so its stage still reads as warned.
              let fought = warned @ [ roundPage 2 ]
              Expect.isFalse (Arrival.busy fought (Evolve.ofPages fought)) "a fight has ended it"
          }

          test
              "a foe already there: the page that shows the threat warns, no answer comes, then the page ends in a fight" {
              let warned = play [ hostile ] [ page 1 [], true ]
              Expect.equal (stageAfter warned) (Some(DangerStage.Warned 1)) "the page was the warning"

              Expect.isFalse
                  (Dangers.strikes warned (Evolve.ofPages warned) [] [])
                  "never on the page after the warning"

              let unanswered = play [ hostile ] [ page 1 [], true; page 2 [], true ]
              Expect.equal (stageAfter unanswered) (Some(DangerStage.Striking(1, 0))) "a sure no: it strikes next"
              let now = Evolve.ofPages unanswered
              Expect.isTrue (Dangers.strikes unanswered now [] []) "the page being written ends with the attack"

              Expect.isTrue
                  ((PartyMove.press warned (Evolve.ofPages warned) [] [] cave).IsSome)
                  "the button leads away from a warning (#435)"

              Expect.isFalse ((PartyMove.press unanswered now [] [] cave).IsSome) "and not from the attack"

              let began, _ = Combat.ambush 7UL 3 now (Dangers.attack now [])

              match began with
              | FightBegan fight :: _ ->
                  Expect.isTrue (fight.Order |> List.exists (fun one -> one.Id = wolfId)) "the wolf is in it"
              | other -> failwithf "no fight: %A" other

              let over = play [ hostile ] [ page 1 [], true; page 2 [], true; page 3 began, true ]
              Expect.equal (stageAfter over) (Some(DangerStage.Over 3)) "the danger ends with the fight"
          }

          test
              "an answer, or an answer nobody is sure of, ends it on the next page, and no new one comes for three pages" {
              let turns = [ page 1 [], true; page 2 [], false ]
              let givingWay = play [ hostile ] turns
              Expect.equal (stageAfter givingWay) (Some(DangerStage.GivingWay 2)) "the next page tells that it ends"
              Expect.isNone (Dangers.question (givingWay @ [ page 3 [] ])) "nothing more is asked about it"
              Expect.isFalse (Dangers.strikes givingWay (Evolve.ofPages givingWay) [] []) "and it does not strike"
              Expect.isTrue (Arrival.busy givingWay (Evolve.ofPages givingWay)) "no event lands on that page"

              let later = play [ hostile ] (turns @ [ for number in 3..6 -> page number [], true ])

              Expect.equal (stageAfter later) (Some(DangerStage.Over 3)) "rests on pages 4, 5 and 6"

              Expect.equal
                  (stageAfter (playOn later [ page 7 [], true ]))
                  (Some(DangerStage.Warned 7))
                  "and may come again on page 7"
          }

          test "who gives way goes off, stands down or hangs back, and the story's own hold back (#570)" {
              let ready = play [ hostile ] [ page 1 [], true; page 2 [], false ]
              let now = Evolve.ofPages ready
              Expect.equal (Dangers.givesWay ready now [] []) (Some Dangers.Reason.Before) "as this page closes"

              let gone = Dangers.yielding ready now [] Dangers.Reason.Before

              match gone with
              | [ who, Dangers.Yields.Goes toward ] ->
                  Expect.equal who wolfId "the wolf"
                  let after = Evolve.fold now (Dangers.yielded gone)
                  Expect.equal after.Characters[wolfId].Location toward "it went"
                  Expect.isFalse (Dangers.mayThreaten after.Characters[wolfId]) "and is never a danger again"
              | other -> failwithf "a beast goes off: %A" other

              let shut =
                  { now with
                      Locations = now.Locations |> Map.map (fun _ place -> { place with Exits = [] }) }

              Expect.equal
                  (Dangers.yielding ready shut [] Dangers.Reason.Before)
                  [ wolfId, Dangers.Yields.HangsBack ]
                  "with no way out it hangs back"

              let person =
                  { now with
                      Characters =
                          now.Characters
                          |> Map.map (fun id one -> if id = wolfId then { one with StatBlock = Some "bandit" } else one) }

              let talking =
                  [ { Actor = CharacterId "mira"
                      Intent = "talk"
                      Kind = Check("", SkillCheck Persuasion, Medium, Normal, None) } ]

              Expect.isTrue
                  (Dangers.yielding ready person [] Dangers.Reason.Before |> List.forall (snd >> _.IsGoes))
                  "a person goes off too"

              let stands = Dangers.yielding ready person talking Dangers.Reason.Before
              Expect.equal stands [ wolfId, Dangers.Yields.StandsDown ] "but stays when the party is talking with them"

              Expect.equal
                  (Evolve.fold person (Dangers.yielded stands)).Characters[wolfId].Attitude
                  Indifferent
                  "and is no enemy now"

              let struck = Attacked(CharacterId "mira", wolfId, "dagger", failing, 12, false, false, 0)
              Expect.isNone (Dangers.givesWay ready now [] [ struck ]) "not from a hero who strikes at it"
              let won = Evolve.fold now [ AttitudeChanged(wolfId, Indifferent) ]

              Expect.isEmpty
                  (Dangers.yielding ready won [] Dangers.Reason.Before)
                  "nor when the page won it over already"
          }

          test "a page that shows no threat begins nothing" {
              Expect.equal (stageAfter (play [ hostile ] [ page 1 [], false ])) None "no danger"
              Expect.isNone (Dangers.question (play [] [ page 1 [], true ])) "nothing asked when no one is Hostile"
              Expect.isNone (Dangers.question (play [ hostile ] [])) "nor after the opening"
          }

          test "the strike holds back for a won roll or a hero down, twice at most" {
              let ready = play [ hostile ] [ page 1 [], true; page 2 [], true ]
              let now = Evolve.ofPages ready
              Expect.isFalse (Dangers.strikes ready now [] [ success "mira" ]) "a hero won a roll"
              Expect.isTrue (Dangers.strikes ready now [] [ success "wolf" ]) "the foe's own roll is no answer"

              let look = Checked(CharacterId "mira", SkillCheck Perception, 12, { failing with Total = 15 }, true)
              Expect.isTrue (Dangers.strikes ready now [] [ look ]) "nor is a look (#570)"
              let down = Evolve.fold now [ LifeChanged(CharacterId "bram", Down) ]
              Expect.isFalse (Dangers.strikes ready down [] []) "a hero is down"
              Expect.isEmpty (Dangers.attack down []) "nor if the page put one down"

              let once = playOn ready [ page 3 [], true ]
              Expect.equal (stageAfter once) (Some(DangerStage.Striking(1, 1))) "held back once"

              Expect.equal
                  (stageAfter (playOn once [ page 4 [], true ]))
                  (Some(DangerStage.GivingWay 4))
                  "then it gives way"
          }

          test "it waits, warned of, for as long as half the heroes have less than half their hit points" {
              let start = Evolve.fold Evolve.empty setupEvents
              let heroes = World.heroes start

              let hurt count =
                  [ for hero in List.truncate count heroes ->
                        Damaged(
                            hero.Id,
                            hero.Hp.Max / 2 + 1,
                            Slashing,
                            "a blow",
                            { hero.Hp with
                                Current = hero.Hp.Max - hero.Hp.Max / 2 - 1 }
                        ) ]

              let worn = (heroes.Length + 1) / 2
              Expect.isFalse (Dangers.isWorn start) "whole"
              Expect.isTrue (Dangers.isWorn (Evolve.fold start (hurt worn))) "half of them"

              let waiting =
                  play
                      [ hostile ]
                      [ page 1 (hurt worn), true
                        for number in 2..7 do
                            page number [], true ]

              Expect.equal
                  (stageAfter waiting)
                  (Some(DangerStage.Warned 7))
                  "no answer for six pages, and it only waits"

              Expect.isFalse (Dangers.strikes waiting (Evolve.ofPages waiting) [] []) "no strike"

              let healed =
                  [ for hero in heroes -> Healed(hero.Id, hero.Hp.Max, { hero.Hp with Current = hero.Hp.Max }) ]

              let ready = playOn waiting [ page 8 healed, true ]
              Expect.isTrue (stageAfter ready |> Option.exists _.IsStriking) "fit again: as ever"

              // Hurt by something else on the page that would end in the attack.
              let world = Evolve.fold (Evolve.ofPages ready) (hurt worn)
              Expect.isTrue (Dangers.strikes ready (Evolve.ofPages ready) [] []) "the control"
              Expect.isFalse (Dangers.strikes ready world [] []) "not told"
              Expect.isEmpty (Dangers.attack world []) "nor begun"
          }

          test "casters alone with no slot left are worn out too" {
              let start = Evolve.fold Evolve.empty setupEvents

              let casters left =
                  { start with
                      Characters =
                          start.Characters
                          |> Map.map (fun _ one ->
                              if one.Kind = PlayerCharacter then
                                  { one with
                                      Class = Some "wizard"
                                      Resources =
                                          Map
                                              [ "spell-slots-1",
                                                { Current = left
                                                  Max = 2
                                                  Recharge = OnLongRest } ] }
                              else
                                  one) }

              Expect.isFalse (Dangers.isWorn (casters 1)) "a slot each"
              Expect.isTrue (Dangers.isWorn (casters 0)) "none"

              let withRogue =
                  let world = casters 0

                  let rogue =
                      { world.Characters[world.Party.Head] with
                          Class = Some "rogue" }

                  { world with
                      Characters = world.Characters.Add(rogue.Id, rogue) }

              Expect.isFalse (Dangers.isWorn withRogue) "one of them has a blade"
          }

          test "it ends when the party has left, the foe is won over or a fight was fought" {
              let ends events = stageAfter (play [ hostile ] [ page 1 [], true; page 2 events, true ])

              let over = Some(DangerStage.Over 2)

              Expect.equal (ends [ PartyMoved(cave, [ CharacterId "mira"; CharacterId "bram" ]) ]) over "the party left"

              Expect.equal (ends [ AttitudeChanged(wolfId, Indifferent) ]) over "won over"
              Expect.equal (ends [ LifeChanged(wolfId, Down) ]) over "down"

              let ready = play [ hostile ] [ page 1 [], true; page 2 [], true ]
              let left = Evolve.fold (Evolve.ofPages ready) [ CharacterMoved(wolfId, cave) ]
              Expect.isEmpty (Dangers.attack left []) "the foe left on the strike page itself"

              let fought = playOn (play [ hostile ] [ page 1 [], true ]) [ roundPage 2, true; page 3 [], true ]
              Expect.equal (stageAfter fought) (Some(DangerStage.Over 3)) "the party attacked first: it had its fight"
              Expect.isNone (Dangers.question (fought @ [ page 4 []; page 5 [] ])) "and none begins this soon after"
          }

          test "only a small fight, never the story's own people" {
              let asks events = Dangers.question (play (hostile :: events) [] @ [ page 1 [] ])

              Expect.isSome (asks []) "a wolf (50 XP) fits half of 100"

              let two =
                  { wolf world with
                      Id = CharacterId "wolf-2"
                      Attitude = Hostile }

              Expect.isNone (asks [ CharacterCreated two ]) "two do not"
              Expect.isNone (asks [ LifeChanged(CharacterId "bram", Down) ]) "a hero down"
          }

          test "doing what the foe asked ends the danger with no roll, on the answer page and on the strike page (#492)" {
              let mira = CharacterId "mira"

              let act kind : PlannedAction =
                  { Actor = mira
                    Intent = "Mira tries to explain."
                    Kind = kind }

              let words against = act (Check("", SkillCheck Persuasion, Medium, Normal, against))

              let warned = play [ hostile ] [ page 1 [], true ]
              let world = Evolve.ofPages warned
              let settle actions = Dangers.settleObeyed world wolfId actions
              let settled = settle [ words None ] |> List.head
              Expect.equal settled.Kind (NoRoll Dangers.ObeyedReason) "words to nobody named"
              Expect.isTrue (Dangers.obeyed [ settled ]) "read back from the page's acts"

              let toBram = words (Some(ObstacleId "bram"))
              let theft = act (Check("", SkillCheck SleightOfHand, Medium, Normal, None))

              Expect.equal
                  (settle [ toBram; theft ] |> List.truncate 2)
                  [ toBram; theft ]
                  "words to somebody else and other acts keep their rolls"

              Expect.equal
                  (settle [ toBram; theft ] |> List.map _.Kind |> List.skip 2)
                  [ NoRoll Dangers.ObeyedReason ]
                  "and the answer that the Interpreter left out is an act of its own"

              let looks = act (Check("", SkillCheck Perception, Medium, Normal, None))
              let sneaks = act (Check("", SkillCheck Stealth, Medium, Normal, None))
              let shoves = act (Contest(SkillCheck Athletics, wolfId, SkillCheck Athletics))
              Expect.isTrue (Dangers.mayBeObeyed world wolfId [ looks ]) "so it is asked about beside a look"

              for name, sly in [ "a theft", theft; "a sneak", sneaks; "a shove", shoves ] do
                  Expect.isFalse (Dangers.mayBeObeyed world wolfId [ looks; sly ]) $"but {name} alone is no answer"
                  Expect.isTrue (Dangers.mayBeObeyed world wolfId [ words None; sly ]) $"{name} beside words: asked"


              Expect.isFalse
                  (Dangers.mayBeObeyed world wolfId [ act (Impossible "no such thing") ])
                  "but not of an act that cannot be"

              let drink = act (NoRoll "drinks")

              Expect.equal
                  (settle [ drink; words None ])
                  [ drink; settled ]
                  "another act beside the words is left alone"

              let handed = settle [ drink ] |> List.head
              Expect.isTrue (Dangers.obeyed [ handed ]) "with no words, the act without a roll is the answer"
              Expect.equal handed.Intent drink.Intent "known by the same intent"

              let both =
                  settle
                      [ words None
                        { words None with
                            Actor = CharacterId "bram" } ]

              Expect.equal (Helping.joined world both) both "two who answer are not one roll and a help"

              let attack = act (Attack(wolfId, None))
              Expect.isTrue (Dangers.mayBeObeyed world wolfId [ words None ]) "asked about words"
              Expect.isFalse (Dangers.mayBeObeyed world wolfId [ words None; attack ]) "never when a hero strikes"
              let asleep = Evolve.fold world [ ConditionAdded(mira, Unconscious, None) ]
              Expect.isFalse (Dangers.mayBeObeyed asleep wolfId [ words None ]) "nor for one who cannot act"

              let ends (pages: Page list) =
                  let now = Evolve.ofPages pages

                  let next =
                      { page pages.Length [] with
                          Actions = [ settled ] }

                  Expect.equal (Dangers.givesWay pages now [ settled ] []) (Some Dangers.Reason.Won) "it gives way"
                  Expect.isFalse (Dangers.strikes pages now [ settled ] []) "and does not strike"
                  let after = playOn pages [ next, true ]
                  Expect.equal (stageAfter after) (Some(DangerStage.Over next.Number)) "over"

              ends warned
              let ready = play [ hostile ] [ page 1 [], true; page 2 [], true ]
              Expect.isTrue (Dangers.strikes ready (Evolve.ofPages ready) [ words None ] []) "the control: it strikes"
              ends ready
          }

          test "in a safe place a foe who is already there threatens and strikes, and nobody comes to (#575)" {
              let safe = [ hostile; PlaceJudged(here, true) ]
              let ready = play safe [ page 1 [], true; page 2 [], true ]
              Expect.equal (stageAfter (play safe [ page 1 [], true ])) (Some(DangerStage.Warned 1)) "it threatens"
              Expect.equal (stageAfter ready) (Some(DangerStage.Striking(1, 0))) "unanswered: it strikes next"

              let world = Evolve.ofPages ready
              Expect.isTrue (Dangers.strikes ready world [] []) "on this page"
              Expect.isNonEmpty (Dangers.attack world []) "the fight"
              Expect.isEmpty (Dangers.attack world [ CharacterMoved(wolfId, here) ]) "one who came on the page does not"

              let judged = play [ hostile ] [ page 1 [], true; page 2 [ PlaceJudged(here, true) ], true ]

              Expect.equal
                  (stageAfter judged)
                  (Some(DangerStage.Striking(1, 0)))
                  "judged safe on the way: it stands there"

              Expect.isFalse
                  (Dangers.mayBegin (play safe [ page 1 [], false ]) (Evolve.ofPages ready))
                  "none is brought"

              let away = CharacterMoved(wolfId, cave) :: safe
              let comes = play away [ page 1 [ CharacterMoved(wolfId, here) ], true ]
              Expect.isNone (stageAfter comes) "it has just come: no danger on that page"

              let next =
                  { page 1 [] with
                      Narration = "The Wolf stands over them, hackles up." }

              Expect.isNone (Dangers.question (play away [] @ [ next ])) "one next door is not brought"

              let followed =
                  play
                      [ hostile; PlaceJudged(cave, true) ]
                      [ page 1 [], true
                        page
                            2
                            [ PartyMoved(cave, [ CharacterId "mira"; CharacterId "bram" ])
                              CharacterMoved(wolfId, cave) ],
                        true ]

              Expect.equal (stageAfter followed) (Some(DangerStage.GivingWay 2)) "one who follows them there gives way"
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

          test "a fight that starts first ends the danger at once: no strike, no note, nothing asked" {
              for pages in
                  [ play [ hostile ] [ page 1 [], true; page 2 [], true ]; play [ hostile ] [ page 1 [], true ] ] do
                  let number = pages.Length
                  Expect.isSome (Dangers.live pages (Evolve.ofPages pages)) "in play before the fight"
                  let fought = pages @ [ roundPage number; roundPage (number + 1) ]
                  let now = Evolve.ofPages fought
                  Expect.isFalse (Dangers.strikes fought now [] []) "no second fight"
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
              Expect.isTrue (Dangers.strikes ready (Evolve.ofPages ready) [] []) "judged: it strikes"
              Expect.isFalse (Dangers.strikes lost (Evolve.ofPages lost) [] []) "page 3's plot step was lost"
          }

          test "a hidden foe threatens no one" {
              let hidden = [ hostile; TagSet(Character wolfId, "hidden") ]
              Expect.isNone (Dangers.question (play hidden [] @ [ page 1 [] ])) "hidden"
          }

          test "a foe that cannot attack does not strike, nor is one a danger" {
              let ready = play [ hostile ] [ page 1 [], true; page 2 [], true ]
              let now = Evolve.ofPages ready
              Expect.isNonEmpty (Dangers.attack now []) "able: it strikes"

              let unable =
                  [ for condition in [ Unconscious; Paralyzed; Stunned; Restrained; Charmed ] do
                        ConditionAdded(wolfId, condition, None)
                    for tag in [ "captured"; "bound"; "hidden"; "asleep"; "trapped-in-rubble" ] do
                        TagSet(Character wolfId, tag) ]

              for event in unable do
                  Expect.isEmpty (Dangers.attack (Evolve.fold now [ event ]) []) $"no strike: {event}"
                  Expect.isNone (Dangers.question (play [ hostile; event ] [] @ [ page 1 [] ])) $"no danger: {event}"
          }

          test "only foes that can attack join its fight" {
              let bandit id name =
                  { wolf world with
                      Id = CharacterId id
                      Name = name
                      StatBlock = Some "bandit"
                      Attitude = Hostile }

              for unable in
                  [ TagSet(Character(CharacterId "rat"), "hidden")
                    ConditionAdded(CharacterId "rat", Unconscious, None) ] do
                  let start = [ CharacterCreated(bandit "thug" "Thug"); CharacterCreated(bandit "rat" "Rat"); unable ]

                  let now = Evolve.ofPages (play start [ page 1 [], true; page 2 [], true ])

                  match Dangers.attack now [] with
                  | [ StartFight(foes, false, _) ] ->
                      Expect.equal foes [ CharacterId "thug" ] $"only the thug: {unable}"
                  | other -> failwithf "no fight: %A" other
          }

          test "what the page did to the foe, or paid, holds the strike" {
              let ready = play [ hostile ] [ page 1 [], true; page 2 [], true ]
              let now = Evolve.ofPages ready
              let mira = CharacterId "mira"

              for event in
                  [ GoldChanged(mira, -5)
                    GoldChanged(wolfId, 5)
                    ConditionAdded(wolfId, Blinded, None)
                    TagSet(Character wolfId, "wary")
                    ItemTransferred(ItemId "meat", HeldBy wolfId) ] do
                  Expect.isEmpty (Dangers.attack now [ event ]) $"held: {event}"

              for event in
                  [ GoldChanged(mira, 5)
                    ConditionAdded(mira, Prone, None)
                    TagSet(Character mira, "wet")
                    TagSet(Location here, "slippery") ] do
                  Expect.isNonEmpty (Dangers.attack now [ event ]) $"no answer: {event}"

              // Coin from one member to another (a companion who pays what they promised, #324).
              let shared = [ GoldChanged(mira, 5); GoldChanged(CharacterId "bram", -5) ]
              Expect.isNonEmpty (Dangers.attack now shared) "no answer: coin within the party"
          }

          test "a won roll on the answer page ends it when it was aimed at the foe, or at hiding or a way out" {
              let mira = CharacterId "mira"

              let roll: D20 =
                  { Faces = [ 18 ]
                    Kept = 18
                    Modifier = 4
                    Total = 22
                    Advantage = Normal }

              let answer check against won =
                  { page 2 [] with
                      Actions =
                          [ { Actor = mira
                              Intent = "try"
                              Kind = Check("", check, Medium, Normal, against) } ]
                      Rolls = [ Checked(mira, check, 12, roll, won) ] }

              let after page2 = stageAfter (play [ hostile ] [ page 1 [], true; page2, true ])
              let over, strikes = Some(DangerStage.Over 2), Some(DangerStage.Striking(1, 0))
              let persuasion, athletics = SkillCheck Persuasion, SkillCheck Athletics
              let exit = Some(ObstacleId(Id.location cave))
              Expect.equal (after (answer persuasion (Some(ObstacleId "wolf")) true)) over "talked to the foe"
              Expect.equal (after (answer (SkillCheck Stealth) None true)) over "hid"

              // Hiding from somebody who is not here (#456): the action stays a contest, the roll is a check.
              let hid won =
                  let page2 = answer (SkillCheck Stealth) None won

                  { page2 with
                      Actions =
                          [ { page2.Actions.Head with
                                Kind = Contest(SkillCheck Stealth, CharacterId "nobody", SkillCheck Perception) } ] }

              Expect.equal (after (hid true)) over "hid from somebody elsewhere"
              Expect.equal (after (hid false)) strikes "and failed to"
              Expect.equal (after (answer athletics exit true)) over "a way out"
              Expect.equal (after (answer persuasion (Some(ObstacleId "wolf")) false)) strikes "a lost roll"
              Expect.equal (after (answer (SkillCheck Perception) None true)) strikes "a won search"
              let wolf = Some(ObstacleId "wolf")
              Expect.equal (after (answer (SkillCheck Perception) wolf true)) strikes "a look at the foe (#570)"
              Expect.equal (after (answer (SkillCheck Insight) wolf true)) strikes "a guess at what it wants"

              let givesWay page2 =
                  let pages = play [ hostile ] [ page 1 [], true ]
                  Dangers.givesWay pages (Evolve.ofPages pages) page2.Actions page2.Rolls

              Expect.equal (givesWay (answer athletics wolf true)) (Some Dangers.Reason.Won) "at once, on that page"
              Expect.equal (givesWay (answer (SkillCheck Stealth) None true)) (Some Dangers.Reason.Hidden) "hidden"
              Expect.isNone (givesWay (answer athletics wolf false)) "not for a lost roll"
              Expect.isNone (givesWay (answer (SkillCheck Perception) wolf true)) "nor for a look"

              let hit target =
                  { page 2 [] with
                      Rolls = [ Attacked(mira, target, "dagger", roll, 12, true, false, 1) ] }

              Expect.equal (after (hit wolfId)) (Some(DangerStage.GivingWay 2)) "hit the foe, with no fight"
              Expect.equal (after (hit (CharacterId "bram"))) strikes "hit someone else"
              let contest = Contested(mira, roll, wolfId, roll, true)
              Expect.equal (after { page 2 [] with Rolls = [ contest ] }) over "won a contest with it"
          }

          test "a completed long rest ends it" {
              let rested = page 2 [ LongRestEnded(GameTime 900) ]

              Expect.equal
                  (stageAfter (play [ hostile ] [ page 1 [], true; rested, true ]))
                  (Some(DangerStage.GivingWay 2))
                  "it does not strike"

              let ready = play [ hostile ] [ page 1 [], true; page 2 [], true ]
              let slept = Evolve.fold (Evolve.ofPages ready) [ LongRestEnded(GameTime 900) ]
              Expect.isFalse (Dangers.strikes ready slept [] []) "nor does it strike on the page of the rest"
          }

          test "the page that closes the book brings no strike, and no danger begins there" {
              let closing (world: World) =
                  let arc = Expect.wantOk (StoryArc.ofSpine world here 0 ArcTests.spine) "an arc"

                  ArcDrafted
                      { arc with
                          Cast = []
                          Acts = arc.Acts |> List.map (fun act -> { act with Ended = Some 2 }) }

              let ready = play [ hostile ] [ page 1 [], true; page 2 [], true ]
              let last = List.last ready

              let pages =
                  List.truncate 2 ready
                  @ [ { last with
                          Arced = Some [ closing (Evolve.ofPages ready) ] } ]

              let now = Evolve.ofPages pages
              Expect.isTrue (StoryArc.closing now) "the next page closes the book"
              Expect.isTrue (now.Notebook.Danger |> Option.exists _.Stage.IsStriking) "a danger was about to strike"
              Expect.isFalse (Dangers.strikes pages now [] []) "no strike"
              Expect.isEmpty (Dangers.attack now []) "no fight"
              Expect.isNone (Dangers.live pages now) "no note"

              let calm = play [ hostile ] []

              Expect.isFalse
                  (Dangers.mayBegin calm (Evolve.fold (Evolve.ofPages calm) [ closing (Evolve.ofPages calm) ]))
                  "none begins"
          }

          test "only sure answers count, in both orders" {
              let odds yes no = Some(Map [ "YES", yes; "NO", no ])
              Expect.isTrue (Dangers.unanswered [ odds 0.05 0.9; odds 0.1 0.9 ]) "a sure no"
              Expect.isFalse (Dangers.unanswered [ odds 0.05 0.9; odds 0.4 0.6 ]) "unsure in one order: no strike"
              Expect.isFalse (Dangers.unanswered [ odds 0.05 0.9; None ]) "a lost answer: no strike"
              Expect.isTrue (Dangers.threatened [ odds 0.9 0.1; odds 0.95 0.05 ]) "a sure threat"
              Expect.isFalse (Dangers.threatened [ odds 0.9 0.1; odds 0.5 0.5 ]) "an unsure one is no warning"
          } ]
