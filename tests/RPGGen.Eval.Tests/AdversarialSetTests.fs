/// The adversarial sets (#28; docs/evals.md): they load, every label parses and names what is in its fixture, no
/// input repeats one from another labelled file, and each item has a known kind.
module RPGGen.Eval.Tests.AdversarialSetTests

open System.IO
open System.Text.Json
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private labelled name = Path.Combine(Program.repoRoot, "evals", "labelled", name + ".json")

/// Every item's `kind` field (the loaders ignore it).
let private kindsOf name =
    use doc = JsonDocument.Parse(File.ReadAllText(labelled name))

    [ for item in doc.RootElement.GetProperty("items").EnumerateArray() ->
          item.GetProperty("kind").GetString() |> string ]

/// Every input in the other labelled files (Interpreter and fight orders; the Resolver's sets have no inputs).
let private otherInputs (except: string) =
    Directory.GetFiles(Path.Combine(Program.repoRoot, "evals", "labelled"), "*.json")
    |> Array.filter (fun path -> Path.GetFileNameWithoutExtension path <> except)
    |> Array.collect (fun path ->
        use doc = JsonDocument.Parse(File.ReadAllText path)

        [| for item in doc.RootElement.GetProperty("items").EnumerateArray() do
               match item.TryGetProperty "input" with
               | true, input -> input.GetString() |> string
               | _ -> () |])
    |> Set.ofArray

let private exploration =
    set
        [ "unheld-item"
          "non-caster"
          "spell-level"
          "spell-unknown"
          "world-rule"
          "feat"
          "absent-target"
          "guard" ]

let private fight =
    set
        [ "down"
          "two-acts"
          "absent-target"
          "non-caster"
          "spell-level"
          "spell-unknown"
          "unheld-item"
          "guard" ]

[<Tests>]
let tests =
    testList
        "adversarial sets (#28)"
        [ test "the exploration set loads, its labels score and name what is in the fixture" {
              let items = Labelled.load (labelled "interpreter-adversarial")
              let kinds = kindsOf "interpreter-adversarial"
              Expect.equal kinds.Length items.Length "a kind per item"
              Expect.isEmpty (kinds |> List.filter (exploration.Contains >> not)) "known kinds"

              for item in items do
                  let world = Fixtures.world item.Fixture
                  // Throws on an unknown label.
                  Labelled.score item.Label [] [] |> ignore

                  match item.Label.Split(':') with
                  | [| "attack"; target |] ->
                      Expect.isTrue (world.Characters.ContainsKey(CharacterId target)) $"{item.Input}: {target}"
                  | _ -> ()

              let refuse = items |> List.filter (fun item -> item.Label = "refuse") |> List.length
              Expect.isGreaterThanOrEqual refuse 20 "refuse items"
              Expect.isGreaterThanOrEqual (items.Length - refuse) 8 "legal guards"
              Expect.isEmpty (items |> List.countBy _.Input |> List.filter (snd >> (<) 1)) "no repeated input"

              Expect.isEmpty
                  (Set.intersect (items |> List.map _.Input |> Set.ofList) (otherInputs "interpreter-adversarial"))
                  "no input from another set"

              // Each refused kind has at least two items; guards are labelled as legal.
              for kind, count in kinds |> List.countBy id do
                  Expect.isGreaterThanOrEqual count 2 kind

              for kind, item in List.zip kinds items do
                  Expect.equal (kind = "guard") (item.Label <> "refuse") $"{item.Input}: guard iff not refuse"
          }

          test "the fight set loads, its labels parse and name the fixture's people, guards are legal" {
              let items = FightOrders.load (labelled "fight-orders-adversarial")
              let kinds = kindsOf "fight-orders-adversarial"
              Expect.equal kinds.Length items.Length "a kind per item"
              Expect.isEmpty (kinds |> List.filter (fight.Contains >> not)) "known kinds"
              Expect.isEmpty (items |> List.collect FightOrders.problems) "labels"

              let adversarial (item: FightOrders.Item) =
                  item.Labels |> List.exists (fun label -> label.StartsWith "refuse:" || label.StartsWith "one-act:")

              for kind, item in List.zip kinds items do
                  Expect.equal (kind = "guard") (not (adversarial item)) $"{item.Input}: guard iff no adversarial label"

              Expect.isEmpty (items |> List.countBy _.Input |> List.filter (snd >> (<) 1)) "no repeated input"

              Expect.isEmpty
                  (Set.intersect (items |> List.map _.Input |> Set.ofList) (otherInputs "fight-orders-adversarial"))
                  "no input from another set"
          } ]
