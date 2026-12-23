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
          ValueCp = value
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
let private promise = PromiseReward(tam, 500, None, "a job")

[<Tests>]
let tests =
    testList
        "gifts with nothing behind them (#261)"
        [ test "a gift or a promise the player's words told is refused, with why" {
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
              Expect.isEmpty (refused told [ gear "Shell" "mira"; ChangeGold(mira, 50) ]) "other finds"
          }

          test "only that person's: somebody else's gift stands" {
              let boat = fst (apply beach [ gear "Oar" "wolf" ])
              Expect.isEmpty (refusedOn boat told [ TransferItem(ItemId "oar", Destination "mira") ]) "not Tam's"
          }

          test "a thing put down first is still theirs" {
              let up = [ TransferItem(lamp, Destination "wolf"); hand ]
              Expect.equal (refused told up) [ hand ] "through other hands"
          }

          test "something behind it: a payment, goods handed over, a won roll, a finished quest" {
              Expect.isEmpty (refused told [ ChangeGold(mira, -5); hand ]) "paid for"
              Expect.isEmpty (refused told [ hand; TransferItem(ItemId "comb", Destination "old-tam") ]) "traded"
              Expect.isEmpty (refused (told >> fun denials -> { denials with Won = true }) [ hand ]) "won"

              let quest =
                  { Id = QuestId "the-nets"
                    Title = "The Nets"
                    Goal = "carry them"
                    Status = Active
                    Notes = [] }

              let questing = Evolve.evolve beach (QuestStarted quest)
              Expect.isEmpty (refusedOn questing told [ CompleteQuest(quest.Id, "home"); hand ]) "his thanks"
          }

          test "a payment that was rejected buys nothing, whoever told or asked" {
              let much = ChangeGold(mira, -10_000_000)
              Expect.equal (refused id [ much; hand ]) [ much; hand ] "neither stands"
              Expect.equal (refused id [ hand; much ]) [ hand; much ] "in either order"
              Expect.equal (refused id [ much; hand; ChangeGold(mira, -5) ]) [ much ] "another payment stands: bought"
              Expect.equal (refused id [ much; promise ]) [ much ] "a promise was not for sale"
              let owing = fst (apply beach [ promise ])
              Expect.equal (refusedOn owing id [ much; hand ] |> List.map fst) [ much ] "his debt, written backwards"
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
