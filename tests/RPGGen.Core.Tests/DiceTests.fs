/// The dice: page streams and seeds.
module RPGGen.Core.Tests.DiceTests

open Expecto
open RPGGen.Core

/// The first 40 draws (1..1,000,000) of each stream.
let private draws (rng: Rng) = List.init 40 (fun _ -> rng.Next 1_000_000)

/// Pairs of streams that share a run of 6 draws: one stream is another shifted (a run this long never repeats by
/// chance at these sizes).
let private overlaps (streams: ((uint64 * int) * int list) list) =
    streams
    |> List.collect (fun (key, values) -> values |> List.windowed 6 |> List.distinct |> List.map (fun run -> run, key))
    |> List.groupBy fst
    |> List.filter (fun (_, owners) -> owners.Length > 1)
    |> List.map (snd >> List.map snd)

let private pages (forPage: uint64 -> int -> Rng) =
    [ for seed in 1UL .. 50UL do
          for page in 0..30 -> (seed, page), draws (forPage seed page) ]

[<Tests>]
let tests =
    testList
        "dice"
        [ test "forPage streams overlap for small seeds; forPageMixed streams do not (seeds 1..50, pages 0..30)" {
              Expect.isNonEmpty (overlaps (pages Rng.forPage)) "the detector finds forPage's shifted pages"
              let mixed = overlaps (pages Rng.forPageMixed)
              Expect.isEmpty mixed $"no overlap: %A{mixed |> List.truncate 5}"
          }

          test "fixedRolls cycles its values; an empty list builds, and only a draw from it fails, clearly" {
              let rng = Rng.fixedRolls [ 3; 5 ]
              Expect.equal (List.init 5 (fun _ -> rng.Next 20)) [ 3; 5; 3; 5; 3 ] "cycling"

              // Resolver-set items with "dice": [] build one and never roll (9 Dec: refusing it up front crashed the run).
              let empty = Rng.fixedRolls []

              Expect.throwsC (fun () -> empty.Next 20 |> ignore) (fun error ->
                  Expect.isTrue (error :? System.ArgumentException) $"an argument error, got {error.GetType().Name}")
          }

          test "scenarioSeed is stable and tells scenarios and seed numbers apart" {
              let names = [ "compass-beach"; "bell-steps"; "greyhollow-gate"; "tam-nets" ]

              let seeds =
                  [ for name in names do
                        for number in 1..5 -> Rng.scenarioSeed name number ]

              Expect.equal (List.distinct seeds).Length seeds.Length "all distinct"
              Expect.equal (Rng.scenarioSeed "compass-beach" 1) (Rng.scenarioSeed "compass-beach" 1) "deterministic"
              // Pinned: FNV-1a and the mix are fixed, so this never changes between processes or builds.
              // ("" hashes to FNV-1a's offset basis; the value checked separately with dotnet fsi.)
              Expect.equal (Rng.scenarioSeed "" 0) 17665956581633026203UL "pinned"
          } ]
