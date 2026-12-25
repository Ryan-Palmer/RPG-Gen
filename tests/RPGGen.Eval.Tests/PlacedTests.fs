/// #455, #450, a thing the player picks up or puts down (docs/design/picked-up-put-down.md): what is asked about, and what an
/// answer does to the state. What the question answers is the placed sets' to measure (Eval PlacedCommand).
module RPGGen.Eval.Tests.PlacedTests

open System.Net
open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private bram = CharacterId "bram"
let private mira = CharacterId "mira"
let private shield = ItemId "bram-shield"

let private hall, _, ledger =
    PlacedSet.scene "ex-hall" (PlacedSet.Added("Salt Ledger", "A damp ledger.", "here"))

let private act who intent kind =
    { Actor = who
      Intent = intent
      Kind = kind }

let private does intent = [ act bram intent (NoRoll "simple") ]

let private asked actions input ops = Placed.asked hall actions input ops |> List.map _.Id

let private context () : Decide.Context =
    { Rng = Rng.fixedRolls [ 4 ]
      AttackedThisPage = Set.empty
      Denials = Some(Denials.ofPage hall [])
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

let private answer beat ops : Resolution =
    { Ops = ops
      Reply = None
      Time = Moments 5
      Illustration = { Shot = "shot"; Mood = "mood" }
      Summary = "They go on."
      Beat = beat }

/// The page as `Resolve` applies it.
let private page (world: World) input (raw: Resolution) =
    let mechanics: Mechanics.Outcome =
        { World = world
          Rolls = []
          Events = []
          Attacked = Set.empty
          Rested = false
          Played = [ act bram input (NoRoll "simple"), [] ] }

    Resolve.attempt (context ()) world mechanics [] input raw

let private ac (world: World) = world.Characters[bram].ArmorClass

/// Answers each question with the letter of the option that starts with `words`, whatever the order.
type private Picks(words: string) =
    inherit HttpMessageHandler()

    override _.SendAsync(request, _) =
        task {
            let! sent =
                request.Content
                |> Option.ofObj
                |> Option.map _.ReadAsStringAsync()
                |> Option.defaultValue (Tasks.Task.FromResult "")

            let at = sent.IndexOf(": " + words)
            let letter = if at > 0 then sent.Substring(at - 1, 1) else "Z"

            let reply =
                """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                    .Replace("WORD", letter)

            return new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(reply))
        }

let private settle (words: string) input raw =
    task {
        use http = new HttpClient(new Picks(words))

        return! PlacedStep.settle (Shared.create http Llm.defaults) hall (does input) input raw CancellationToken.None
    }

let private odds letter = Some(Map [ letter, 0.97 ])

[<Tests>]
let tests =
    testList
        "a thing picked up or put down (#455, #450)"
        [ test "asked about: a thing lying here that the line names, and a hero's beside a word of letting go" {
              let look = "Mira picks up the ledger to read it."
              Expect.equal (asked (does "examines the ledger") look []) [ ledger.Id ] "lying here"
              Expect.isEmpty (asked (does "looks round") "Mira looks round." []) "not named"
              Expect.equal (asked (does "drops his shield") "I let it fall." []) [ shield ] "the act names it"
              Expect.isEmpty (asked (does "raises his shield") "I raise my shield." []) "no word of letting go"

              Expect.isEmpty
                  (asked (does "drops the lantern; raises his shield") "I raise my shield." []
                   |> List.filter ((=) shield))
                  "another part of the sentence"
          }

          test "not asked about: what the answer moves, ends or makes anew, and an act the page refused" {
              let drop = "I drop my shield."
              let ops op = asked (does "drops his shield") drop [ op ]
              Expect.isEmpty (ops (TransferItem(shield, Destination "here"))) "moved"
              Expect.isEmpty (ops (DestroyItem(shield, "burnt"))) "ended"

              let spec: NewItem =
                  { Name = "Dented Shield"
                    Description = ""
                    Category = ItemCategory.Gear
                    SrdKey = None
                    Worth = None
                    Destination = Destination "here"
                    Quantity = 1 }

              Expect.equal (ops (CreateItem spec)) [ shield ] "a copy made settles nothing"
              Expect.equal (ops (AddLore "It rains.")) [ shield ] "another op"

              Expect.isEmpty
                  (asked [ act mira "takes the ledger" (Impossible "it is the reeve's") ] "Mira takes the ledger." [])
                  "refused"
          }

          test "a move needs the same answer, clear, in both orders" {
              let listed = Placed.spots hall
              Expect.equal listed [ Placed.With mira; Placed.With bram; Placed.Lies; Placed.Unsaid ] "the answers"
              let moved first second = Placed.moved ledger [ listed, first; List.rev listed, second ]
              Expect.equal (moved (odds "A") (odds "D")) (Some(Placed.With mira)) "Mira in both"
              Expect.isNone (moved (odds "A") (odds "A")) "the same letter is another answer"
              Expect.isNone (moved (odds "C") (odds "B")) "it lies there already"
              Expect.isNone (moved (odds "D") (odds "A")) "not told"
              Expect.isNone (moved (odds "A") None) "missing odds"

              Expect.isNone (moved (Some(Map [ "A", 0.85; "C", 0.15 ])) (odds "D")) "one order unsure"

              Expect.isNone (Placed.moved ledger []) "not asked"
          }

          testTask "a shield put down is off the arm, and taken up again it is worn" {
              let drop = "I drop my shield to free my hand."

              let! (dropped: Resolution), (change: PlacedStep.Change option), (calls: Llm.CallRecord list) =
                  settle "no hero has it" drop (answer "The shield clatters down." [])

              let place = Destination(Id.location hall.PartyLocation)
              Expect.equal (change |> Option.map _.Added) (Some [ TransferItem(shield, place) ]) "left where they stood"

              Expect.equal
                  (calls |> List.countBy _.Agent)
                  [ "placedcheck", 2; "placedasked", 1; "placedset", 1 ]
                  "counted in the page timings"

              let after = page hall drop dropped
              Expect.isEmpty after.Rejected "the rules let it go"
              Expect.isEmpty after.Untold "the player said so"
              Expect.equal (ac after.World) (ac hall - 2) "no longer counts"
              Expect.isFalse (after.World.Characters[bram].Equipped.Contains shield) "off the arm"

              let thing = after.World.Items[shield]
              let back = "I snatch my shield up again."
              Expect.equal (Placed.asked after.World (does back) back [] |> List.map _.Id) [ shield ] "asked again"

              let again =
                  page after.World back (answer "He has it up." (Placed.ops after.World thing (Placed.With bram)))

              Expect.isEmpty again.Rejected "taken up"
              Expect.equal (ac again.World) (ac hall) "it counts again"
          }

          testTask "the copy the answer made of a thing left behind goes, with what it notes of it" {
              let copy: NewItem =
                  { Name = "Bram's Shield"
                    Description = "Left against the wall."
                    Category = ItemCategory.Armor
                    SrdKey = Some "shield"
                    Worth = None
                    Destination = Destination "here"
                    Quantity = 1 }

              let other = CreateItem { copy with Name = "Oak Bench" }
              let noted = SetTag(Item(ItemId "bram-s-shield"), "wet")
              let raw = answer "It leans there." [ CreateItem copy; noted; other ]
              let leave = "I leave my shield against the wall."
              let! (left: Resolution), (change: PlacedStep.Change option), _ = settle "no hero has it" leave raw
              let place = Destination(Id.location hall.PartyLocation)
              Expect.equal left.Ops [ TransferItem(shield, place); other ] "one shield"
              Expect.equal (change |> Option.map _.Before) (Some raw) "kept for the rules' no"

              let! (kept: Resolution), (_: PlacedStep.Change option), _ = settle "with Bram" leave raw
              Expect.equal kept.Ops raw.Ops "he has his: the other shield is another"
          }

          testTask "the first answer settles it when it moves nothing" {
              for words in [ "with Bram"; "somebody else"; "no such answer" ] do
                  let! (same: Resolution), (change: PlacedStep.Change option), (calls: Llm.CallRecord list) =
                      settle words "I drop my shield, then grab it back." (answer "He has it." [])

                  Expect.isEmpty same.Ops $"{words}: nothing moves"
                  Expect.isNone change "no change"
                  Expect.hasLength (calls |> List.filter (fun call -> call.Agent = "placedcheck")) 1 "one call"
          }

          test "a thing left where the party stood stays there when the same answer takes them on" {
              let road = hall.Locations[hall.PartyLocation].Exits |> List.map _.To |> List.tryHead

              match road with
              | None -> skiptest "the hall has no way out"
              | Some road ->
                  let ops = Placed.ops hall hall.Items[shield] Placed.Lies @ [ MoveParty road ]

                  let after = page hall "I leave my shield here and we go." (answer "They go." ops)
                  Expect.equal after.World.PartyLocation road "gone on"
                  Expect.equal after.World.Items[shield].Holder (InLocation hall.PartyLocation) "left behind"
          }

          test "the question says where the thing was, and names each hero" {
              let asks thing = PlacedPrompts.question hall "words" "beat" thing (Placed.spots hall)
              Expect.stringContains (asks ledger) "it lies in the place" "on the ground"
              Expect.stringContains (asks hall.Items[shield]) "Before this page, Bram has it" "his"
              Expect.stringContains (asks ledger) "A: with Mira" "Mira first"
          } ]
