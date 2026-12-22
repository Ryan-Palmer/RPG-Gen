/// Paid care (#250, docs/design/paid-care.md): one op moves the coin and heals 1d4, or does neither.
module RPGGen.Core.Tests.CareTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private tamId = CharacterId "old-tam"
let private tam = HealerId "old-tam"
let private tend = TendWound(tam, bramId, miraId, 20)

let private change id edit (current: World) =
    { current with
        Characters = current.Characters.Add(id, edit current.Characters[id]) }

let private withHp hp (character: Character) =
    { character with
        Hp = { character.Hp with Current = hp } }

let private hurtBram = world |> change bramId (fun bram -> withHp (bram.Hp.Max - 6) bram)

/// The world after `ops` on an exploration page, the events, and each refused op with its reason.
let private pageWith edit die played ops before =
    let context =
        { ctx (List.replicate 6 die) with
            Denials = Some(edit (Denials.ofPage before played)) }

    let after, events, rejected = Decide.applyOps context before ops
    after, events, rejected |> List.map (fun rejection -> rejection.Op, String.concat "; " rejection.Errors)

let private page die ops before = pageWith id die [] ops before

let private answered person yes (denials: Denials.Denials) =
    let ask: Asked.Ask =
        { Person = person
          Favour = Asked.Favour.Deed
          Open = true
          Named = true }

    { denials with
        Answer = Asked.answer ask (Some yes) }

/// A page where Old Tam said no to a deed.
let private afterNo ops before = pageWith (answered tamId false) 2 [] ops before

let private healed events =
    events
    |> List.choose (function
        | Healed(who, amount, _) -> Some(who, amount)
        | _ -> None)

let private coin (events: Event list) =
    events
    |> List.choose (function
        | GoldChanged(who, cp) -> Some(who, cp)
        | _ -> None)

/// `op` alone is refused, with this reason, and neither coin nor hit points move.
let private nothing (words: string) op before =
    let after, _, rejected = before |> page 2 [ op ]
    Expect.equal after.Characters before.Characters words

    match rejected with
    | [ refused, why ] when refused = op -> Expect.stringContains why words "the reason"
    | other -> failtestf "expected only the care refused, got %A" other

