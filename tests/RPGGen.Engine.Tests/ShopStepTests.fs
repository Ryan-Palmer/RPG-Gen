/// What the people of a page sell, asked in the plot step (#328), and the deals the next page is told of.
module RPGGen.Engine.Tests.ShopStepTests

open System.Collections.Concurrent
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private opening = NotebookPromptTests.blank 0

let private npc name concept =
    { Name = name
      Pronouns = Some Pronouns.They
      Concept = concept
      Visual = ""
      Description = ""
      StatBlock = None
      Attitude = Indifferent
      Place = Place "here"
      Carrying = [] }
    : NewCharacter

let private smith = CharacterId "ada-forge"
let private guard = CharacterId "col-ward"

/// Page 0 with an armourer and a guard.
let private pages =
    let start = Expect.wantOk (Setup.opening Samples.compass) "the opening"
    let world = Evolve.fold Evolve.empty start
    let first = Decide.newNpc world (npc "Ada Forge" "an armourer") world.PartyLocation smith
    let after = Evolve.fold world first
    let second = Decide.newNpc after (npc "Col Ward" "a guard") after.PartyLocation guard

    [ { opening with
          Events = start @ first @ second } ]

let private step ask pages = (ShopStep.step ask pages CancellationToken.None).GetAwaiter().GetResult()

/// Says SMITH of the armourer and NOTHING of anybody else, and keeps what it was asked.
let private model (asked: ConcurrentQueue<string>) : ShopStep.Ask =
    fun _ question _ _ ->
        asked.Enqueue question
        let word = if question.Contains "an armourer" then "SMITH" else "NOTHING"
        Task.FromResult(Some(Map [ word, 1.0 ]))

let private about (who: CharacterId) (events: Event list) =
    events
    |> List.exists (fun event ->
        match event with
        | ShopSet(trader, _) -> trader = who
        | SellsNothing person -> person = who
        | _ -> false)

[<Tests>]
let tests =
    testList
        "shop step (#328)"
        [ test "each new person is asked about once, and the answer is kept" {
              let asked = ConcurrentQueue()
              let events = step (model asked) pages
              Expect.isTrue (events |> List.exists (fun event -> event.IsShopSet && about smith [ event ])) "a shop"
              Expect.contains events (SellsNothing guard) "none"

              let known = [ { pages.Head with Arced = Some events } ]

              Expect.isTrue ((Evolve.ofPages known).Shops.ContainsKey smith) "kept"
              Expect.isEmpty (step (model asked) known) "nobody is asked about again"
          }

          test "without an answer nothing is kept, so they are asked about after the next page" {
              Expect.isEmpty (step (fun _ _ _ _ -> Task.FromResult None) pages) "no odds"
          }

          test "a deal is told to every writer of the next page, and to no page after it" {
              let world = Evolve.ofPages pages

              let entry line takesBack : CounterEntry =
                  { Trader = smith
                    Line = line
                    Told = None
                    Roll = None
                    TakesBack = takesBack
                    Events = [] }

              let slices (pages: Page list) =
                  [ Slice.stateSlice world pages; Slice.playersSlice (PlayersView.seen pages "" world) pages ]

              let dealt entries =
                  [ { pages.Head with
                        Counter = Some entries } ]

              let bought = entry (Some "You paid 2 gold, and Bram came away with a dagger.") false

              for slice in slices (dealt [ bought ]) do
                  Expect.stringContains slice "SINCE THE LAST PAGE" "said"

                  Expect.stringContains
                      slice
                      "- With Ada Forge: The party paid 2 gold, and Bram came away with a dagger."
                      "the ledger's line"

              // What names who paid goes before the ledger's line, which a story saved before it still tells (#471).
              let named =
                  { bought with
                      Told = Some "You paid Ada Forge 2 gold." }

              for slice in slices (dealt [ named ]) do
                  Expect.stringContains slice "- With Ada Forge: The party paid Ada Forge 2 gold." "who paid"
                  Expect.isFalse (slice.Contains "came away") "not both"

              let plain = slices pages
              Expect.equal (slices (dealt [])) plain "no deal: the same to the byte"
              Expect.equal (slices (dealt [ entry None false ])) plain "a refused offer is not told"
              Expect.equal (slices (dealt [ bought; entry None true ])) plain "nor one taken back"

              for slice in slices (dealt [ bought ] @ [ NotebookPromptTests.blank 1 ]) do
                  Expect.isFalse (slice.Contains "SINCE THE LAST PAGE") "only once"
          } ]
