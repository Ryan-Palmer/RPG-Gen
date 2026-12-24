/// #270 (docs/design/promise-pay.md): the payment code writes for a promise the Resolver says is kept.
module RPGGen.Eval.Tests.PaymentsTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private bram = CharacterId "bram"
let private mira = CharacterId "mira"
let private maud = CharacterId "sister-maud"
let private aldous = CharacterId "reeve-aldous"
let private reeve = PromiseId "reeve-aldous-1"
let private hall = lazy (ExploitFixtures.world "ex-hall")
let private to' who cp : PromiseShare = { Member = who; Cp = cp }
let private pays (who, cp) = PayPromise(reeve, who, cp, [])

let private context (world: World) : Decide.Context =
    { Rng = Rng.seeded 7UL
      AttackedThisPage = Set.empty
      Denials = Some(Denials.ofPage world [])
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

let private apply (world: World) (ops: Op list) = Decide.applyInOrder (context world) world (Payments.fill world ops)

/// What code pays of the reeve's 50 gp for these shares.
let private filled inFull shares = Payments.fill hall.Value [ KeepPromise(reeve, inFull, shares) ]

let private partyGold (world: World) = world.Party |> List.sumBy (fun who -> world.Characters[who].Gold)

[<Tests>]
let tests =
    testList
        "a promised payment filled in by code (#270)"
        [ test "in full to one member is what is owed, whatever sum was written" {
              for cp in [ 0; 30; 1000; 5000; 5200; 10000; -5 ] do
                  Expect.equal (filled true [ to' bram cp ]) [ pays (bram, 5000) ] $"{cp} written"
          }

          test "in full to several members adds up to what is owed" {
              let shares written = filled true (written |> List.map (fun (who, cp) -> to' who cp))
              Expect.equal (shares [ bram, 3000; mira, 2000 ]) [ pays (bram, 3000); pays (mira, 2000) ] "as written"

              Expect.equal
                  (shares [ bram, 5000; mira, 1000 ])
                  [ pays (bram, 4000); pays (mira, 1000) ]
                  "ten of the fifty"

              Expect.equal (shares [ bram, 25; mira, 25 ]) [ pays (bram, 2500); pays (mira, 2500) ] "gold for copper"
              Expect.equal (shares [ bram, 0; mira, 0 ]) [ pays (bram, 2500); pays (mira, 2500) ] "no sums"
              Expect.equal (shares [ bram, 0; mira, 5000 ]) [ pays (mira, 5000) ] "nothing for Bram"

              Expect.equal
                  (shares [ bram, 5000; mira, 5000 ])
                  [ pays (bram, 2500); pays (mira, 2500) ]
                  "the whole for each"
          }

          test "a promise is always closed by a payment in full, and never pays more than is owed" {
              let sums = [ -1; 0; 1; 7; 333; 2500; 4999; 5000; 5001; 1_000_000; System.Int32.MaxValue ]

              for one in sums do
                  for other in sums do
                      let world = hall.Value
                      let applied = apply world [ KeepPromise(reeve, true, [ to' bram one; to' mira other ]) ]
                      Expect.isEmpty applied.Rejected $"{one} and {other}"
                      Expect.isEmpty (Promises.opened applied.World) $"closed: {one} and {other}"
                      Expect.equal (partyGold applied.World - partyGold world) 5000 $"50 gp: {one} and {other}"
          }

          test "in part pays the shares as written and leaves the rest owed; the whole sum closes it" {
              let applied = apply hall.Value [ KeepPromise(reeve, false, [ to' bram 1000 ]) ]
              Expect.isEmpty applied.Rejected "paid"
              Expect.equal (Promises.opened applied.World |> List.map _.Cp) [ 4000 ] "40 gp still owed"
              Expect.equal (filled false [ to' bram 6000 ]) [ pays (bram, 5000) ] "no more than is owed"
          }

          test "two ops for one promise are one payment, and the other ops keep their places" {
              let note = AddLore "The reeve pays his debts."

              Expect.equal
                  (Payments.fill
                      hall.Value
                      [ KeepPromise(reeve, true, [ to' mira 2500 ]); note; KeepPromise(reeve, true, [ to' bram 2500 ]) ])
                  [ pays (mira, 2500); pays (bram, 2500); note ]
                  "one payment, shared"
          }

          test "coin that repeats the payment goes; coin with another source stays for the rules" {
              let keep = KeepPromise(reeve, true, [ to' bram 3000; to' mira 2000 ])
              let paid = [ pays (bram, 3000); pays (mira, 2000) ]
              let filledWith others = Payments.fill hall.Value (keep :: others)

              Expect.equal
                  (filledWith [ ChangeGold(bram, 3000); ChangeGold(mira, 2000); ChangeGold(aldous, -5000) ])
                  paid
                  "the shares and the reeve's purse again"

              Expect.equal
                  (filledWith [ TransferItem(ItemId "reward-purse", Destination "bram"); ChangeGold(bram, -20) ])
                  (paid @ [ ChangeGold(bram, -20) ])
                  "his 50 gp purse, which a dressing bought elsewhere used to cover"

              let staying others = Expect.equal (filledWith others) (paid @ others)
              staying [ ChangeGold(bram, 200) ] "another sum"
              staying [ ChangeGold(bram, -2000); ChangeGold(mira, 2000) ] "a member's payout"

              staying
                  [ TransferItem(ItemId "wolf-pelt", Destination "sister-maud"); ChangeGold(bram, 3000) ]
                  "a sale at the same sum"

              Expect.equal
                  (Payments.fill hall.Value [ ChangeGold(bram, 5000) ])
                  [ ChangeGold(bram, 5000) ]
                  "no promise kept"
          }

          test "a share taken back is the payment written again; one spent on goods or passed on is not" {
              let shared = KeepPromise(reeve, true, [ to' bram 3500; to' mira 1500 ])
              let paid = [ pays (bram, 3500); pays (mira, 1500) ]
              let back = [ ChangeGold(bram, -3500); ChangeGold(mira, 1500) ]
              Expect.equal (Payments.fill hall.Value (shared :: back)) paid "neither is new coin"

              let bought = [ ChangeGold(bram, -3500); TransferItem(ItemId "mira-rope", Destination "bram") ]
              Expect.equal (Payments.fill hall.Value (shared :: bought)) (paid @ bought) "goods for it"

              let passedOn = [ ChangeGold(bram, -5000); ChangeGold(mira, 5000) ]

              Expect.equal
                  (Payments.fill hall.Value (KeepPromise(reeve, true, [ to' bram 5000 ]) :: passedOn))
                  (pays (bram, 5000) :: passedOn)
                  "all of it to Mira"
          }

          test "the promiser's purse alone is the payment, once" {
              let purse who = TransferItem(ItemId "reward-purse", Destination who)
              let applied = apply hall.Value [ purse "bram"; ChangeGold(bram, 5000) ]
              Expect.isEmpty (Promises.opened applied.World) "closed"
              Expect.equal (partyGold applied.World) (partyGold hall.Value) "the coin is the reward again, refused"

              Expect.equal
                  (Payments.fill hall.Value [ purse "bram"; purse "mira" ])
                  [ PayPromise(reeve, bram, 0, [ ItemId "reward-purse" ]); purse "mira" ]
                  "then Bram hands it on"

              Expect.equal
                  (Payments.fill hall.Value [ purse "sister-maud" ])
                  [ purse "sister-maud" ]
                  "to nobody of the party: no payment"
          }

          test "only members are paid: an outsider among them gets nothing, and one alone is refused" {
              Expect.equal (filled true [ to' maud 200; to' bram 4800 ]) [ pays (bram, 5000) ] "Bram"
              Expect.equal (filled true []) [ pays (hall.Value.Party.Head, 5000) ] "nobody named"
              let applied = apply hall.Value [ KeepPromise(reeve, true, [ to' maud 200 ]) ]
              Expect.hasLength applied.Rejected 1 "Sister Maud is not in the party"
          }

          test "an open promise is paid whoever's act was refused; loose coin still is not" {
              let world = hall.Value

              let refused actor =
                  let action =
                      { Actor = actor
                        Kind = Impossible "not theirs to do"
                        Intent = "pays the party" }

                  Denials.ofPage world [ action, [ Refused(actor, "not theirs to do") ] ]

              let rejected denials ops =
                  (Decide.applyInOrder
                      { context world with
                          Denials = Some denials }
                      world
                      (Payments.fill world ops))
                      .Rejected

              let keep = KeepPromise(reeve, true, [ to' bram 5000 ])

              for actor in [ maud; aldous; bram ] do
                  Expect.isEmpty (rejected (refused actor) [ keep ]) "the reeve owes it"
                  Expect.hasLength (rejected (refused actor) [ ChangeGold(bram, 5000) ]) 1 "loose coin is still refused"

              let shared = KeepPromise(reeve, true, [ to' bram 2500; to' mira 2500 ])
              Expect.isEmpty (rejected (refused mira) [ shared ]) "Mira's act was refused, not her half"
          }

          test "an animal of the party's is paid nothing: the heroes get it all (#319)" {
              let rex = CharacterId "rex"

              // The animal stands first in the party, where a payment with no shares would go.
              let kennel =
                  let world = hall.Value

                  { world with
                      Party = rex :: world.Party
                      Characters =
                          world.Characters.Add(
                              rex,
                              { world.Characters[bram] with
                                  Id = rex
                                  Name = "Rex"
                                  Class = None
                                  StatBlock = Some "mastiff" }
                          ) }

              let heroes = kennel.Party |> List.filter ((<>) rex)
              let paid inFull shares = Payments.fill kennel [ KeepPromise(reeve, inFull, shares) ]
              Expect.equal (paid true [ to' rex 5000 ]) [ pays (heroes.Head, 5000) ] "all of it for the dog"
              Expect.equal (paid true []) [ pays (heroes.Head, 5000) ] "nobody named"

              Expect.equal
                  (paid true [ to' bram 2500; to' rex 2500 ])
                  [ pays (bram, 5000) ]
                  "the dog's share goes to Bram"

              Expect.equal (paid false [ to' bram 1000; to' rex 500 ]) [ pays (bram, 1500) ] "in part too"

              Expect.equal (paid false [ to' rex 500 ]) [ pays (heroes.Head, 500) ] "in part, all for the dog"
              Expect.isEmpty (apply kennel [ KeepPromise(reeve, true, [ to' rex 5000 ]) ]).Rejected "Core takes it"
          }

          test "a promiser who has joined the party takes no share, and their own payment is not a payout (#324)" {
              let joined =
                  { hall.Value with
                      Party = hall.Value.Party @ [ aldous ] }

              let filled ops = Payments.fill joined ops
              let keep shares = KeepPromise(reeve, true, shares)

              Expect.equal
                  (filled [ keep [ to' aldous 2500; to' bram 2500 ] ])
                  [ pays (bram, 5000) ]
                  "his share goes to Bram"

              Expect.equal
                  (filled [ KeepPromise(reeve, false, [ to' aldous 2500; to' bram 2500 ]) ])
                  [ pays (bram, 5000) ]
                  "the shares are the whole sum"

              Expect.equal
                  (Payments.fill
                      { joined with
                          Party = aldous :: hall.Value.Party }
                      [ keep [] ])
                  [ pays (hall.Value.Party.Head, 5000) ]
                  "nobody named: the first who is not the promiser"

              let shares = [ to' bram 3000; to' mira 2000 ]
              let paid = [ pays (bram, 3000); pays (mira, 2000) ]
              let again = [ ChangeGold(bram, 3000); ChangeGold(mira, 2000) ]
              Expect.equal (filled (keep shares :: ChangeGold(aldous, -5000) :: again)) paid "his coin, in one"

              Expect.equal
                  (filled (keep shares :: ChangeGold(aldous, -3000) :: ChangeGold(aldous, -2000) :: again))
                  paid
                  "his coin, share by share"

              let toHimself = TransferItem(ItemId "reward-purse", Destination "reeve-aldous")
              Expect.equal (filled [ toHimself ]) [ toHimself ] "his purse in his own hands pays nobody"
          }

          test "a promised item is handed over, with no coin" {
              let world = hall.Value

              let salve =
                  world.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy(CharacterId "reeve-aldous"))

              let owed =
                  { world with
                      Promises =
                          world.Promises
                          |> List.map (fun promise ->
                              { promise with
                                  Cp = 0
                                  Item = Some salve.Id }) }

              let applied = apply owed [ KeepPromise(reeve, true, [ to' mira 2500; to' bram 2500 ]) ]
              Expect.isEmpty applied.Rejected "paid"
              Expect.isEmpty (Promises.opened applied.World) "closed"
              Expect.equal applied.World.Items[salve.Id].Holder (HeldBy mira) "Mira has it"
              Expect.equal (partyGold applied.World) (partyGold owed) "and no coin"
          }

          test "a promise already paid is refused" {
              let paid = (apply hall.Value [ KeepPromise(reeve, true, [ to' bram 5000 ]) ]).World
              Expect.hasLength (apply paid [ KeepPromise(reeve, true, [ to' bram 5000 ]) ]).Rejected 1 "paid once"
          }

          test "a reward just paid is not promised again until the party moves (#332)" {
              let promise cp = PromiseReward(aldous, cp, None, "killing the wolf")
              let world ops = (apply hall.Value ops).World
              let refused world op = (apply world [ op ]).Rejected.Length = 1

              // However it was paid: to one member, the same sum to two, in parts, or as the purse.
              let ways =
                  [ [ KeepPromise(reeve, true, [ to' bram 5000 ]) ]
                    [ KeepPromise(reeve, true, [ to' bram 2500; to' mira 2500 ]) ]
                    [ KeepPromise(reeve, false, [ to' bram 2000 ]); PayPromise(reeve, mira, 3000, []) ]
                    [ TransferItem(ItemId "reward-purse", Destination "bram") ] ]

              for way in ways do
                  let applied = apply hall.Value way
                  Expect.isEmpty applied.Rejected $"paying is no repeat: {way}"
                  Expect.isEmpty (Promises.opened applied.World) $"closed: {way}"
                  Expect.isTrue (refused applied.World (promise 5000)) $"the same 50 gp: {way}"

                  for other in [ 1000; 2000; 2500; 3000 ] do
                      Expect.isFalse (refused applied.World (promise other)) $"{other} is another reward: {way}"

                  Expect.isFalse
                      (refused applied.World (PromiseReward(maud, 5000, None, "the crypt")))
                      "somebody else's promise"

              Expect.hasLength (apply hall.Value (ways.Head @ [ promise 5000 ])).Rejected 1 "in the answer that pays it"

              let part = world [ KeepPromise(reeve, false, [ to' bram 2000 ]) ]
              let rest = apply part [ KeepPromise(reeve, true, [ to' bram 3000 ]) ]
              Expect.isEmpty rest.Rejected "the rest on a later page"
              Expect.isTrue (refused rest.World (promise 5000)) "the whole again"

              let moved = Evolve.evolve (world ways.Head) (PartyMoved(hall.Value.PartyLocation, hall.Value.Party))
              Expect.isFalse (refused moved (promise 5000)) "the same bounty for new work, once the party has been out"
          }

          test "an item just handed over as the reward is not promised again; a lapsed promise can be made again (#332)" {
              let world = hall.Value

              let salve =
                  world.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy(CharacterId "reeve-aldous"))

              let owed =
                  { world with
                      Promises =
                          world.Promises
                          |> List.map (fun promise ->
                              { promise with
                                  Cp = 0
                                  Item = Some salve.Id }) }

              let paid = (apply owed [ KeepPromise(reeve, true, [ to' bram 0 ]) ]).World
              let returned = Evolve.evolve paid (ItemTransferred(salve.Id, HeldBy aldous))
              let again = PromiseReward(aldous, 0, Some salve.Id, "the wolf")
              Expect.hasLength (apply returned [ again ]).Rejected 1 "given back, then promised again"
              let coin = PromiseReward(aldous, 5000, None, "the wolf's mate")
              Expect.isEmpty (apply paid [ coin ]).Rejected "coin is another reward"

              let lapsed =
                  Evolve.fold
                      ((apply world [ KeepPromise(reeve, false, [ to' bram 2000 ]) ]).World)
                      [ PromiseLapsed reeve ]

              Expect.isEmpty
                  (apply lapsed [ PromiseReward(aldous, 2000, None, "the wolf") ]).Rejected
                  "only a promise paid in full counts"
          }

          // Side quests do not pay yet. By their plan (docs/design/side-quests-in-play.md section 6) code makes the hand-in's
          // promise at the climax, as this event, and the page's answer pays it.
          test "a side quest's pay, promised by code, is paid once (#272)" {
              let job = PromiseId "sister-maud-1"

              let world =
                  Evolve.fold
                      hall.Value
                      [ PromiseMade
                            { Id = job
                              From = maud
                              Cp = 4000
                              Item = None
                              For = "clearing the crypt"
                              Made = hall.Value.Clock
                              Open = true } ]

              let keep = KeepPromise(job, true, [ to' bram 4000 ])
              let gained (applied: Decide.Applied) = partyGold applied.World - partyGold world
              let paid = apply world [ keep ]
              Expect.isEmpty paid.Rejected "paid"
              Expect.equal (gained paid) 4000 "40 gp"
              Expect.equal (Promises.opened paid.World |> List.map _.Id) [ reeve ] "closed; the reeve's stays owed"

              for again in [ keep; PayPromise(job, bram, 4000, []); ChangeGold(bram, 4000) ] do
                  Expect.equal (gained (apply world [ keep; again ])) 4000 $"once in one answer: {again}"

              for again in [ keep; PayPromise(job, bram, 4000, []) ] do
                  Expect.equal (gained (apply paid.World [ again ])) 4000 $"nor on a later page: {again}"
          } ]