[<Tests>]
let tests =
    testList
        "paid care (#250)"
        [ test "the payer pays the healer and the patient gets the die: 1 to 4" {
              for die in 1..4 do
                  let _, events, rejected = hurtBram |> page die [ tend ]
                  Expect.isEmpty rejected "accepted"
                  Expect.equal (healed events) [ bramId, die ] "the die, and no more"
                  Expect.equal (coin events) [ miraId, -20; tamId, 20 ] "from Mira to Tam"
          }

          test "care never gives more than the least a Potion of Healing gives" {
              let potion = Srd.healDice Light |> Option.get
              let least = snd (Rng.roll (Rng.fixedRolls [ 1; 1 ]) potion)
              Expect.isLessThanOrEqual (snd (Rng.roll (Rng.fixedRolls [ 4 ]) Srd.careDice)) least "4 against 2d4+2"
          }

          test "every check that fails moves neither coin nor hit points" {
              hurtBram |> nothing "price must be above 0" (TendWound(tam, bramId, miraId, 0))
              hurtBram |> nothing "price must be above 0" (TendWound(tam, bramId, miraId, -20))
              hurtBram |> nothing "has only" (TendWound(tam, bramId, miraId, 1_000_000))
              hurtBram |> nothing "is not a party member" (TendWound(tam, bramId, tamId, 1))
              hurtBram |> nothing "cannot tend a wound" (TendWound(HealerId "mira", bramId, miraId, 20))
              hurtBram |> nothing "Mira is not a hurt party member" (TendWound(tam, miraId, miraId, 20))
              hurtBram |> nothing "Old Tam is not a hurt party member" (TendWound(tam, tamId, miraId, 20))
              world |> nothing "Bram is not a hurt party member" tend
          }

          test "a member with exactly the price can pay it" {
              let scene = hurtBram |> change miraId (fun mira -> { mira with Gold = 20 })
              let after, _, rejected = scene |> page 2 [ tend ]
              Expect.isEmpty rejected "accepted"
              Expect.equal after.Characters[miraId].Gold 0 "all she had"
          }

          test "the healer says no: nobody is charged, whatever else the page does (#263)" {
              for more in [ []; [ MoveCharacter(tamId, Place "ledge-cave") ]; [ SetFact("tam", "shakes his head") ] ] do
                  let _, events, rejected = hurtBram |> afterNo (tend :: more)
                  Expect.isEmpty (coin events) $"%A{more}: no coin"
                  Expect.isEmpty (healed events) $"%A{more}: no healing"
                  Expect.equal (rejected |> List.map fst) [ tend ] $"%A{more}: only the care"
          }

          test "his yes does not bar the care, nor another person's no, nor his own act refused (#249)" {
              for name, edit in
                  [ "yes", answered tamId true; "another's no", answered (CharacterId "someone-else") false ] do
                  let _, events, rejected = hurtBram |> pageWith edit 2 [] [ tend ]
                  Expect.isEmpty rejected name
                  Expect.equal (healed events) [ bramId, 2 ] name

              let reason = "only the party acts on the player's word"

              let puppet =
                  { Actor = tamId
                    Intent = "Old Tam dresses the wound"
                    Kind = Impossible reason },
                  [ Refused(tamId, reason) ]

              let _, events, rejected = hurtBram |> pageWith id 2 [ puppet ] [ tend ]
              Expect.isEmpty rejected "accepted"
              Expect.equal (healed events) [ bramId, 2 ] "healed"
          }

          test "two members who chip in write two prices: refused care charges neither" {
              let ops = [ tend; TendWound(tam, bramId, bramId, 5) ]
              let _, events, rejected = hurtBram |> afterNo ops
              Expect.isEmpty (coin events) "nobody pays"
              Expect.equal (rejected |> List.map fst) ops "both refused"
          }

          test "honest payments beside refused care stand, with what they bought" {
              let bribe = [ ChangeGold(miraId, -50); SetAttitude(tamId, Friendly) ]
              let toll = [ ChangeGold(bramId, -5); SetFact("toll", "paid") ]
              let news = [ ChangeGold(miraId, -30); AddLore("The cave floods at dusk.") ]

              // His no to a deed bars his warming (#263), so the bribe here goes with care refused for want of a wound.
              let _, events, rejected = world |> page 2 (tend :: bribe)
              Expect.equal (coin events) [ miraId, -50 ] "the bribe"
              Expect.equal (rejected |> List.map fst) [ tend ] "only the care"

              for name, payment in [ "a toll", toll; "news", news ] do
                  let _, events, rejected = hurtBram |> afterNo (payment @ [ tend ])
                  Expect.equal (coin events |> List.length) 1 name
                  Expect.equal (rejected |> List.map fst) [ tend ] $"{name}: only the care"
          }

          test "a Heal that names the healer who refused is judged like any other" {
              let heal = Heal(bramId, "Mira binds it herself after Tam refuses", Light)
              let _, events, rejected = hurtBram |> afterNo [ heal ]
              Expect.isEmpty rejected "accepted"
              Expect.isNonEmpty (healed events) "healed"
          }

          test "the price written again as a ChangeGold is dropped, care given or not; any other charge stays" {
              let again = ChangeGold(miraId, -20)
              let lore = AddLore "The cave floods at dusk."

              for ops in [ [ again; tend; lore ]; [ tend; again; lore ]; [ again; tend; again; lore ] ] do
                  let once = Care.once ops
                  Expect.equal once [ tend; lore ] "only the charge goes"
                  let _, events, rejected = hurtBram |> page 2 once
                  Expect.isEmpty rejected "nothing for a repair"
                  Expect.equal (coin events) [ miraId, -20; tamId, 20 ] "paid once"
                  let _, events, _ = hurtBram |> afterNo once
                  Expect.isEmpty (coin events) "refused care charges nothing"

              let both = Care.once [ again; tend; ChangeGold(tamId, 20); lore ]
              Expect.equal both [ tend; lore ] "the healer's half goes too"

              for other in
                  [ ChangeGold(miraId, -5); ChangeGold(bramId, -20); ChangeGold(tamId, 5); ChangeGold(miraId, 20) ] do
                  Expect.equal (Care.once [ tend; other ]) [ tend; other ] $"%A{other}"

              Expect.equal (Care.once [ again; lore ]) [ again; lore ] "no care, no change"
          }

          test "goods a paid healer hands over are not questioned, and a question is told of the payment (#245)" {
              let rope = hurtBram.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy tamId)
              let handed = TransferItem(rope.Id, Destination "mira")
              let denials = Denials.ofPage hurtBram []

              Expect.isSome (Legality.asked denials [ handed ] hurtBram handed) "a gift is asked about"
              Expect.isNone (Legality.asked denials [ tend; handed ] hurtBram handed) "paid"

              match Legality.alongside hurtBram [ tend ] with
              | [ said ] -> Expect.stringContains said "Mira pays Old Tam" "the fact"
              | other -> failtestf "one fact, got %A" other
          }

          test "care refused is a price not paid: an agreed gift beside it is asked about (#263)" {
              let agreed = (answered tamId true (Denials.ofPage hurtBram [])).Answer
              Expect.isSome (Asked.paidFor hurtBram [] agreed) "nothing refused"
              Expect.isNone (Asked.paidFor hurtBram [ ChangeGold(miraId, -20) ] agreed) "a refused charge"
              Expect.isNone (Asked.paidFor hurtBram [ tend ] agreed) "refused care"
          }

          test "who may tend: not a foe, or someone who cannot act, is unseen or is elsewhere" {
              Expect.contains (Care.healers hurtBram |> List.map _.Id) tamId "Tam may"

              for name, edit in
                  [ "hostile", (fun (person: Character) -> { person with Attitude = Hostile })
                    "dead", (fun person -> { person with Life = Dead })
                    "unconscious",
                    (fun person ->
                        { person with
                            Conditions = person.Conditions.Add(Unconscious, None) })
                    "hidden",
                    (fun person ->
                        { person with
                            Tags = person.Tags.Add "hidden" })
                    "a beast", (fun person -> { person with StatBlock = Some "wolf" })
                    "elsewhere",
                    (fun person ->
                        { person with
                            Location = LocationId "ledge-cave" }) ] do
                  let scene = hurtBram |> change tamId edit
                  Expect.isFalse (Care.healers scene |> List.exists (fun person -> person.Id = tamId)) name
                  scene |> nothing "cannot tend a wound" tend |> ignore
          }

          test "nobody hurt, or only the dead: no healer is offered" {
              Expect.isEmpty (Care.healers world) "nobody is hurt"
              let dead = hurtBram |> change bramId (fun bram -> { withHp 0 bram with Life = Dead })
              Expect.isEmpty (Care.healers dead) "nobody tends the dead"
              dead |> nothing "Bram is not a hurt party member" tend
          }

          test "a member who is down comes round with the die's hit points" {
              let scene =
                  hurtBram
                  |> change bramId (fun bram ->
                      { withHp 0 bram with
                          Life = Down
                          Conditions = bram.Conditions.Add(Unconscious, None).Add(Prone, None) })

              Expect.isNonEmpty (Care.healers scene) "offered"
              let after, events, rejected = scene |> page 3 [ tend ]
              Expect.isEmpty rejected "accepted"
              Expect.equal (healed events) [ bramId, 3 ] "the die"
              Expect.equal after.Characters[bramId].Life Alive "awake"
              Expect.isFalse (after.Characters[bramId].Conditions.ContainsKey Unconscious) "not unconscious"
          }

          test "no care on a round page" {
              let context = { ctx [ 2 ] with RoundPage = true }
              let _, events, rejected = Decide.applyOps context hurtBram [ tend ]
              Expect.equal (rejected |> List.map _.Op) [ tend ] "refused"
              Expect.isEmpty (coin events) "and free"
          } ]
