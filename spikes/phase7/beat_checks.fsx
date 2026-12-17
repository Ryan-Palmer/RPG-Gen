// #211 step 1 (Ryan, 17 Dec: "Add beat checks"): the draft's three checks (ArcStep: one thing in one place, a
// situation not a party deed, something under way at the opening) on the tune set, the beats and openings of runs d
// to f labelled by their fresh readers' verdicts. A part of an arc the reader passed is YES for its checks; the part
// a reader failed is NO for the check of its fault; the other parts of a failed arc are unlabelled (left out).
// Prints each item's YES share (the lower of the two orders) and each check's agreement at thresholds.
// Needs LM Studio. dotnet fsi spikes/phase7/beat_checks.fsx
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Agents.AI.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Agents.AI.Abstractions.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Extensions.AI.Abstractions.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Extensions.AI.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/OpenAI.dll"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

/// The readers' verdicts: arcs passed, and the failed part with its check.
let passed =
    Map [ "d", set [ "compass 3" ]
          "e", set [ "bell 1"; "bell 2"; "compass 1"; "compass 2"; "compass 3" ]
          "f", set [ "bell 1"; "bell 3"; "compass 1"; "compass 2"; "compass 3"; "greyhollow 3" ] ]

let failed =
    [ for section in [ "bell 1"; "bell 2"; "bell 3"; "compass 1"; "compass 2"; "greyhollow 1"; "greyhollow 2"; "greyhollow 3" ] ->
          "d", section, "c1", ArcStep.Situation ]
    @ [ ("e", "bell 3", "c1", ArcStep.OnePlace);
      ("e", "greyhollow 1", "b1", ArcStep.Situation);
      ("e", "greyhollow 1", "a2", ArcStep.Situation);
      ("e", "greyhollow 2", "opening", ArcStep.UnderWay);
      ("e", "greyhollow 3", "opening", ArcStep.UnderWay);
      ("f", "bell 2", "a3", ArcStep.OnePlace);
      ("f", "greyhollow 1", "b1", ArcStep.Situation);
      ("f", "greyhollow 2", "opening", ArcStep.UnderWay) ]

/// Each section's parts: (key, text); the opening is "opening".
let parts (run: string) =
    let lines =
        File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, $"arc_draft_20261217{run}.md"))
        |> Array.map _.TrimEnd()

    lines
    |> Array.fold
        (fun (section: string, inBeats: bool, found: (string * string * string) list) (line: string) ->
            if line.StartsWith "## " then
                line.Substring 3, false, found
            elif line = "BEATS:" then
                section, true, found
            elif line = "CAST:" then
                section, false, found
            elif inBeats && line.StartsWith "- [" then
                let key = line.Substring(3, line.IndexOf ']' - 3)
                let what = line.Substring(line.IndexOf(": ") + 2)
                section, inBeats, found @ [ section, key, what ]
            elif line.StartsWith "OPENING SITUATION: " then
                section, inBeats, found @ [ section, "opening", line.Substring 19 ]
            else
                section, inBeats, found)
        ("", false, [])
    |> fun (_, _, found) -> found

let items =
    [ for run in [ "d"; "e"; "f" ] do
          for section, key, text in parts run do
              let checks =
                  if key = "opening" then [ ArcStep.UnderWay ] else [ ArcStep.OnePlace; ArcStep.Situation ]

              if passed[run].Contains section then
                  for check in checks -> run, section, key, check, text, true
              else
                  match failed |> List.tryFind (fun (r, s, k, _) -> r = run && s = section && k = key) with
                  | Some(_, _, _, check) -> yield run, section, key, check, text, false
                  | None -> () ]

let http = new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)
let writer = ArcStep.writer (Shared.create http Llm.defaults)

let share (odds: Map<string, float> option list) =
    odds
    |> List.map (fun order ->
        match order with
        | Some map ->
            let yes = map.TryFind "YES" |> Option.defaultValue 0.0
            let no = map.TryFind "NO" |> Option.defaultValue 0.0
            if yes + no <= 0.0 then 0.0 else yes / (yes + no)
        | None -> 0.0)
    |> List.min

let question (check: ArcStep.Check) (text: string) =
    match check with
    | ArcStep.OnePlace -> ArcPrompts.onePlaceQuestion text
    | ArcStep.Situation -> ArcPrompts.situationQuestion text
    | ArcStep.UnderWay -> ArcPrompts.underWayQuestion text

let scored =
    items
    |> List.map (fun (run, section, key, check, text, label) ->
        let odds =
            (writer.Odds "arccheck" ArcPrompts.checkRule (question check text) CancellationToken.None)
                .GetAwaiter()
                .GetResult()

        let yes = share odds
        printfn "%s %s %s %s %b %.3f" run section key (ArcStep.checkName check) label yes
        check, label, yes, $"{run} {section} {key}")

for check in [ ArcStep.OnePlace; ArcStep.Situation; ArcStep.UnderWay ] do
    let mine = scored |> List.filter (fun (c, _, _, _) -> c = check)
    let yesItems = mine |> List.filter (fun (_, label, _, _) -> label)
    let noItems = mine |> List.filter (fun (_, label, _, _) -> not label)
    printfn "\n%s: %d labelled YES, %d labelled NO" (ArcStep.checkName check) yesItems.Length noItems.Length

    for threshold in [ 0.5; 0.6; 0.7; 0.8; 0.9; 0.95 ] do
        let passYes = yesItems |> List.filter (fun (_, _, yes, _) -> yes >= threshold) |> List.length
        let caughtNo = noItems |> List.filter (fun (_, _, yes, _) -> yes < threshold) |> List.length
        printfn "  at %.2f: YES kept %d/%d, NO caught %d/%d" threshold passYes yesItems.Length caughtNo noItems.Length

    for _, _, yes, name in noItems do
        printfn "  NO item %s: yes %.3f" name yes
