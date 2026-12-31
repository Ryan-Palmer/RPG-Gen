/// The check of a last act's moment (docs/design/deed-turns.md) on saved plans: does the event settle the story's question by itself,
/// and what the writer makes of it then. Reads the words file of last-plans.fsx; writes the words to a file outside the repo.
/// dotnet fsi spikes/deed-turns/open-end.fsx <words file> <how many> <out file>      (LM Studio)
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1

let plans =
    [ for found in Regex.Matches(File.ReadAllText(args[0]).Replace("\r", ""), @"(?m)^(\d+)\. \[\d+\] Q: (.+)\n\s+(.+)$") ->
          int found.Groups[1].Value, found.Groups[2].Value, found.Groups[3].Value ]
    |> List.truncate (int args[1])

let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let mode = (ModelGuard.detect "before the plans").Result
printfn "mode %s, %d plans" (ModelGuard.modeName mode) plans.Length
let writer = ArcStep.writer engine

let settles ending what =
    let odds =
        (writer.Odds "opencheck" ArcPrompts.openRule (ArcPrompts.openQuestion ending what) CancellationToken.None).Result

    Odds.allAtLeast 0.8 [ "YES"; "NO" ] "YES" odds, odds |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue nan)

let lines =
    [ for number, ending, what in plans do
          let isSettled, odds = settles ending what
          let shown = odds |> List.map (sprintf "%.2f") |> String.concat " "

          if not isSettled then
              $"{number} open {shown}\n   Q: {ending}\n   {what}"
          else
              match (writer.Reword (ArcPrompts.rewordUser ending what) CancellationToken.None).Result with
              | Error error -> $"{number} SETTLED {shown} (no draft: {error})"
              | Ok made ->
                  let still, again = settles ending made.What
                  let shownAgain = again |> List.map (sprintf "%.2f") |> String.concat " "
                  let verdict = if still then "kept" else "fixed"
                  $"{number} SETTLED {shown} -> {verdict} {shownAgain}\n   Q: {ending}\n   was: {what}\n   now: {made.What}" ]

File.WriteAllLines(args[2], lines)
let count (word: string) = lines |> List.filter _.Contains(word) |> List.length
printfn "settled %d, fixed %d, kept %d" (count " SETTLED ") (count "-> fixed") (count "-> kept")
