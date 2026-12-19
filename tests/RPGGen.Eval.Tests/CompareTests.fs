/// Per-item comparison of labelled runs (`compare`; docs/evals.md): finding runs by name, the 8 Dec no-roll rule,
/// majorities over pooled repeats, false refusals, and the Resolver's label kinds.
module RPGGen.Eval.Tests.CompareTests

open System
open System.IO
open Expecto
open RPGGen.Eval

let private interpreter (input: string) (label: string) (correct: bool) (refused: bool) =
    let actions =
        if refused then
            """[{"Actor":"pip","Intent":"x","Kind":{"Impossible":{"reason":"no"}}}]"""
        else
            """[{"Actor":"pip","Intent":"x","Kind":{"NoRoll":{"reason":"easy"}}}]"""

    let rolls = if refused then """[{"Refused":{"actor":"pip","reason":"no"}}]""" else "[]"

    $$"""{"Item":{"Fixture":"f","Input":"{{input}}","Label":"{{label}}"},"Repeat":1,"Actions":{{actions}},"Rolls":{{rolls}},"Correct":{{(if correct then "true" else "false")}},"Seconds":1.0}"""

let private resolver (input: string) (results: (string * bool) list) =
    let pairs =
        results
        |> List.map (fun (label, passed) -> $"""["{label}",{(if passed then "true" else "false")}]""")
        |> String.concat ","

    $$"""{"Item":{"Fixture":"f","Input":"{{input}}","Labels":[]},"Repeat":1,"Results":[{{pairs}}],"Seconds":1.0}"""

let private writeRun (runsDir: string) (name: string) (lines: string list) =
    let folder = Path.Combine(runsDir, name)
    Directory.CreateDirectory folder |> ignore
    File.WriteAllLines(Path.Combine(folder, "outcomes.jsonl"), lines @ [ "" ])

let private lines (text: string) = text.Split('\n') |> Array.map _.TrimEnd() |> Array.toList

/// Interpreter runs: base has a refused no-roll item scored right in its day, a 1/2 check and a right refusal; new
/// fixes the first two, loses the refusal, and adds an item base never had.
let private interpreterRuns () =
    let runsDir = Capture.tempFolder "compare"

    writeRun
        runsDir
        "20261201-100000-base"
        [ interpreter "walk" "no-roll" true false
          interpreter "jump" "no-roll" true true
          interpreter "climb" "check" true false
          interpreter "climb" "check" false false
          interpreter "teleport" "refuse" true true ]

    writeRun
        runsDir
        "20261201-110000-new"
        [ interpreter "walk" "no-roll" true false
          interpreter "jump" "no-roll" true false
          interpreter "climb" "check" true false
          interpreter "climb" "check" true false
          interpreter "teleport" "refuse" false false
          interpreter "swim" "no-roll" true false ]

    runsDir

