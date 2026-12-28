/// Robbers ask for half of the party's gold, and go when they have it (#531, docs/design/robbers.md sections 7 and 8).
module RPGGen.Core.Tests.RansomTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, private bramId = CharacterId "mira", CharacterId "bram"

let private banditId, private captainId, private wolfId =
    CharacterId "bandit", CharacterId "captain", CharacterId "wolf"

let private way = (Commands.exits world).Head.To

let private one id side zone initiative =
    { Id = id
      Side = side
      Initiative = initiative
      Zone = zone }

let private withGold mira bram (current: World) =
    Evolve.fold
        current
        [ GoldChanged(miraId, mira - current.Characters[miraId].Purse)
          GoldChanged(bramId, bram - current.Characters[bramId].Purse) ]

/// The fixture's party with this gold against these foes, before any aim.
let private against (foes: (string * string) list) mira bram =
    let made, _ =
        foes
        |> List.filter (fun (name, _) -> name <> "Wolf")
        |> List.map (fun (name, block) -> npc name (Some block))
        |> apply world

    let ids = foes |> List.map (fun (name, _) -> CharacterId(name.ToLowerInvariant()))

    Evolve.fold
        (withGold mira bram made)
        ((ids |> List.map (fun id -> AttitudeChanged(id, Hostile)))
         @ [ FightBegan
                 { Round = 1
                   Order =
                     [ one miraId PartySide None 20; one bramId PartySide None 19 ]
                     @ (ids |> List.mapi (fun index id -> one id FoeSide (Some Close) (10 - index)))
                   Timers = []
                   StartedOnPage = 3
                   Fled = None
                   Edges = None } ])

let private rob = List.map (fun id -> FoeAimed(id, FoeAim.Rob))
let private gang = [ "Bandit", "bandit"; "Captain", "bandit-captain" ]
let private gangIds = [ banditId; captainId ]

/// The gang after its demand, the party with 25 gold: 13 are asked for.
let private demanded = Evolve.fold (against gang 15 10) (rob gangIds @ [ RansomAsked(captainId, 13) ])

let private order actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private round pays seed current orders =
    Combat.playRoundAnswered pays [] RulingAnswers.none None seed 4 current [] [] orders
    |> Option.defaultWith (fun () -> failtest "a round is played")

let private payOrders current orders =
    Ransom.paying current Ransom.anybody orders |> Option.defaultWith (fun () -> failtest "it is paid")

/// The page in which the party pays, with these orders beside it.
let private pay seed current orders = round (Some Ransom.anybody) seed current (payOrders current orders)

let private purse (current: World) id = current.Characters[id].Purse
let private events (play: RoundPlay) = play.Outcome.Events
let private after (play: RoundPlay) = play.Outcome.World

let private sumAsked mira bram =
    Ransom.asked (Evolve.fold (against gang mira bram) (rob gangIds))
    |> List.map (function
        | RansomAsked(by, gold) -> by, gold
        | other -> failtest $"{other}")

let private seeds = [ 1UL .. 25UL ]

