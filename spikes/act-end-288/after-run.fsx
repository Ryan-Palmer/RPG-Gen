/// #288, after the run of 28 December: which path each event came by (the run's build recorded none), the act ends, and
/// the pressed arrivals that had an event to tell. From the runs' pages and calls. No model.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

let private yesOdds (odds: string) =
    Regex.Matches(odds, @"YES (\d\.\d+)")
    |> Seq.map (fun found -> float found.Groups[1].Value)
    |> List.ofSeq

for folder in Directory.GetDirectories(runs, "20261228-*-holds-*") |> Array.sort do
    let label = (Path.GetFileName folder).Substring 16
    let story = (StoryJudge.readStories folder |> Result.defaultValue []).Head
    let pages = List.ofSeq story.Pages

    let worlds =
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> List.tail
        |> Array.ofList

    let calls =
        File.ReadLines(Path.Combine(folder, "stories", $"{story.Scenario}-s{story.Seed}", "calls.jsonl"))
        |> Seq.map (fun line ->
            let call = JsonDocument.Parse(line).RootElement

            let text (key: string) =
                match call.TryGetProperty key with
                | true, value -> value.ToString()
                | _ -> ""

            int (text "Number"), text "Stage", text "Question", text "Odds")
        |> List.ofSeq

    let sure (number: int) (stage: string) (part: string) (test: float -> bool) =
        calls
        |> List.exists (fun (page, name, question, odds) ->
            page = number
            && name = stage
            && question.Contains part
            && not (yesOdds odds).IsEmpty
            && yesOdds odds |> List.forall test)

    let gave (number: int) = Evolve.pageEvents pages[number] |> List.exists _.IsBeatGiven

    let told =
        [ for number in 1 .. pages.Length - 1 do
              for event in Evolve.pageEvents pages[number] do
                  match event with
                  | BeatGiven(key, _) ->
                      let before = worlds[number - 1]
                      let moved = before.PartyLocation <> worlds[number].PartyLocation

                      // Today's rule: found due by a sure "there", no event on the page before, a sure "they stay".
                      let todays =
                          sure (number - 1) "eventcheck" "are the heroes at" (fun yes -> yes >= 0.9)
                          && not (gave (number - 1))
                          && sure number "awaycheck" "" (fun yes -> yes <= 0.2)

                      let path =
                          if moved && pages[number].Input.StartsWith "We go " then "press"
                          elif todays then "today's"
                          else "limit only"

                      let beat = (StoryArc.tryBeat key worlds[number].Arc.Value).Value
                      let kind = if beat.Turn then " TURN" else ""
                      yield number, beat.Act, path, kind, gave (number - 1)
                  | _ -> () ]

    let pairs = told |> List.filter (fun (_, _, _, _, after) -> after) |> List.length

    let offered =
        [ for number in 1 .. pages.Length - 1 do
              let before, after = worlds[number - 1], worlds[number]

              if
                  before.Arc.IsSome
                  && before.PartyLocation <> after.PartyLocation
                  && pages[number].Input.StartsWith "We go "
                  && not (Arrival.busy before)
                  && (Resolve.coming before (List.take number pages) (PartyMove.Goes after.PartyLocation) false).IsSome
              then
                  yield gave number ]

    let listed =
        told
        |> List.map (fun (page, act, path, kind, after) ->
            let heels = if after then " (heels)" else ""
            $"p{page} a{act} {path}{kind}{heels}")
        |> String.concat "; "

    let arc = worlds[pages.Length - 1].Arc.Value

    let ended =
        arc.Acts
        |> List.choose (fun act -> act.Ended |> Option.map (fun page -> $"act {act.Number} p{page}"))
        |> String.concat ", "

    let came = offered |> List.filter id |> List.length

    printfn
        $"{label}: ended [{ended}]; back to back {pairs}; pressed arrivals with an event {offered.Length}, given {came}"

    printfn $"    {listed}"
