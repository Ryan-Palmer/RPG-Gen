/// #261, gifts with nothing behind them (docs/design/honest-gains.md): what the player's words told is not given, and what was
/// to be paid for and was not is not handed over.
module RPGGen.Core.Tests.GiftsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private tam = CharacterId "old-tam"
let private lamp = ItemId "lamp"

let private made name category value destination =
    CreateItem
        { Name = name
          Description = name
          Category = category
          SrdKey = None
          Worth = value
          Destination = Destination destination
          Quantity = 1 }

let private gear name destination = made name ItemCategory.Gear None destination

/// The fixture world with a lamp in Old Tam's hands and a comb in Mira's.
let private beach = fst (apply world [ gear "Lamp" "old-tam"; gear "Comb" "mira" ])

/// The ops as an exploration page's answer: the rejected ones, each with its reason.
let private refusedOn (before: World) (edit: Denials.Denials -> Denials.Denials) (ops: Op list) =
    let context =
        { ctx [ 4 ] with
            Denials = Some(edit (Denials.ofPage before [])) }

    (Decide.applyInOrder context before ops).Rejected
    |> List.map (fun rejection -> rejection.Op, rejection.Errors |> List.last)

let private told (denials: Denials.Denials) = { denials with Told = Some tam }
let private refused edit ops = refusedOn beach edit ops |> List.map fst

let private hand = TransferItem(lamp, Destination "mira")

/// A page on which Bram rolled this check against somebody (None: against nobody), and won or lost it.
let private rolling (check: CheckKind) (against: CharacterId option) success =
    let roll =
        { Faces = [ 10 ]
          Kept = 10
          Modifier = 0
          Total = 10
          Advantage = Normal }

    let bram = CharacterId "bram"

    [ { Actor = bram
        Intent = "tries it"
        Kind = Check("it may fail", check, Easy, Normal, against |> Option.map (Id.character >> ObstacleId)) },
      [ Checked(bram, check, 10, roll, success) ] ]

/// The denials of that page, in place of a quiet one's.
let private after check against success (denials: Denials.Denials) =
    { Denials.ofPage beach (rolling check against success) with
        Told = denials.Told
        Answer = denials.Answer }

let private promise = PromiseReward(tam, 5, None, "a job")