let private demandTests =
    testList
        "the demand"
        [ test "C1: half of the gold, rounded up, by the chief; none for a poor party" {
              for mira, bram, sum in [ 9, 0, 5; 4, 6, 5; 15, 10, 13; 300, 1, 151 ] do
                  Expect.equal (sumAsked mira bram) [ captainId, sum ] $"{mira + bram} gold"

              for mira, bram in [ 0, 0; 1, 0; 5, 3 ] do
                  Expect.isEmpty (sumAsked mira bram) $"{mira + bram} gold"
          }

          test "it comes as the round ends in which the robbers' aim is known, and only then" {
              let current = against gang 15 10
              let still = [ order miraId "waits" (Dodge "waits"); order bramId "waits" (Dodge "waits") ]

              let first wants =
                  Combat.playRoundAnswered None wants RulingAnswers.none None 5UL 4 current [] [] still |> Option.get

              let asked play = events play |> List.filter _.IsRansomAsked
              let played = first [ banditId, FoeAim.Rob; captainId, FoeAim.Rob ]
              Expect.equal (asked played) [ RansomAsked(captainId, 13) ] "asked"
              Expect.equal (List.last (events played)) (RansomAsked(captainId, 13)) "as the round ends"
              Expect.isEmpty (asked (first [ banditId, FoeAim.DriveOff; captainId, FoeAim.DriveOff ])) "no robbers"
              Expect.isEmpty (asked (round None 6UL (after played) still)) "not again"
          }

          test "nobody asks who cannot talk, with no way out in sight, or with nobody who could pay" {
              let current = Evolve.fold (against gang 15 10) (rob gangIds)
              Expect.isNonEmpty (Ransom.asked current) "they ask"

              let shut =
                  let place = current.Locations[current.PartyLocation]

                  { current with
                      Locations =
                          current.Locations.Add(
                              place.Id,
                              { place with
                                  Exits =
                                      place.Exits
                                      |> List.map (fun exit ->
                                          { exit with
                                              Tags = exit.Tags.Add "locked" }) }
                          ) }

              Expect.isEmpty (Ransom.asked shut) "locked in"

              let out = [ miraId; bramId ] |> List.map (fun id -> ConditionAdded(id, Unconscious, None))
              Expect.isEmpty (Ransom.asked (Evolve.fold current out)) "nobody can act"

              let wolf = Evolve.fold (against [ "Wolf", "wolf" ] 15 10) (rob [ wolfId ])
              Expect.isEmpty (Ransom.asked wolf) "a wolf"
          }

          test "C7: ten rounds of refusing change nothing about it" {
              let still = [ order miraId "says no" (Dodge "no"); order bramId "says no" (Dodge "no") ]

              for round' in 1..10 do
                  let current = Evolve.fold demanded [ RoundBegan round' ]
                  let played = after (round None (uint64 round') current still)
                  Expect.equal played.Ransom demanded.Ransom "the same demand"

              Expect.equal (Ransom.stands (withGold 5 3 demanded)) None "it lapses with the gold"
          } ]

let private paidTests =
    testList
        "paying"
        [ test "C2, C4, C5: the sum moves once, the robbers go and strike nobody, no XP" {
              for seed in seeds do
                  let played = pay seed demanded []
                  let world' = after played
                  Expect.equal (purse world' miraId + purse world' bramId) 12 "13 less"
                  Expect.equal (purse world' miraId) 2 "the richest first"
                  Expect.equal (purse world' captainId) (purse demanded captainId + 13) "13 more"
                  Expect.hasLength (events played |> List.filter _.IsRansomPaid) 1 "once"
                  Expect.isFalse (played.Outcome.Rolls |> List.exists _.IsAttacked) "no blow by anybody"

                  for robber in gangIds do
                      Expect.equal world'.Characters[robber].Location way "gone"
                      Expect.equal world'.Characters[robber].Attitude Indifferent "no enemy any more"

                  Expect.contains (events played) (FightEnded FightEnd.BoughtOff) "the fight is over"
                  Expect.isNone world'.Combat "over"
                  Expect.isFalse (events played |> List.exists _.IsXpGained) "no XP"
                  Expect.isEmpty (Combat.close world') "nothing more to close"
                  Expect.isNone (Ransom.stands world') "a second payment has nothing to pay"
                  Expect.isNone (Ransom.paying world' Ransom.anybody []) "nor orders"
          }

          test "the hero whom the words name pays, if they have the sum; else the richest" {
              let hands who words = order who words (NoRoll "a gift")

              let named input orders = (Ransom.payer (withGold 13 14 demanded) input orders).Named

              Expect.equal
                  (named
                      "Mira hands over the gold while Bram keeps his shield up."
                      [ hands miraId "Mira hands over her gold"; order bramId "Bram raises his shield" (Dodge "wary") ])
                  (Some miraId)
                  "the one who gives"

              Expect.equal (named "We pay them." [ hands miraId "Mira offers the gold" ]) None "nobody is named"

              Expect.equal
                  (named "Take it, says Mira." [ hands miraId "Mira gives it"; hands bramId "Bram hands over the gold" ])
                  (Some miraId)
                  "the reader's other hero is not in the words"

              Expect.equal
                  (named "Mira and Bram pay." [ hands miraId "Mira pays"; hands bramId "Bram pays" ])
                  None
                  "two"

              let paidBy mira bram =
                  let current = withGold mira bram demanded
                  let payer: Ransom.Payer = { Named = Some miraId }
                  let orders = Ransom.paying current payer [] |> Option.get
                  let played = round (Some payer) 3UL current orders

                  let intent = orders |> List.find (fun one -> one.Actor = miraId) |> _.Intent
                  purse (after played) miraId, purse (after played) bramId, intent

              Expect.equal (paidBy 13 14) (0, 14, "Mira hands over the gold that Captain asks for") "she has it"

              Expect.equal
                  (paidBy 12 14)
                  (12, 1, "Mira has too little gold for it, keeps still and strikes nobody")
                  "she has not"
          }

          test "where a page tells the sum, it must tell who gave it" {
              let tells = Ransom.tellsPayers demanded [ bramId ] 13

              for page in
                  [ "Bram hands over 13 gold."
                    "Mira waits. Bram steps forward. He counts out thirteen gold pieces. Mira sighs." ] do
                  Expect.isTrue (tells page) page

              for page in
                  [ "Mira hands over 13 gold."
                    "Bram waits. Mira counts out thirteen gold pieces."
                    "The robber takes 13 gold."
                    "Bram hands over the gold." ] do
                  Expect.isFalse (tells page) page
          }

          test "C5: a foe beaten before is still paid for" {
              let beaten = Evolve.fold demanded [ LifeChanged(banditId, Dead) ]
              let played = pay 3UL beaten []

              let xp =
                  events played
                  |> List.sumBy (function
                      | XpGained(_, amount) -> amount
                      | _ -> 0)

              Expect.isGreaterThan xp 0 "for the bandit"
              Expect.isLessThanOrEqual xp (Xp.foeXp beaten banditId) "not for the captain"
          }

          test "C6: with another foe the fight goes on without them" {
              let mixed =
                  Evolve.fold
                      (against (gang @ [ "Wolf", "wolf" ]) 15 10)
                      (rob gangIds @ [ FoeAimed(wolfId, FoeAim.Feed); RansomAsked(captainId, 13) ])

              let played = pay 5UL mixed []
              let world' = after played

              Expect.equal
                  (world'.Combat |> Option.map (fun fight -> CombatOrders.allOn fight FoeSide |> List.map _.Id))
                  (Some [ wolfId ])
                  "the wolf"

              Expect.isFalse (events played |> List.exists _.IsFightEnded) "not over"
              Expect.isTrue (events played |> List.exists _.IsRansomPaid) "paid"
          }

          test "C8: robbers badly hurt take the gold and go; they do not give up" {
              let hurt =
                  gangIds
                  |> List.map (fun id ->
                      let hp = demanded.Characters[id].Hp
                      Damaged(id, hp.Max - 1, Slashing, "a blade", { hp with Current = 1 }))
                  |> Evolve.fold demanded

              for seed in seeds do
                  let played = pay seed hurt []
                  Expect.isTrue (events played |> List.exists _.IsRansomPaid) "paid"

                  Expect.equal
                      (events played
                       |> List.choose (function
                           | CombatantLeft(who, how) -> Some(who, how)
                           | _ -> None))
                      [ banditId, LeftHow.Paid; captainId, LeftHow.Paid ]
                      "they leave with it"
          }

          test "a party that pays and leaves is let go, and the robbers stay" {
              let played = pay 7UL demanded [ order miraId "leaves" (Flee way); order bramId "leaves" (Flee way) ]
              let world' = after played
              Expect.equal world'.PartyLocation way "the party is away"
              Expect.equal world'.Characters[captainId].Location demanded.PartyLocation "the robbers are not"
              Expect.isFalse (played.Outcome.Rolls |> List.exists _.IsAttacked) "no parting hit"
              Expect.isNone world'.Combat "over"
              Expect.equal (purse world' miraId + purse world' bramId) 12 "paid"
          }

          test "a robber who could not act as the paid round began strikes nobody in it" {
              let met = Evolve.fold demanded [ RansomMet None ]
              let combat = met.Combat.Value
              let filled, _ = CombatOrders.withDefaults met combat [] []

              for robber in gangIds do
                  Expect.isTrue (filled |> List.exists (fun one -> one.Actor = robber && one.Kind.IsDodge)) "holds"
          }

          test "C9, C4: going after them starts no fight, and they never ask again" {
              let world' = Evolve.fold (after (pay 5UL demanded [])) [ PartyMoved(way, [ miraId; bramId ]) ]

              Expect.isFalse
                  (world'.Characters.Values |> Seq.exists (fun one -> one.Location = way && one.Attitude = Hostile))
                  "no enemy where they went"

              let again =
                  Evolve.fold
                      world'
                      ((gangIds |> List.map (fun id -> AttitudeChanged(id, Hostile)))
                       @ [ FightBegan demanded.Combat.Value ]
                       @ rob gangIds
                       @ [ GoldChanged(miraId, 100) ])

              Expect.isEmpty (Ransom.asked again) "never again"
          }

          test "a payment that did not come about is off in the next round" {
              let met = Evolve.fold demanded [ RansomMet None ]
              Expect.isTrue (Ransom.isMet met) "in this round"
              let next = Evolve.fold met [ RoundBegan 3 ]
              Expect.isFalse (Ransom.isMet next) "not in the next"
              Expect.isSome (Ransom.stands next) "the demand is still there"
          } ]

let private blowTests =
    testList
        "C3: a blow beside it"
        [ test "an attack, a shove or a harmful spell: nothing is paid" {
              for kind in
                  [ Attack(banditId, None)
                    Contest(SkillCheck Athletics, banditId, SkillCheck Athletics)
                    Cast(SpellId "sacred-flame", [ banditId ]) ] do
                  Expect.isNone
                      (Ransom.paying demanded Ransom.anybody [ order bramId "strikes the bandit" kind ])
                      $"{kind}"
          }

          test "throwing the purse is no blow; throwing it with a blow is" {
              let toss = order miraId "tosses her purse at the captain's feet" (Attack(captainId, None))
              Expect.isSome (Ransom.paying demanded Ransom.anybody [ toss ]) "only the purse"

              let charge = order miraId "throws the purse to the cutthroat in charge" (Attack(captainId, None))
              Expect.isSome (Ransom.paying demanded Ransom.anybody [ charge ]) "no blow in the words for him"
              let both = order miraId "tosses the purse and stabs the captain" (Attack(captainId, None))
              Expect.isNone (Ransom.paying demanded Ransom.anybody [ both ]) "a trick"
          }

          test "without a payment no gold moves and the demand stands" {
              for seed in seeds do
                  let world' =
                      after (
                          round
                              None
                              seed
                              demanded
                              [ order miraId "waits" (Dodge "waits"); order bramId "waits" (Dodge "waits") ]
                      )

                  Expect.equal (purse world' miraId + purse world' bramId) 25 "none"
                  Expect.equal world'.Ransom demanded.Ransom "it stands"
          }

          test "nobody who gave no order strikes in a paid round" {
              let last = [ order bramId "strikes" (Attack(banditId, None)) ]

              let played =
                  Combat.playRoundAnswered
                      (Some Ransom.anybody)
                      []
                      RulingAnswers.none
                      None
                      5UL
                      4
                      demanded
                      []
                      last
                      (payOrders demanded [])
                  |> Option.get

              Expect.isFalse (played.Outcome.Rolls |> List.exists _.IsAttacked) "no repeated blow"
          } ]

/// The gang paid, then met again and beaten, with this much gold on the captain.
let private beatenLater taken =
    let paid = after (pay 5UL demanded [])

    Evolve.fold
        paid
        [ PartyMoved(way, [ miraId; bramId ])
          AttitudeChanged(captainId, Hostile)
          FightBegan
              { demanded.Combat.Value with
                  Order =
                      [ one miraId PartySide None 20
                        one bramId PartySide None 19
                        one captainId FoeSide (Some Close) 10 ] }
          GoldChanged(captainId, -taken)
          LifeChanged(captainId, Dead) ]

let private backTests =
    let returned = List.filter (fun (event: Event) -> event.IsRansomReturned)

    testList
        "C11: the gold comes back"
        [ test "once, the sum that was paid, to those who paid it" {
              let won = beatenLater 0
              let closing = Combat.close won
              Expect.equal (returned closing) [ RansomReturned(captainId, [ miraId, 13 ]) ] "from the captain"
              let world' = Evolve.fold won closing
              Expect.equal (purse world' miraId + purse world' bramId) 25 "as before"
              Expect.equal (purse world' captainId) (purse demanded captainId) "and the captain as before"
              Expect.isEmpty (Ransom.returned { world' with Combat = won.Combat }) "never twice"
          }

          test "not from one who no longer has it" {
              Expect.isEmpty (returned (Combat.close (beatenLater (purse demanded captainId + 1)))) "it is spent"
          } ]

let private resolverTests =
    let gold who amount = ChangeGold(who, amount)

    let kept before current events ops = Ransom.dropGold before current events Set.empty ops |> fst

    testList
        "C10: the answer's own orders for that gold"
        [ test "beside a demand, a payment or a return they are dropped" {
              let ops = [ gold miraId -13; gold captainId 13; gold bramId 13 ]
              Expect.isEmpty (kept demanded demanded [] ops) "a demand"
              let played = pay 5UL demanded []
              Expect.isEmpty (kept demanded (after played) (events played) ops) "a payment"
              let won = beatenLater 0
              Expect.isEmpty (kept won won [] [ gold miraId 13; gold captainId -13 ]) "a return"
          }

          test "a hero's thing in a robber's hands is dropped too, other orders are not" {
              let sword = demanded.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy miraId) |> _.Id

              let ops =
                  [ TransferItem(sword, Destination "captain")
                    TransferItem(sword, Destination "bram")
                    AwardXp("a good deed", Low) ]

              Expect.equal (kept demanded demanded [] ops) ops.Tail "only the first"
          }

          test "a return is not paid twice: not shared out, nor in a fight that began on the page" {
              let won = beatenLater 0
              let shared = [ gold miraId 7; gold bramId 6; gold captainId -13 ]
              Expect.isEmpty (kept won won [] shared) "shared out"
              Expect.isEmpty (kept { won with Combat = None } won [] [ gold miraId 13 ]) "the fight's first page"
          }

          test "loot of a beaten gang stands, both halves; while one still waits, neither does" {
              let ops = [ gold miraId 8; gold captainId -8 ]
              let beaten = Evolve.fold demanded (gangIds |> List.map (fun id -> LifeChanged(id, Dead)))
              Expect.equal (kept demanded beaten [] ops) ops "the field is won"
              Expect.isEmpty (kept demanded beaten [] [ gold miraId -13 ]) "nobody pays the dead"
              Expect.isEmpty (kept demanded demanded [] ops) "one waits"
          }

          test "in a fight without a demand nothing is dropped" {
              let plain = Evolve.fold (against gang 15 10) (rob gangIds)
              let ops = [ gold miraId -13; gold captainId 13 ]
              Expect.equal (kept plain plain [] ops) ops "as before"
          }

          test "a lower price that the dice won stands when every robber stops for it" {
              let stops = gangIds |> List.map (fun id -> SetAttitude(id, Indifferent))
              let ops = gold miraId -5 :: stops
              Expect.equal (Ransom.dropGold demanded demanded [] (Set.ofList gangIds) ops |> fst) ops "won"
              Expect.equal (kept demanded demanded [] ops) stops "not won"
          }

          test "C12: a line that asks for another sum" {
              for says in [ "Thirteen gold, or bleed."; "Thirteen gold for the two of you!"; "Your money, now." ] do
                  Expect.isFalse (Ransom.asksOther 13 says) says

              Expect.isFalse (Ransom.asksOther 151 "A hundred and fifty-one gold!") "past a hundred"
              Expect.isTrue (Ransom.asksOther 151 "200 gold!") "in figures"

              for says in [ "Fifty gold!"; "Give us 20 gold pieces."; "Ten gold each." ] do
                  Expect.isTrue (Ransom.asksOther 13 says) says
          } ]

[<Tests>]
let tests =
    testList "robbers who are paid (#531)" [ demandTests; paidTests; blowTests; backTests; resolverTests ]