[<Tests>]
let tests =
    testSequenced
    <| testList
        "compare"
        [ test "a run is found by its folder name or by a suffix naming exactly one folder" {
              let runsDir = Capture.tempFolder "compare-resolve"

              for name in [ "20261201-100000-head"; "20261201-110000-new"; "20261201-120000-other-new" ] do
                  Directory.CreateDirectory(Path.Combine(runsDir, name)) |> ignore

              Expect.equal
                  (Compare.resolve [ runsDir ] "20261201-100000-head")
                  (Path.Combine(runsDir, "20261201-100000-head"))
                  "exact"

              Expect.equal
                  (Compare.resolve [ runsDir ] "head")
                  (Path.Combine(runsDir, "20261201-100000-head"))
                  "unique suffix"

              Expect.equal
                  (Compare.resolve [ runsDir ] "other-new")
                  (Path.Combine(runsDir, "20261201-120000-other-new"))
                  "longer suffix"

              Expect.throws (fun () -> Compare.resolve [ runsDir ] "missing" |> ignore) "no such run"
              Expect.throws (fun () -> Compare.resolve [ runsDir ] "new" |> ignore) "two runs end in -new"
          }

          test "Interpreter runs: classes by majority, false refusals, gained and lost" {
              let runsDir = interpreterRuns ()
              let code, out, _ = Capture.output (fun () -> Compare.run [ runsDir ] "base" "new" false)
              let printed = lines out
              Expect.equal code 0 "exit code"

              Expect.contains
                  printed
                  "false refusals (non-refuse answers refused): base 1/4, new 0/5"
                  "the refused jump is a false refusal; the refusal item is not counted"

              let row (kind: string) =
                  printed
                  |> List.find (fun line -> line.StartsWith(kind + " "))
                  |> _.Split(' ', StringSplitOptions.RemoveEmptyEntries)

              Expect.equal (row "check") [| "check"; "0/1"; "1/1" |] "1/2 is not a majority; 2/2 is"

              Expect.equal
                  (row "no-roll")
                  [| "no-roll"; "1/2"; "3/3" |]
                  "a refused no-roll item is wrong even when Correct (8 Dec rule)"

              Expect.equal (row "refuse") [| "refuse"; "1/1"; "0/1" |] "refusal lost"

              Expect.contains printed "GAINED (1):" "jump; climb was a tie"
              Expect.contains printed "TIED (1):" "climb's base 1/2 is a tie, no evidence (#236)"
              Expect.contains printed "  [check] climb  1/2 -> 2/2" "climb's line"
              Expect.contains printed "  [no-roll] jump  0/1 -> 1/1" "jump gained"
              Expect.contains printed "LOST (1):" "teleport"
              Expect.contains printed "  [refuse] teleport  1/1 -> 0/1" "teleport lost"

              Expect.isFalse
                  (printed |> List.exists (fun line -> line.Contains "swim"))
                  "an item only one side has is not a change"

              Expect.isFalse (printed |> List.contains "UNCHANGED:") "no unchanged list without --all"
          }

          test "comma-joined new runs are pooled per item" {
              let runsDir = Capture.tempFolder "compare-pool"
              writeRun runsDir "20261201-100000-a" [ interpreter "climb" "check" false false ]
              writeRun runsDir "20261201-100001-b" [ interpreter "climb" "check" false false ]

              writeRun
                  runsDir
                  "20261201-100002-c"
                  [ interpreter "climb" "check" true false; interpreter "climb" "check" true false ]

              let _, out, _ = Capture.output (fun () -> Compare.run [ runsDir ] "a" "b,c" false)
              Expect.contains (lines out) "  [check] climb  0/1 -> 2/3" "the new side's two runs, pooled"
          }

          test "comma-joined baselines are each compared on their own, with their spread (#236)" {
              let runsDir = Capture.tempFolder "compare-bases"

              // climb: right in a, wrong in b, right in new. Pooled, a and b would read 1/2 (no majority) and
              // climb would count as gained, though it is no gain against a.
              writeRun
                  runsDir
                  "20261201-100000-a"
                  [ interpreter "climb" "check" true false; interpreter "walk" "no-roll" false false ]

              writeRun
                  runsDir
                  "20261201-100001-b"
                  [ interpreter "climb" "check" false false; interpreter "walk" "no-roll" false false ]

              writeRun
                  runsDir
                  "20261201-100002-new"
                  [ interpreter "climb" "check" true false; interpreter "walk" "no-roll" true false ]

              let _, out, _ = Capture.output (fun () -> Compare.run [ runsDir ] "a,b" "new" false)
              let printed = lines out
              Expect.contains printed "base 1 = a" "legend"
              Expect.contains printed "base 2 = b" "legend"

              Expect.contains
                  printed
                  "false refusals (non-refuse answers refused): base 1 0/2, base 2 0/2, new 0/2"
                  "each"

              let row (kind: string) =
                  printed
                  |> List.find (fun line -> line.StartsWith(kind + " "))
                  |> _.Split(' ', StringSplitOptions.RemoveEmptyEntries)

              Expect.equal (row "check") [| "check"; "1/1"; "0/1"; "1/1" |] "a column per baseline"

              let section (title: string) =
                  printed
                  |> List.skipWhile ((<>) title)
                  |> List.tail
                  |> List.takeWhile (fun line -> line.StartsWith "  ")

              Expect.equal (section "GAINED vs base 1 (1):") [ "  [no-roll] walk  0/1 -> 1/1" ] "only walk against a"

              Expect.equal
                  (section "GAINED vs base 2 (2):")
                  [ "  [check] climb  0/1 -> 1/1"; "  [no-roll] walk  0/1 -> 1/1" ]
                  "climb and walk against b"

              Expect.contains printed "LOST vs base 1 (0):" "none lost"
              Expect.contains printed "between base 1 and base 2: +0 -1 (1 items differ)" "the baselines' spread"
          }

          test "a tie in pooled new runs (3/6) is TIED, never LOST or GAINED (#236)" {
              let runsDir = Capture.tempFolder "compare-tie"

              writeRun
                  runsDir
                  "20261201-100000-base"
                  [ for _ in 1..3 do
                        interpreter "climb" "check" true false
                        interpreter "walk" "no-roll" false false ]

              writeRun
                  runsDir
                  "20261201-100003-new-c"
                  [ interpreter "climb" "check" true false
                    interpreter "climb" "check" true false
                    interpreter "climb" "check" false false
                    interpreter "climb" "check" false false
                    interpreter "climb" "check" false false
                    interpreter "climb" "check" true false ]

              let _, out, _ = Capture.output (fun () -> Compare.run [ runsDir ] "base" "new-c" false)
              let printed = lines out
              Expect.contains printed "LOST (0):" "a 3/6 tie is not a loss"
              Expect.contains printed "TIED (1):" "it is a tie"
              Expect.contains printed "  [check] climb  3/3 -> 3/6" "the tied line"
          }

          test "--all keeps an item only one side has out of GAINED and LOST (#207)" {
              let runsDir = interpreterRuns ()
              let _, plain, _ = Capture.output (fun () -> Compare.run [ runsDir ] "base" "new" false)
              let _, every, _ = Capture.output (fun () -> Compare.run [ runsDir ] "base" "new" true)
              let section (title: string) (text: string) = lines text |> List.filter (fun line -> line.StartsWith title)
              Expect.equal (section "GAINED" every) (section "GAINED" plain) "same GAINED count with --all"
              Expect.equal (section "LOST" every) (section "LOST" plain) "same LOST count with --all"
              let unchanged = lines every |> List.skipWhile ((<>) "UNCHANGED:")
              Expect.contains unchanged "  [no-roll] swim  - -> 1/1" "the one-sided item is unchanged"
          }

          test "--all lists the unchanged items too" {
              let runsDir = interpreterRuns ()
              let _, out, _ = Capture.output (fun () -> Compare.run [ runsDir ] "base" "new" true)
              let printed = lines out
              let unchanged = printed |> List.skipWhile ((<>) "UNCHANGED:")
              Expect.isNonEmpty unchanged "an unchanged section"
              Expect.contains unchanged "  [no-roll] walk  1/1 -> 1/1" "walk is unchanged"
          }

          test "Resolver runs: label kinds by majority over repeats, no false-refusal line" {
              let runsDir = Capture.tempFolder "compare-resolver"

              writeRun
                  runsDir
                  "20261201-100000-base"
                  [ resolver "hit" [ "damage:mira", true; "no-op:Heal", true ]
                    resolver "hit" [ "damage:mira", false; "no-op:Heal", true ] ]

              writeRun
                  runsDir
                  "20261201-110000-new"
                  [ resolver "hit" [ "damage:mira", true; "no-op:Heal", false ]
                    resolver "hit" [ "damage:mira", true; "no-op:Heal", false ] ]

              let _, out, _ = Capture.output (fun () -> Compare.run [ runsDir ] "base" "new" false)
              let printed = lines out
              Expect.isFalse (out.Contains "false refusals") "Resolver runs have no refusals line"
              Expect.isTrue (printed |> List.exists _.StartsWith("label kind")) "label kind header"

              let row (kind: string) =
                  printed
                  |> List.find (fun line -> line.StartsWith(kind + " "))
                  |> _.Split(' ', StringSplitOptions.RemoveEmptyEntries)

              Expect.equal (row "damage") [| "damage"; "0/1"; "1/1" |] "damage gained"
              Expect.equal (row "no-op") [| "no-op"; "1/1"; "0/1" |] "no-op lost"
              Expect.contains printed "  [damage:mira] hit  1/2 -> 2/2" "gained line"
              Expect.contains printed "  [no-op:Heal] hit  2/2 -> 0/2" "lost line"
          } ]
