/// Gentle's mercy (#402): once a fight, the first blow that would fell a party member leaves them at 1 hit point.
module RPGGen.Core.Tests.MercyTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private gentle = Some StoryDifficulty.Gentle
let private others = [ None; Some StoryDifficulty.Normal; Some StoryDifficulty.Hard ]

let private arena = Evolve.fold world [ AttitudeChanged(wolfId, Hostile) ]

/// The events that begin a fight with the wolf, as the Resolver's StartFight does.
let private beginning difficulty (current: World) =
    fst (Combat.ambushWith difficulty 7UL 3 current Set.empty [ StartFight([ wolfId ], false, "it leaps") ])

let private fighting difficulty = Evolve.fold arena (beginning difficulty arena)

/// One blow at someone, its damage rolled.
let private blow amount id (current: World) =
    Harm.damageRolled (Rng.fixedRolls []) current false current.Characters[id] amount Piercing "a wolf's bite"

let private struck amount id (current: World) = Evolve.fold current (blow amount id current)

let private lifeOf id (current: World) = current.Characters[id].Life, current.Characters[id].Hp.Current

let private fallen = Down, 0
let private spared = Alive, 1
let private health id = arena.Characters[id].Hp.Current

let private sparings (events: Event list) = events |> List.filter _.IsHeroSpared |> List.length

let private isHeroDown =
    function
    | LifeChanged(who, life) -> List.contains who arena.Party && life <> Alive
    | _ -> false

/// A whole fight by code's own orders: every event, page by page.
[<TailCall>]
let rec private play difficulty seed page (current: World) (lastRound: PlannedAction list) (events: Event list) =
    let foes = if current.Combat.IsNone then [ wolfId, Close ] else []

    match Combat.playRoundWith difficulty seed page current foes lastRound [] with
    | None -> events
    | Some round ->
        let closing = Combat.close round.Outcome.World
        let after = Evolve.fold round.Outcome.World closing
        let events = events @ round.Outcome.Events @ closing

        if after.Combat.IsNone || page > 20 then
            events
        else
            play difficulty seed (page + 1) after round.Orders events

