/// A melee blow meant to spare a foe (#546, docs/design/spare-a-foe.md).
module RPGGen.Core.Tests.SpareTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private greyId = CharacterId "grey-wolf"

let private update id (change: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map change) }

let private withHp hp =
    update wolfId (fun wolf ->
        { wolf with
            Hp = { wolf.Hp with Current = hp } })

/// The heroes beside a wolf with 1 hit point and a whole one.
let private field =
    let built, _ = apply world [ npc "Grey Wolf" (Some "wolf") ]

    let hostile =
        Evolve.fold built [ AttitudeChanged(wolfId, Hostile); AttitudeChanged(greyId, Hostile) ] |> withHp 1

    let one id side initiative =
        { Id = id
          Side = side
          Initiative = initiative
          Zone = (if side = FoeSide then Some Close else None) }

    Evolve.fold
        hostile
        [ FightBegan
              { Round = 1
                Order =
                  [ one bramId PartySide 20; one miraId PartySide 15; one wolfId FoeSide 10; one greyId FoeSide 5 ]
                Timers = []
                StartedOnPage = 3
                Fled = None
                Edges = None } ]

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private bladeOf hero =
    World.itemsHeldBy hero field
    |> List.find (fun item ->
        item.Kind.IsWeapon && Spare.isMelee field (act hero "strikes" (Attack(wolfId, Some item.Id))))
    |> _.Id

let private sword = bladeOf bramId
let private mirasBlade = bladeOf miraId
let private bramsBlow = act bramId "knocks the wolf out" (Attack(wolfId, Some sword))
let private spare = RulingAnswers.none.Add((bramId, bramsBlow.Intent), SpareAnswer [ wolfId ])

