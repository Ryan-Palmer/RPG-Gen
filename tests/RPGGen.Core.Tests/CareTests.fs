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

/// The one TendWound refused, with its reason; a charge refused beside it is the care's (`Care.unearned`).
let private refusedWith (words: string) (rejected: (Op * string) list) =
    match rejected |> List.filter (fun (op, _) -> not op.IsChangeGold) with
    | [ TendWound _, why ] -> Expect.stringContains why words "the reason"
    | other -> failtestf "expected the TendWound rejected, got %A" other

/// The events and the refused ops of a page where Old Tam said no to a deed.
let private afterNo ops (before: World) =
    let ask: Asked.Ask =
        { Person = tamId
          Favour = Asked.Favour.Deed
          Open = true
          Named = true }

    let context =
        { ctx [ 2; 2; 2; 2 ] with
            Denials =
                Some
                    { Denials.ofPage before [] with
                        Answer = Asked.answer ask (Some false) } }

    let _, events, rejected = Decide.applyOps context before ops
    events, rejected |> List.map _.Op

let private charged events =
    events
    |> List.sumBy (function
        | GoldChanged(who, cp) when who = miraId -> cp
        | _ -> 0)

let private down (scene: World) =
    scene
    |> change bramId (fun bram ->
        { bram with
            Hp = { bram.Hp with Current = 0 }
            Life = Down
            Conditions = bram.Conditions.Add(Unconscious, None).Add(Prone, None) })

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

          test "the healer's own answer: a no bars their care, a yes does not, nor does another's no (#263)" {
              let answered person yes =
                  let ask: Asked.Ask =
                      { Person = person
                        Favour = Asked.Favour.Deed
                        Open = true
                        Named = true }

                  let context =
                      { ctx [ 2; 2; 2; 2 ] with
                          Denials =
                              Some
                                  { Denials.ofPage hurtBram [] with
                                      Answer = Asked.answer ask (Some yes) } }

                  let _, events, rejected = Decide.applyOps context hurtBram [ pay; tend ]

                  healed events,
                  rejected |> List.map (fun rejection -> rejection.Op, String.concat "; " rejection.Errors)

              let events, rejected = answered tamId false
              Expect.isEmpty events "he said no"
              rejected |> refusedWith "said no on this page"

              Expect.equal (answered tamId true) ([ bramId, 2 ], []) "he said yes"
              Expect.equal (answered (CharacterId "someone-else") false) ([ bramId, 2 ], []) "another person's no"
          }

          test "care refused is not paid for, whoever refused it; the healer's coin goes with it" {
              let toTam = ChangeGold(tamId, 20)

              for ops in
                  [ [ pay; tend ]
                    [ tend; pay ]
                    [ pay; toTam; tend ]
                    [ pay; tend; SetFact("tam", "shakes his head") ] ] do
                  let events, _ = hurtBram |> afterNo ops
                  Expect.isFalse (events |> List.exists _.IsGoldChanged) $"%A{ops}"

              let events, rejected = world |> page 2 [] [ pay; tend ]
              Expect.isEmpty events "Bram is not hurt"
              Expect.equal (rejected |> List.map fst |> List.length) 2 "the care and its charge"
          }

          test "an honest payment beside refused care stands" {
              let rope = hurtBram.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy tamId)

              for name, more in
                  [ "goods", [ TransferItem(rope.Id, Destination "mira") ]
                    "a second charge", [ ChangeGold(bramId, -5) ]
                    "coin to somebody else", [ ChangeGold(bramId, 5) ]
                    "a move", [ MoveParty(LocationId "ledge-cave") ]
                    "another heal", [ Heal(bramId, "a healing word", Light) ] ] do
                  let events, rejected = hurtBram |> afterNo ([ pay ] @ more @ [ tend ])
                  Expect.equal (charged events) -20 name
                  Expect.equal rejected [ tend ] $"{name}: only the care"

              let events, _ = hurtBram |> afterNo [ pay ]
              Expect.equal (charged events) -20 "a charge with no care in the answer"
          }

          test "care one member gets and another is refused is still paid for" {
              let events, rejected = hurtBram |> page 2 [] [ pay; tend; TendWound(HealerId "old-tam", miraId) ]
              Expect.equal (healed events) [ bramId, 2 ] "Bram"
              Expect.equal (charged events) -20 "paid"
              Expect.equal (List.length rejected) 1 "Mira is not hurt"
          }

          test "a repair that drops refused care may not keep its charge" {
              let repair ops =
                  let context =
                      { ctx [ 2; 2 ] with
                          Denials =
                              Some
                                  { Denials.ofPage hurtBram [] with
                                      CareRefused = set [ tamId ] } }

                  let _, events, _ = Decide.applyOps context hurtBram ops
                  charged events, healed events

              Expect.equal (repair [ pay ]) (0, []) "the charge alone"
              Expect.equal (repair [ pay; tend ]) (-20, [ bramId, 2 ]) "care put right is paid and given"
          }

          test "after the healer's no, a Heal in their name heals nobody and costs nothing" {
              let heal reason = Heal(bramId, reason, Full)
              let events, rejected = hurtBram |> afterNo [ pay; heal "Old Tam's care" ]
              Expect.isEmpty events "nothing"
              Expect.equal rejected [ pay; heal "Old Tam's care" ] "both"

              let events, rejected = hurtBram |> afterNo [ heal "a prayer to the dawn" ]
              Expect.isEmpty rejected "a heal that does not name him"
              Expect.isNonEmpty (healed events) "healed"

              let potion = hurtBram.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy bramId)
              let _, rejected = hurtBram |> afterNo [ DestroyItem(potion.Id, "drunk"); heal "Old Tam's tonic" ]
              Expect.isEmpty rejected "an item used up"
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

          test "a Heal beside the paid care of the same patient is the care again; a potion used up is not" {
              let again = Heal(bramId, "Old Tam's care", Light)

              let all = Heal(bramId, "Old Tam's care", Full)

              // A full Heal first closes the wound, and the care would find nobody hurt.
              for ops in [ [ all; tend; pay ]; [ pay; all; tend ] ] do
                  let events, rejected = hurtBram |> page 1 [] ops
                  Expect.equal (healed events) [ bramId, 1 ] "the care alone"
                  Expect.equal (rejected |> List.map fst) [ all ] "the full Heal"

              for ops in [ [ pay; tend; again ]; [ again; tend; pay ] ] do
                  let events, rejected = hurtBram |> page 1 [] ops
                  Expect.equal (healed events) [ bramId, 1 ] "the care alone"
                  Expect.equal (rejected |> List.map fst) [ again ] "the Heal"

              let events, rejected = hurtBram |> page 1 [] [ pay; again ]
              Expect.isEmpty rejected "no paid care: the Heal is judged as before"
              Expect.isNonEmpty (healed events) "healed"

              let potion = hurtBram.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy bramId)

              let events, rejected = hurtBram |> page 1 [] [ pay; tend; DestroyItem(potion.Id, "drunk"); again ]

              Expect.isEmpty rejected "used up"
              Expect.equal (List.length (healed events)) 2 "both heal"

              let events, rejected =
                  hurtBram
                  |> change miraId (fun mira ->
                      { mira with
                          Hp = { mira.Hp with Current = 1 } })
                  |> page 1 [] [ pay; tend; Heal(miraId, "a salve", Light) ]

              Expect.isEmpty rejected "another member's heal stands"
              Expect.equal (healed events |> List.map fst) [ bramId; miraId ] "both"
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
                    "hidden",
                    (fun tam ->
                        { tam with
                            Tags = tam.Tags.Add "hidden" })
                    "a beast", (fun tam -> { tam with StatBlock = Some "wolf" })
                    "elsewhere",
                    (fun tam ->
                        { tam with
                            Location = LocationId "ledge-cave" }) ] do
                  let scene = hurtBram |> change tamId edit
                  Expect.isFalse (Care.healers scene |> List.exists (fun person -> person.Id = tamId)) name
          }

          test "who may be tended: a hurt member; an unhurt party offers no healer" {
              Expect.isEmpty (Care.healers world) "nobody is hurt"
              world |> page 2 [] [ pay; tend ] |> snd |> refusedWith "Bram is not a hurt party member"

              hurtBram
              |> page 2 [] [ pay; TendWound(HealerId "old-tam", miraId) ]
              |> snd
              |> refusedWith "Mira is not"

              let dead = down hurtBram |> change bramId (fun bram -> { bram with Life = Dead })
              Expect.isEmpty (Care.healers dead) "nobody tends the dead"
              dead |> page 2 [] [ pay; tend ] |> snd |> refusedWith "Bram is not a hurt party member"
          }

          test "a member who is down comes round with the die's hit points" {
              let scene = down hurtBram
              Expect.isNonEmpty (Care.healers scene) "offered"

              let context =
                  { ctx [ 3 ] with
                      Denials = Some(Denials.ofPage scene []) }

              let after, events, rejected = Decide.applyOps context scene [ pay; tend ]
              Expect.isEmpty rejected "accepted"
              Expect.equal (healed events) [ bramId, 3 ] "the die"
              Expect.equal after.Characters[bramId].Life Alive "awake"
              Expect.isFalse (after.Characters[bramId].Conditions.ContainsKey Unconscious) "not unconscious"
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