[<Tests>]
let tests =
    testList
        "Gentle's mercy (#402)"
        [ test "a fight has it at Gentle alone, however the fight begins" {
              Expect.contains (beginning gentle arena) MercyBegan "the Resolver's fight"

              let first difficulty =
                  Combat.playRoundWith difficulty 7UL 3 arena [ wolfId, Close ] [] []
                  |> Option.get
                  |> _.Outcome.Events

              Expect.contains (first gentle) MercyBegan "the party's fight"

              for difficulty in others do
                  Expect.equal
                      (beginning difficulty arena)
                      (fst (Combat.ambush 7UL 3 arena Set.empty [ StartFight([ wolfId ], false, "it leaps") ]))
                      $"{difficulty}: as ever"

                  Expect.isFalse (first difficulty |> List.contains MercyBegan) $"{difficulty}: none"
          }

          test "the first blow that would fell leaves 1 hit point and no fall; the next fells" {
              let current = fighting gentle
              let events = blow (health miraId) miraId current

              match events with
              | [ Damaged(who, amount, Piercing, _, hp); HeroSpared named ] ->
                  Expect.equal (who, named, amount, hp.Current) (miraId, miraId, health miraId, 1) "told"
              | other -> failtestf "%A" other

              let once = Evolve.fold current events
              Expect.equal (lifeOf miraId once) spared "still up"
              Expect.equal once.Characters[miraId].Conditions current.Characters[miraId].Conditions "no condition"
              Expect.equal (lifeOf miraId (struck 1 miraId once)) fallen "the second fells"
          }

          test "a blow that leaves a hero up does not use it" {
              let hurt = fighting gentle |> struck (health miraId - 1) miraId
              Expect.isTrue hurt.Mercy "kept"
              Expect.equal (lifeOf miraId (struck 5 miraId hurt)) spared "at 1 already: still 1"
          }

          test "it is the party's, not each hero's" {
              let after = fighting gentle |> struck (health miraId) miraId |> struck (health bramId) bramId
              Expect.equal (lifeOf miraId after, lifeOf bramId after) (spared, fallen) "Mira spared, Bram not"
          }

          test "a blow big enough to kill outright is covered" {
              Expect.equal (fighting gentle |> struck 500 miraId |> lifeOf miraId) spared "at Gentle"
              Expect.equal (fighting None |> struck 500 miraId |> lifeOf miraId |> fst) Dead "elsewhere she dies"
          }

          test "one blow with two wounds is one blow" {
              let current = fighting gentle

              let events =
                  Harm.woundsRolled
                      (Rng.fixedRolls [])
                      current
                      false
                      current.Characters[miraId]
                      [ health miraId - 1, Piercing; 7, Poison ]
                      "a bite"

              Expect.equal (Evolve.fold current events |> lifeOf miraId) spared "the venom does not fell her after it"
              Expect.equal (sparings events) 1 "once"
          }

          test "a concentrating hero who is spared makes the save, as for any hit" {
              let holding =
                  Evolve.fold
                      (fighting gentle)
                      [ ConcentrationStarted(
                            miraId,
                            { Spell = "bless"
                              Until = None
                              EndsAfterRound = None
                              Holds = [] }
                        ) ]

              let after roll =
                  Evolve.fold
                      holding
                      (Harm.damageRolled
                          (Rng.fixedRolls [ roll ])
                          holding
                          false
                          holding.Characters[miraId]
                          (health miraId)
                          Piercing
                          "a bite")

              Expect.isSome (after 20).Characters[miraId].Concentration "held on a 20"
              Expect.isNone (after 1).Characters[miraId].Concentration "lost on a 1"
          }

          test "neither the fallen, nor a foe, nor harm outside a fight" {
              let downed = Evolve.fold arena (blow (health miraId) miraId arena)
              Expect.equal (lifeOf miraId downed) fallen "no fight, no mercy"

              let current = Evolve.fold downed (beginning gentle downed)
              let again = struck 1 miraId current
              Expect.equal (lifeOf miraId again) fallen "already at 0"
              Expect.isTrue again.Mercy "and it is not used on her"

              let beaten = struck 500 wolfId current
              Expect.equal (lifeOf wolfId beaten |> fst) Dead "the wolf dies"
              Expect.isTrue beaten.Mercy "and it is not used on the wolf"
          }

          test "it ends with the fight, and the next fight has it again" {
              let used = fighting gentle |> struck (health miraId) miraId
              let over = Evolve.fold used [ FightEnded FightEnd.Routed ]
              Expect.equal (lifeOf miraId (struck 1 miraId over)) fallen "after the fight"

              let unused = Evolve.fold (fighting gentle) [ FightEnded FightEnd.Routed ]
              Expect.isFalse unused.Mercy "an unused one does not outlast its fight"

              let next = Evolve.fold over (beginning gentle over)
              Expect.equal (lifeOf miraId (struck 1 miraId next)) spared "the next fight"
          }

          test "Normal, Hard and a story without a difficulty fell at once" {
              for difficulty in others do
                  let current = fighting difficulty
                  Expect.equal (lifeOf miraId (struck (health miraId) miraId current)) fallen $"{difficulty}"

                  Expect.equal
                      (blow (health miraId) miraId current)
                      (Harm.damage current.Characters[miraId] (health miraId) Piercing "a wolf's bite")
                      $"{difficulty}: the events are as ever"
          }

          test "tearing out the page of the blow gives it back; replay keeps it used" {
              let begins = beginning gentle arena
              let current = Evolve.fold arena begins
              let page = blow (health miraId) miraId current
              Expect.isFalse (Evolve.fold arena (begins @ page)).Mercy "replayed: used"

              let torn = Evolve.fold arena begins
              Expect.equal torn current "torn out: the world before the page"
              Expect.equal (lifeOf miraId (struck (health miraId) miraId torn)) spared "and it spares again"
          }

          test "whole fights: at Gentle the first fall is always spared, and only that one" {
              let weak =
                  { arena with
                      Characters =
                          arena.Characters
                          |> Map.map (fun id character ->
                              if id = wolfId then
                                  { character with
                                      Hp =
                                          { character.Hp with
                                              Current = 60
                                              Max = 60 } }
                              else
                                  character) }

              let fights difficulty = [ for seed in 1UL .. 30UL -> play difficulty seed 3 weak [] [] ]

              let gentleFights = fights gentle
              Expect.exists gentleFights (List.exists isHeroDown) "someone falls after it"

              for events in gentleFights do
                  let before = events |> List.takeWhile (not << isHeroDown)
                  Expect.isLessThanOrEqual (sparings events) 1 "once a fight"

                  if before.Length < events.Length then
                      Expect.equal (sparings before) 1 "nobody falls before it is used"

              for difficulty in others do
                  Expect.isFalse
                      (fights difficulty
                       |> List.exists (List.exists (fun event -> event.IsHeroSpared || event.IsMercyBegan)))
                      $"{difficulty}"
          } ]
