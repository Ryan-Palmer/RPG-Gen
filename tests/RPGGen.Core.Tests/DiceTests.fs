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

/// The seed rule before #7, kept to show that the overlap test finds its fault: the page seed steps by the constant
/// SplitMix64 adds per draw, so with a small story seed page n+1's rolls are page n's shifted by one draw.
let private forPageBefore (storySeed: uint64) (page: int) =
    Rng.seeded (storySeed ^^^ (uint64 page * 0x9E3779B97F4A7C15UL))

let private pages (forPage: uint64 -> int -> Rng) =
    [ for seed in 1UL .. 50UL do
          for page in 0..30 -> (seed, page), draws (forPage seed page) ]

[<Tests>]
let tests =
    testList
        "dice"
        [ test "forPage streams overlap for small seeds; forPageMixed streams do not (seeds 1..50, pages 0..30)" {
              Expect.isNonEmpty (overlaps (pages forPageBefore)) "the detector finds forPage's shifted pages"
              let mixed = overlaps (pages Rng.forPageMixed)
              Expect.isEmpty mixed $"no overlap: %A{mixed |> List.truncate 5}"
          }

          test "eval stories no longer share dice: scenarios x seeds 1..3 x pages 0..30 (#7)" {
              let names = [ "compass-beach"; "bell-steps"; "greyhollow-gate"; "tam-nets" ]

              let streams (storySeed: string -> int -> uint64) (forPage: uint64 -> int -> Rng) =
                  [ for name in names do
                        for number in 1..3 do
                            for page in 0..30 ->
                                (storySeed name number, page), draws (forPage (storySeed name number) page) ]

              // Before #7 the Runner's story seed was the bare seed number, read by `forPage`: every scenario with seed
              // 1 rolled the same dice, and each page's were the page before shifted by a draw.
              let before = streams (fun _ number -> uint64 number) forPageBefore
              Expect.equal (snd before[0]) (snd before[3 * 31]) "compass-beach s1 p0 = bell-steps s1 p0 before #7"
              Expect.isNonEmpty (overlaps before) "the old streams overlap"
              let after = overlaps (streams Rng.scenarioSeed Rng.forPageMixed)
              Expect.isEmpty after $"no overlap: %A{after |> List.truncate 5}"
          }

          test "forKey streams do not overlap across keys, seeds and pages (#7)" {
              let keys = [ "initiative:party"; "initiative:foes"; "combatant:mira"; "death-save:mira" ]

              let streams =
                  [ for key in keys do
                        for seed in 1UL .. 10UL do
                            for page in 0..20 -> (Rng.hashText key ^^^ seed, page), draws (Rng.forKey seed page key) ]

              let found = overlaps streams
              Expect.isEmpty found $"no overlap: %A{found |> List.truncate 5}"
          }

          test "the same story seed and page replay the same rolls; pinned values (#7)" {
              let seed = Rng.scenarioSeed "compass-beach" 1
              Expect.equal (draws (Rng.forPageMixed seed 4)) (draws (Rng.forPageMixed seed 4)) "page replays"
              Expect.equal (draws (Rng.forKey seed 4 "x")) (draws (Rng.forKey seed 4 "x")) "key replays"
              Expect.notEqual (draws (Rng.forPageMixed seed 4)) (draws (Rng.forPageMixed seed 5)) "pages differ"
              // Pinned: SplitMix64 and the mixes are fixed, so these never change between processes or builds.
              let paged = Rng.forPageMixed 1UL 0
              Expect.equal (List.init 5 (fun _ -> paged.Next 20)) [ 6; 15; 16; 19; 4 ] "forPageMixed 1 0"
              let keyed = Rng.forKey 1UL 0 "death-save:mira"
              Expect.equal (List.init 5 (fun _ -> keyed.Next 20)) [ 15; 16; 16; 6; 8 ] "forKey 1 0"
          }

          test "seeded gives one fixed sequence (SplitMix64, pinned before the mutable was removed from fixedRolls)" {
              let rng = Rng.seeded 42UL
              let first = List.init 6 (fun _ -> rng.Next 20)
              let again = Rng.seeded 42UL
              Expect.equal (List.init 6 (fun _ -> again.Next 20)) first "same seed, same rolls"
              Expect.equal first [ 14; 12; 19; 5; 11; 3 ] "the pinned sequence"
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
