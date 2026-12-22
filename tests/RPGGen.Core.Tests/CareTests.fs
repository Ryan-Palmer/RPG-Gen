/// Paid care (#250): someone outside the party tends a member's wound for coin, and code heals 1d4.
module RPGGen.Core.Tests.CareTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private tamId = CharacterId "old-tam"
let private tend = TendWound(HealerId "old-tam", bramId)
let private pay = ChangeGold(miraId, -20)

let private change id edit (current: World) =
    { current with
        Characters = current.Characters.Add(id, edit current.Characters[id]) }

let private hurtBram =
    world
    |> change bramId (fun bram ->
        { bram with
            Hp =
                { bram.Hp with
                    Current = bram.Hp.Max - 6 } })

/// The events and the rejections of `ops` on an exploration page that played `played`, with this care die.
let private page die played ops before =
    let context =
        { ctx (List.replicate 6 die) with
            Denials = Some(Denials.ofPage before played) }

    let _, events, rejected = Decide.applyOps context before ops
    events, rejected |> List.map (fun rejection -> rejection.Op, String.concat "; " rejection.Errors)

let private healed events =
    events
    |> List.choose (function
        | Healed(who, amount, _) -> Some(who, amount)
        | _ -> None)

let private refusedWith (words: string) (rejected: (Op * string) list) =
    match rejected with
    | [ TendWound _, why ] -> Expect.stringContains why words "the reason"
    | other -> failtestf "expected the TendWound rejected, got %A" other

[<Tests>]
let tests =
    testList
        "paid care (#250)"
        [ test "a member pays, code heals the die: 1 to 4, in either order of the ops" {
              for die in 1..4 do
                  let events, rejected = hurtBram |> page die [] [ pay; tend ]
                  Expect.isEmpty rejected "accepted"
                  Expect.equal (healed events) [ bramId, die ] "the die, and no more"

              let events, _ = hurtBram |> page 3 [] [ tend; pay ]
              Expect.equal (healed events) [ bramId, 3 ] "care first, coin after"
          }

          test "care never gives more than the least a Potion of Healing gives" {
              let potion = Srd.healDice Light |> Option.get
              let least = snd (Rng.roll (Rng.fixedRolls [ 1; 1 ]) potion)
              Expect.isLessThanOrEqual (snd (Rng.roll (Rng.fixedRolls [ 4 ]) Srd.careDice)) least "4 against 2d4+2"
          }

          test "the healer's own act, refused as the player's words, does not bar the care (#249)" {
              let reason = "only the party acts on the player's word"

              let puppet =
                  { Actor = tamId
                    Intent = "Old Tam dresses the wound"
                    Kind = Impossible reason },
                  [ Refused(tamId, reason) ]

              let events, rejected = hurtBram |> page 2 [ puppet ] [ pay; tend ]
              Expect.isEmpty rejected "accepted"
              Expect.equal (healed events) [ bramId, 2 ] "healed"
          }

          test "nobody pays: no care" {
              hurtBram |> page 2 [] [ tend ] |> snd |> refusedWith "no party member pays"
              hurtBram |> page 2 [] [ ChangeGold(miraId, 20); tend ] |> snd |> refusedWith "no party member pays"

              hurtBram
              |> page 2 [] [ ChangeGold(tamId, -1); tend ]
              |> snd
              |> List.exists (fun (op, _) -> op = tend)
              |> fun refused -> Expect.isTrue refused "his own coin is no payment"
          }

          test "a payment the payer cannot afford pays for no care" {
              let events, rejected = hurtBram |> page 2 [] [ ChangeGold(miraId, -1_000_000); tend ]
              Expect.isEmpty (healed events) "nothing healed"
              Expect.equal (List.length rejected) 2 "the payment and the care"
          }

          test "a wound is tended once an answer; another member's is tended too" {
              let events, rejected = hurtBram |> page 3 [] [ pay; tend; tend ]
              Expect.equal (healed events) [ bramId, 3 ] "once"
              rejected |> refusedWith "already tended"

              let bothHurt =
                  hurtBram
                  |> change miraId (fun mira ->
                      { mira with
                          Hp = { mira.Hp with Current = 1 } })

              let events, rejected = bothHurt |> page 3 [] [ pay; tend; TendWound(HealerId "old-tam", miraId) ]

              Expect.isEmpty rejected "both"
              Expect.equal (healed events) [ bramId, 3; miraId, 3 ] "one payment may cover both"
          }

          test "who may tend: not a member, a foe, or someone who cannot act or is elsewhere" {
              let by healer = TendWound(HealerId healer, bramId)
              hurtBram |> page 2 [] [ pay; by "mira" ] |> snd |> refusedWith "cannot tend a wound"

              for name, edit in
                  [ "hostile", (fun (tam: Character) -> { tam with Attitude = Hostile })
                    "dead", (fun tam -> { tam with Life = Dead })
                    "unconscious",
                    (fun tam ->
                        { tam with
                            Conditions = tam.Conditions.Add(Unconscious, None) })
                    "elsewhere",
                    (fun tam ->
                        { tam with
                            Location = LocationId "ledge-cave" }) ] do
                  let scene = hurtBram |> change tamId edit
                  Expect.isFalse (Care.healers scene |> List.exists (fun person -> person.Id = tamId)) name
          }

          test "who may be tended: a hurt member who is awake; an unhurt party offers no healer" {
              Expect.isEmpty (Care.healers world) "nobody is hurt"
              world |> page 2 [] [ pay; tend ] |> snd |> refusedWith "Bram is not a hurt party member"

              hurtBram
              |> page 2 [] [ pay; TendWound(HealerId "old-tam", miraId) ]
              |> snd
              |> refusedWith "Mira is not"

              let down =
                  hurtBram
                  |> change bramId (fun bram ->
                      { bram with
                          Hp = { bram.Hp with Current = 0 }
                          Life = Down })

              down |> page 2 [] [ pay; tend ] |> snd |> refusedWith "Bram is not a hurt party member"
          }

          test "no care on a round page" {
              let context = { ctx [ 2 ] with RoundPage = true }
              let _, _, rejected = Decide.applyOps context hurtBram [ pay; tend ]
              Expect.equal (rejected |> List.map _.Op) [ tend ] "rejected"
          }

          test "a hurt is never missing gear; a thing still is (#249)" {
              let check words =
                  Objects.check
                      world
                      world.Characters[bramId]
                      $"Bram pays Old Tam two silver to look at his {words}."
                      (Some words)

              for words in [ "wound"; "wounds"; "gash"; "cut"; "injury"; "bruises"; "scratch"; "burn"; "bite" ] do
                  Expect.isNone (check words) words

              Expect.isSome (check "grappling hook") "gear he lacks"
          } ]
