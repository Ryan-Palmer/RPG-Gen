/// The words-only question (#487, docs/design/word-as-deed.md): which acts it is asked about, and what its answers do.
module RPGGen.Engine.Tests.WordsOnlyTests

open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"

let private world =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "opening: %A")
    |> Evolve.fold Evolve.empty

let private check = Check("searching", SkillCheck Investigation, Medium, Normal, None)

let private act actor intent kind =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private search = act miraId "Mira goes through the bottles" check
let private guard = act bramId "Bram keeps watch for her" check
let private wish = "Mira tells Bram that she is dying to know what is in those bottles."

/// The question with this share of YES in each order, and how often it was put.
let private asked (shares: float option list) input actions =
    task {
        let mutable count = 0

        let put (_: string list -> string) (_: CancellationToken) =
            count <- count + 1

            shares
            |> List.map (fun share ->
                share |> Option.map (fun yes -> Map [ "YES", yes; "NO", 1.0 - yes ]), Shared.marker "wordscheck")
            |> Task.FromResult

        let! actions, _ = SideQuestions.askWordsOnly put world input actions CancellationToken.None
        return actions, count
    }

[<Tests>]
let tests =
    testList
        "words to a companion are not the deed (#487)"
        [ test "asked only of a member's act that is more than talk, where their part of the words names another member" {
              let asks input action = WordsOnly.asks world input action
              Expect.isTrue (asks wish search) "the wish"
              Expect.isTrue (asks "\"What is in those?\" Mira says to Bram." search) "a quote, then who says it"
              Expect.isTrue (asks "I tell Bram I'd love to look in those." search) "the first person"
              Expect.isTrue (asks wish { search with Kind = TakeRest LongRest }) "a rest"
              Expect.isFalse (asks wish { search with Kind = NoRoll "talking" }) "talk"
              Expect.isFalse (asks wish { search with Kind = Impossible "no" }) "a refusal"
              Expect.isFalse (asks "Mira searches the bottles." search) "nobody else named"
              Expect.isFalse (asks "Mira searches the bottles while Bram keeps watch." search) "each their own part"

              Expect.isFalse
                  (asks
                      wish
                      { search with
                          Actor = CharacterId "tam" })
                  "nobody of the party"
          }

          testTask "two clear answers make the deed the words it is, and the act made up beside it goes" {
              let! actions, count = asked [ Some 0.99; Some 0.95 ] wish [ search; guard ]
              Expect.equal count 1 "Mira's act alone is asked about"
              let only: PlannedAction = Expect.wantSome (List.tryExactlyOne actions) "one act"
              Expect.equal only.Actor miraId "Mira's"
              Expect.isTrue only.Kind.IsNoRoll "no roll"
              Expect.stringContains only.Intent wish "her words"
          }

          testTask "any doubt leaves the plan" {
              for shares in [ [ Some 0.99; Some 0.6 ]; [ Some 0.2 ]; [ None ]; [ Some 0.99; None ] ] do
                  let! actions, _ = asked shares wish [ search; guard ]
                  Expect.equal actions [ search; guard ] $"%A{shares}"
          }

          testTask "another hero's own act stays" {
              let input = wish + " Bram climbs the ledge."
              let! actions, _ = asked [ Some 0.99; Some 0.99 ] input [ search; guard ]
              Expect.contains actions guard "Bram has a part of his own"
          } ]