/// Every hero hits with these dice, and every foe misses.
let private streamsWith bramsDice =
    let of' values = Rng.fixedRolls values

    let rolls =
        Map
            [ bramId, of' bramsDice
              miraId, of' [ 18; 6; 6; 6 ]
              wolfId, of' [ 2; 2; 2; 2 ]
              greyId, of' [ 2; 2; 2; 2 ] ]

    fun id -> rolls[id]

let private streams () = streamsWith [ 18; 6; 6; 6 ]

let private play answers (current: World) orders =
    Round.roundAnswered answers None (streams ()) Set.empty current orders

let private miraStrikes = act miraId "strikes the wolf too" (Attack(wolfId, Some mirasBlade))

/// The rolls, with his own lost turn told alike: he is "dead" or "unconscious" in it.
let private dice (played: RoundOutcome) =
    played.Rolls
    |> List.map (function
        | Skipped(who, ("dead" | "unconscious")) when who = wolfId -> Skipped(who, "out")
        | roll -> roll)

/// Bram with a longbow in place of the sword.
let private armed =
    { field with
        Items =
            field.Items.Change(
                sword,
                Option.map (fun item ->
                    { item with
                        Kind = Weapon "longbow"
                        Name = "Longbow" })
            ) }

[<Tests>]
let tests =
    testList
        "a blow meant to spare (#546)"
        [ test "a melee blow that kills is counted; with the answer the foe lies at 1 hit point, out of the fight" {
              let killed = play RulingAnswers.none field [ bramsBlow ]
              Expect.equal killed.World.Characters[wolfId].Life Dead "no answer: as ever"
              Expect.equal killed.Felled [ bramsBlow, wolfId ] "counted, to be asked about"

              let left = play spare field [ bramsBlow ]
              let wolf = left.World.Characters[wolfId]
              Expect.equal (wolf.Life, wolf.Hp.Current, wolf.Attitude) (Alive, 1, Indifferent) "alive"
              Expect.isTrue (wolf.Conditions.ContainsKey Unconscious && wolf.Conditions.ContainsKey Prone) "lies there"

              Expect.isFalse
                  (CombatOrders.targets left.World field.Combat.Value PartySide |> List.contains wolfId)
                  "no foe"

              Expect.equal (dice left) (dice killed) "the same dice"

              let others events =
                  events
                  |> List.filter (function
                      | Damaged(who, _, _, _, _)
                      | AttitudeChanged(who, _)
                      | ConditionAdded(who, _, _)
                      | LifeChanged(who, _) -> who <> wolfId
                      | RoundTimerSet timer -> timer.Who <> wolfId
                      | _ -> true)

              Expect.equal (others left.Events) (others killed.Events) "nobody else's round changes"
              Expect.isEmpty (Invariants.check field left.World) "a lawful world"
          }

          test "a blow with the fist spares as one with a sword does (#613)" {
              let punch =
                  { bramsBlow with
                      Kind = Attack(wolfId, None) }

              Expect.equal (play RulingAnswers.none field [ punch ]).Felled [ punch, wolfId ] "asked about"
              Expect.isTrue (Spare.isKnockedOut (play spare field [ punch ]).World wolfId) "and spared"
          }

          test "a second hero whose act names him goes for the next foe, as if he had died" {
              let orders = [ bramsBlow; miraStrikes ]
              let killed, left = play RulingAnswers.none field orders, play spare field orders
              Expect.equal left.World.Characters[wolfId].Life Alive "still alive"
              Expect.equal (dice left) (dice killed) "the same dice, at the same people"
          }

          test "he can be struck again on a later page, and an answer about somebody else spares nobody" {
              let left = (play spare field [ bramsBlow ]).World
              let finished = play RulingAnswers.none left [ act bramId "kills the wolf" (Attack(wolfId, Some sword)) ]
              Expect.equal finished.World.Characters[wolfId].Life Dead "the player's to do"

              let other = RulingAnswers.none.Add((bramId, bramsBlow.Intent), SpareAnswer [ greyId ])
              Expect.equal (play other field [ bramsBlow ]).World.Characters[wolfId].Life Dead "not the one"
          }

          test "a shot, a throw or a spell is not asked about" {
              Expect.isFalse (Spare.isMelee armed bramsBlow) "a bow"

              Expect.isFalse
                  (Spare.isMelee field (act miraId "burns it" (Cast(SpellId "fire-bolt", [ wolfId ]))))
                  "a spell"

              let shot = play spare armed [ bramsBlow ]
              Expect.isEmpty shot.Felled "nothing to ask"

              if shot.Events |> List.exists _.IsDamaged then
                  Expect.equal shot.World.Characters[wolfId].Life Dead "and it kills"
          }

          test "a hero without an order does not shoot the one whom the player wants alive, and may knock him out" {
              let bow = act bramId "shoots again" (Attack(wolfId, Some sword))

              // A bow this close rolls two dice and takes the lower.
              let played answers (current: World) (order: PlannedAction) =
                  Round.roundDefaulted
                      [ bramId ]
                      answers
                      None
                      (streamsWith [ 18; 18; 6; 6 ])
                      Set.empty
                      current
                      [ order; act miraId "knocks him out" (Attack(wolfId, Some mirasBlade)) ]

              let wish = RulingAnswers.none.Add((miraId, "knocks him out"), SpareAnswer [ wolfId ])
              let held = played wish armed bow
              Expect.equal held.World.Characters[wolfId].Life Alive "held"
              Expect.isTrue (held.Rolls |> List.contains (Skipped(bramId, "holds the shot, so that Wolf lives"))) "told"
              Expect.isTrue (Spare.isKnockedOut held.World wolfId) "and Mira's blow lands"

              let struck = play wish field [ bramsBlow ]
              Expect.isTrue (Spare.isKnockedOut struck.World wolfId) "a blow spares, whoever strikes it"
              Expect.contains (played RulingAnswers.none armed bow).Felled (bow, wolfId) "asked about first"
          }

          test "a shot that only wounds him is not held: it helps to bring him down" {
              let bow = act bramId "shoots again" (Attack(wolfId, Some sword))
              let wish = RulingAnswers.none.Add((miraId, "knocks him out"), SpareAnswer [ wolfId ])

              let hale =
                  armed
                  |> update wolfId (fun wolf ->
                      { wolf with
                          Hp = { Current = 40; Max = 40; Temp = 0 } })

              let shot =
                  Round.roundDefaulted
                      [ bramId ]
                      wish
                      None
                      (streamsWith [ 18; 18; 6; 6 ])
                      Set.empty
                      hale
                      [ bow; act miraId "waits" (Dodge "waits") ]

              Expect.isLessThan shot.World.Characters[wolfId].Hp.Current 40 "wounded"

              Expect.isFalse
                  (shot.Rolls |> List.contains (Skipped(bramId, "holds the shot, so that Wolf lives")))
                  "nothing held"
          }

          test "one who lies knocked out is asked about no more, and a command means the one who stands" {
              let left = (play spare field [ bramsBlow ]).World

              let again =
                  play RulingAnswers.none left [ act bramId "hits the wolf again" (Attack(wolfId, Some sword)) ]

              Expect.isEmpty again.Felled "the wish was granted"

              let named =
                  left
                  |> update greyId (fun grey ->
                      { grey with
                          Name = left.Characters[wolfId].Name })

              let target said =
                  match Commands.parse named bramId said with
                  | Ok [ { Kind = Attack(who, _) } ] -> who
                  | other -> failtest $"{other}"

              Expect.equal (target "/attack wolf") greyId "the one who stands"
              let alone = named |> update greyId (fun grey -> { grey with Life = Dead })
              Expect.isError (Commands.parse alone bramId "/attack nobody") "as ever"

              match Commands.parse alone bramId "/attack wolf" with
              | Ok [ { Kind = Attack(who, _) } ] -> Expect.equal who wolfId "he alone is left"
              | other -> failtest $"{other}"
          }

          test "he sleeps for an hour after the fight, and healing wakes him" {
              let left = (play spare field [ bramsBlow ]).World
              let ended = Evolve.fold left (Clock.endFight left FightEnd.Won)
              let later minutes = Evolve.fold ended (Clock.advanceTime ended minutes)
              let sleeps (current: World) = current.Characters[wolfId].Conditions.ContainsKey Unconscious
              Expect.isTrue (sleeps ended && sleeps (later 50)) "within the hour"
              Expect.isFalse (sleeps (later 62)) "after it"

              let healed = Evolve.fold ended (Harm.heal ended.Characters[wolfId] 4)
              Expect.isFalse (sleeps healed) "care wakes him"
              Expect.equal healed.Characters[wolfId].Hp.Current 5 "and heals"
          }

          test "he counts as beaten, and is paid for once" {
              let left = (play spare field [ bramsBlow ]).World
              let once = Evolve.fold left (Xp.endOfFight left left.Combat.Value)
              Expect.isTrue (once.PaidFoes.Contains wolfId) "paid for"
              Expect.isEmpty (Xp.endOfFight once left.Combat.Value) "not again"
          }

          test "only the clear answer spares: both orders at 0.9" {
              let odds yes = Some(Map [ "YES", yes; "NO", 1.0 - yes ])
              Expect.isTrue (Spare.isSure [ odds 0.95; odds 0.92 ]) "sure"
              Expect.isFalse (Spare.isSure [ odds 0.95; odds 0.8 ]) "one in doubt"
              Expect.isFalse (Spare.isSure [ odds 0.95; None ]) "no answer"
          }

          test "a typed /spare is a blow that leaves them alive, with no question" {
              let orders =
                  match Commands.parse field bramId "/spare wolf" with
                  | Ok orders -> orders
                  | Error reason -> failtest reason

              let answers = Spare.withTyped orders RulingAnswers.none
              Expect.equal (Spare.wanted answers) (Set.singleton wolfId) "the one named"
              Expect.isTrue (Spare.isKnockedOut (play answers field orders).World wolfId) "knocked out"

              let struck = Commands.parse field bramId "/attack wolf" |> Result.defaultValue []
              Expect.isEmpty (Spare.withTyped struck RulingAnswers.none) "a plain attack is as it was"
          }

          test "/spare is refused for a blow that cannot spare" {
              let bow = armed.Characters[bramId].Name
              Expect.isError (Commands.parse armed bramId "/spare wolf") $"{bow} holds a bow"
              Expect.isError (Commands.parse field bramId "/spare mira") "nor a companion"
          } ]