[<Tests>]
let tests =
    testList
        "gifts with nothing behind them (#261)"
        [ test "a quest's reward that the first answer charged by mistake is paid by the repair, once (quest-12)" {
              let bram = CharacterId "bram"
              let quest = QuestId "the-letter"

              let started =
                  Evolve.evolve
                      beach
                      (QuestStarted
                          { Id = quest
                            Title = "The Letter"
                            Goal = "Bring the letter to Old Tam"
                            Notes = []
                            Status = Active })

              let ends = CompleteQuest(quest, "Tam has it")

              let share worth who = made "Share" ItemCategory.Treasure (Some worth) (Id.character who)

              let applied short ops =
                  Decide.applyInOrder
                      { ctx [ 4 ] with
                          Denials =
                              Some
                                  { Denials.ofPage started [] with
                                      Short = short } }
                      started
                      ops

              let wrongWay =
                  applied [] [ ends; ChangeGold(mira, -30); ChangeGold(bram, -30); share 30 mira; share 30 bram ]

              let short = Gifts.short started wrongWay.Rejected
              Expect.equal short [ mira; bram ] "each hero pays 30 that they do not have"

              let isTooDear (applied: Decide.Applied) = applied.Rejected |> List.exists (_.Errors >> Gifts.isTooDear)

              let gains (applied: Decide.Applied) =
                  [ mira; bram ]
                  |> List.map (fun who -> applied.World.Characters[who].Purse - started.Characters[who].Purse)

              for coin, purses, expected in
                  [ [ mira, 30; bram, 30 ], [ share 30 mira; share 30 bram ], [ 30; 30 ]
                    [ mira, 30; bram, 30 ], [ share 60 mira ], [ 30; 30 ]
                    [ mira, 60 ], [ share 30 mira; share 30 bram ], [ 60; 0 ] ] do
                  let paid = applied short ([ ends ] @ List.map ChangeGold coin @ purses)
                  Expect.equal (gains paid) expected "the coin is the pay"
                  Expect.equal (paid.Rejected |> List.map _.Op) purses "and only once"
                  Expect.isFalse (isTooDear paid) "nobody bought anything"

              let inPurses = applied short [ ends; share 30 mira; share 30 bram ]
              Expect.isEmpty inPurses.Rejected "a reward in purses alone is a reward"
              Expect.equal inPurses.World.Items.Count (started.Items.Count + 2) "and each has theirs"

              for ops, why in
                  [ [ ChangeGold(mira, 30); share 30 mira ], "no quest ends: it may be a gem that she wanted to buy"
                    [ ends; ChangeGold(mira, 5); gear "Kit" "mira" ], "goods are no reward"
                    [ ends; ChangeGold(mira, -90); share 30 mira ], "she pays more than she has" ] do
                  Expect.isTrue (isTooDear (applied short ops)) why
          }

          test "goods that a hero cannot pay for are not made for them (#597)" {
              let kit = gear "Tam's Bundle" "mira"
              let purse = beach.Characters[mira].Purse
              let dear = ChangeGold(mira, -(purse + 15))
              Expect.equal (refused id [ dear; kit ]) [ dear; kit ] "too dear, and so no goods"
              Expect.isEmpty (refused id [ ChangeGold(mira, -purse); kit ]) "paid with all she has"
              Expect.equal (refused id [ dear; gear "Shell" "bram" ]) [ dear ] "what another hero gets"
              Expect.equal (refused id [ dear; gear "Shell" "here" ]) [ dear ] "a thing that lies here"
              Expect.isEmpty (refused id [ kit ]) "no coin is spoken of"

              // The repair of such an answer.
              let first =
                  Decide.applyInOrder
                      { ctx [ 4 ] with
                          Denials = Some(Denials.ofPage beach []) }
                      beach

              let short ops = Gifts.short beach (first ops).Rejected
              Expect.equal (short [ dear; kit ]) [ mira ] "she cannot pay"
              Expect.isEmpty (short [ dear ]) "nothing was made for it"

              let repaired denials =
                  { denials with
                      Denials.Denials.Short = [ mira ] }

              Expect.equal (refused repaired [ kit ]) [ kit ] "only the coin is left out"
              Expect.equal (refused repaired [ hand ]) [ hand ] "nor a thing of the seller's"

              Expect.isEmpty
                  (refused repaired [ kit; ChangeGold(mira, -purse); ChangeGold(tam, purse) ])
                  "a lower price"

              Expect.isEmpty (refused repaired [ kit; ChangeGold(CharacterId "bram", -1) ]) "another hero pays"
              Expect.isEmpty (refused repaired [ gear "Shell" "bram" ]) "what another hero gets"

              // The goods are left out, and what she has goes all the same (#586).
              let rest = ChangeGold(mira, -purse)
              Expect.equal (refused repaired [ rest ]) [ rest ] "her last coin buys nothing"
              let note = AddLore "Tam sells kits."
              Expect.isEmpty (refused repaired [ rest; note ]) "the news may be what she bought"
              Expect.isEmpty (refused repaired [ ChangeGold(mira, -1) ]) "an ale that she can pay"
              Expect.isEmpty (refused id [ rest ]) "a payment where no goods were refused"

              let why =
                  (Decide.applyInOrder
                      { ctx [ 4 ] with
                          Denials = Some(repaired (Denials.ofPage beach [])) }
                      beach
                      [ rest ])
                      .Rejected

              Expect.isTrue
                  (why |> List.forall (_.Errors >> Gifts.isTooDear))
                  "the page is told that she has too little"

              Expect.isEmpty (refused repaired [ ChangeGold(CharacterId "bram", -1) ]) "another hero's coin"

              for ops in
                  [ [ rest; ChangeGold(tam, purse) ]
                    [ ChangeGold(tam, purse); rest ]
                    [ rest; ChangeGold(tam, purse + 1) ] ] do
                  Expect.isTrue
                      (refused repaired ops |> List.filter _.IsChangeGold |> List.length = 2)
                      "nor when the seller is written with it (gold-15): both sides go"

              Expect.isEmpty (refused repaired [ rest; ChangeGold(CharacterId "bram", purse) ]) "another hero has it"
              Expect.isEmpty (refused id [ rest; ChangeGold(tam, purse) ]) "a gift where no goods were refused"
              Expect.isEmpty (refused repaired [ ChangeGold(mira, -1); ChangeGold(tam, 1) ]) "an ale, both sides"
              Expect.isEmpty (refused repaired [ rest; gear "Shell" "mira" ]) "a smaller thing for a smaller price"
              Expect.isEmpty (refused repaired [ rest; promise ]) "a promise may be what it buys"

              Expect.equal
                  (refused id [ dear; kit; ChangeGold(mira, 20) ] |> List.filter _.IsCreateItem)
                  []
                  "the coin comes later in the answer"
          }

          test "a gift or a promise the player's words told is refused, with why" {
              for op in [ hand; promise; TransferItem(lamp, Destination "here") ] do
                  let rejected, why = refusedOn beach told [ op ] |> List.exactlyOne
                  Expect.equal rejected op "refused"
                  Expect.stringStarts why "only the player's words say that Old Tam gives" "why"
                  Expect.isTrue (Denials.isDenial why) "a rule saying no to a gain"
                  Expect.isEmpty (refused id [ op ]) "nobody told it: the DM's to give"
          }

          test "a new thing of its name made in its place is refused; anything else made is not" {
              let copy = gear "Lamp" "mira"
              Expect.equal (refused told [ copy ]) [ copy ] "a second lamp"
              let withThe = gear "The Lamp" "mira"
              Expect.equal (refused told [ withThe ]) [ withThe ] "with an article"
              Expect.isEmpty (refused told [ gear "Shell" "mira"; ChangeGold(mira, 1) ]) "other finds"
          }

          test "only that person's: somebody else's gift stands" {
              let boat = fst (apply beach [ gear "Oar" "wolf" ])
              Expect.isEmpty (refusedOn boat told [ TransferItem(ItemId "oar", Destination "mira") ]) "not Tam's"
          }

          test "a thing put down first is still theirs" {
              let up = [ TransferItem(lamp, Destination "wolf"); hand ]
              Expect.equal (refused told up) [ hand ] "through other hands"
          }

          test "something behind it: a payment, goods handed over, a finished quest" {
              Expect.isEmpty (refused told [ ChangeGold(mira, -1); hand ]) "paid for"
              Expect.isEmpty (refused told [ hand; TransferItem(ItemId "comb", Destination "old-tam") ]) "traded"

              let quest =
                  { Id = QuestId "the-nets"
                    Title = "The Nets"
                    Goal = "carry them"
                    Status = Active
                    Notes = [] }

              let questing = Evolve.evolve beach (QuestStarted quest)
              Expect.isEmpty (refusedOn questing told [ CompleteQuest(quest.Id, "home"); hand ]) "his thanks"
          }

          test "only a roll won against the giver makes a told gift theirs" {
              let persuade = SkillCheck Persuasion

              for op in [ hand; promise ] do
                  Expect.isEmpty (refused (told >> after persuade (Some tam) true) [ op ]) "won from him"

                  Expect.equal
                      (refused (told >> after persuade (Some(CharacterId "wolf")) true) [ op ])
                      [ op ]
                      "another"

                  Expect.equal
                      (refused (told >> after (SkillCheck Insight) (Some tam) true) [ op ])
                      [ op ]
                      "to read him is to win nothing of him (#582)"

                  Expect.equal (refused (told >> after (SkillCheck Perception) None true) [ op ]) [ op ] "a look round"
          }

          test "a failed theft or plea takes nothing of that person's" {
              let theft = SkillCheck SleightOfHand
              let failed = after theft (Some tam) false
              let rejected, why = refusedOn beach failed [ hand ] |> List.exactlyOne
              Expect.equal rejected hand "the lamp stays"
              Expect.stringStarts why "a party roll against Old Tam failed" "why"
              Expect.isTrue (Denials.isDenial why) "a rule saying no to a gain"
              Expect.equal (refused (after (SkillCheck Persuasion) (Some tam) false) [ hand ]) [ hand ] "a plea"
              let copy = gear "Lamp" "mira"
              Expect.equal (refused failed [ copy ]) [ copy ] "nor a second lamp"

              Expect.isEmpty (refused (after theft (Some tam) true) [ hand ]) "a theft that succeeds"
              Expect.isEmpty (refused (after theft (Some(CharacterId "wolf")) false) [ hand ]) "somebody else's roll"
              Expect.isEmpty (refused (after (SkillCheck Insight) (Some tam) false) [ hand ]) "he was only misread"
              Expect.isEmpty (refused failed [ ChangeGold(mira, -1); hand ]) "caught, then paid for"
              Expect.isEmpty (refused failed [ promise ]) "a promise is his to make"
              Expect.isEmpty (refused failed [ TransferItem(lamp, Destination "here") ]) "he may put it down"

              let dead =
                  { beach with
                      Characters =
                          beach.Characters.Add(
                              tam,
                              { beach.Characters[tam] with
                                  Life = Dead }
                          ) }

              Expect.isEmpty
                  (refusedOn dead (fun _ -> Denials.ofPage dead (rolling theft (Some tam) false)) [ hand; copy ])
                  "nor do the dead keep it"

              let yes: Asked.Answer =
                  { Ask =
                      { Person = tam
                        Favour = Asked.Favour.Thing lamp
                        Open = true
                        Named = true }
                    Yes = true }

              Expect.isEmpty (refused (fun denials -> failed { denials with Answer = Some yes }) [ hand ]) "he agreed"
              let owing = fst (apply beach [ PromiseReward(tam, 0, Some lamp, "a job") ])
              Expect.isEmpty (refusedOn owing failed [ hand ]) "he owed it"
          }

          test "only the thing or the sum owed is a debt" {
              let world = fst (apply beach [ made "Cup" ItemCategory.Treasure (Some 4) "old-tam" ])
              let cup = TransferItem(ItemId "cup", Destination "mira")
              let owing gold item = fst (apply world [ PromiseReward(tam, gold, item, "a job") ])
              let refused world op = refusedOn world told [ op ] |> List.map fst
              Expect.equal (refused (owing 1 None) hand) [ hand ] "a gold piece owed frees no lamp"
              Expect.equal (refused (owing 1 None) cup) [ cup ] "nor a cup worth four"
              Expect.isEmpty (refused (owing 5 None) cup) "a cup within the sum owed"
              Expect.isEmpty (refused (owing 0 (Some lamp)) hand) "the lamp he promised"
              Expect.equal (refused (owing 0 (Some lamp)) cup) [ cup ] "and only that"
          }

          test "a payment that was rejected buys nothing for the payer, whoever told or asked" {
              let much = ChangeGold(mira, -100000)
              Expect.equal (refused id [ much; hand ]) [ much; hand ] "neither stands"
              Expect.equal (refused id [ hand; much ]) [ hand; much ] "in either order"
              Expect.equal (refused id [ much; hand; ChangeGold(mira, -1) ]) [ much ] "another payment stands: bought"
              Expect.equal (refused id [ much; promise ]) [ much ] "a promise was not for sale"
              let another = TransferItem(lamp, Destination "bram")
              Expect.equal (refused id [ much; another ]) [ much ] "a gift to somebody else stands"
              let owing = fst (apply beach [ PromiseReward(tam, 0, Some lamp, "a job") ])
              Expect.equal (refusedOn owing id [ much; hand ] |> List.map fst) [ much ] "his debt, written backwards"
          }

          test "nothing is paid for a thing that was refused (#465)" {
              let no: Asked.Answer =
                  { Ask =
                      { Person = tam
                        Favour = Asked.Favour.Thing lamp
                        Open = true
                        Named = true }
                    Yes = false }

              let refused = refused (fun denials -> { denials with Answer = Some no })
              let pay, paid = ChangeGold(mira, -1), ChangeGold(tam, 1)

              for ops in [ [ pay; hand ]; [ pay; paid; hand ]; [ hand; paid; pay ] ] do
                  Expect.equal (refused ops) ops "neither the thing nor the coin"

              let made = gear "Lamp" "mira"
              Expect.equal (refused [ pay; made ]) [ pay; made ] "nor for one made in its place"
              Expect.equal (refused [ pay; hand; gear "Rope" "mira" ]) [ hand ] "she bought a rope"
              Expect.equal (refused [ pay; ChangeGold(CharacterId "bram", 1); hand ]) [ hand ] "a share"
              Expect.equal (refused [ pay; paid ]) [] "a gift of coin alone"
              Expect.equal (refused [ pay; paid; MoveParty(LocationId "ledge-cave"); hand ]) [ hand ] "her passage"
              Expect.equal (refused [ pay; PromiseReward(tam, 2, None, "a job"); hand ]) [ hand ] "his word"
          }

          test "what a person told of is asked of them again: a no still holds its own refusal" {
              let no: Asked.Answer =
                  { Ask =
                      { Person = tam
                        Favour = Asked.Favour.Thing lamp
                        Open = false
                        Named = true }
                    Yes = false }

              let why =
                  refusedOn beach (fun denials -> { told denials with Answer = Some no }) [ hand ]
                  |> List.exactlyOne
                  |> snd

              Expect.stringContains why "said no" "the person's own words come first"
          } ]
