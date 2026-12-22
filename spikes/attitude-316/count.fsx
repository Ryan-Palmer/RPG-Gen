// #316: how often a page's prose gives an attitude word to a person as a look. No model.
// Each saved story is folded page by page with the real Core; a page counts for an attitude when a non-player with that
// attitude is present after it (what the storyteller's request lists).
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/attitude-316/count.fsx <run folder or runs folder> [--list]
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

type Line =
    { Scenario: string
      Seed: int
      Page: Page }

/// The word used of a person's face, eyes, voice or bearing: the headline count.
let look (stem: string) (noun: string) =
    let nouns = "gaze|glance|look|eyes?|expression|face|faces|stare|air|manner|demeanou?r|posture|voice|tone|smile|nod"
    let gap = @"(?:[\w'-]+[ ,]+){0,2}?"

    Regex(
        String.concat
            "|"
            [ $@"\b{stem}(?:\s*,\s*|\s+)(?:and\s+[\w-]+\s+)?(?:{nouns})\b" // an indifferent gaze
              $@"\b(?:{nouns})\b(?:[ ,]+(?:was|were|is|remained|remains|as|now|still|utterly|entirely))*[ ,]+{gap}{stem}\b" // eyes indifferent
              $@"\b(?:with|in|wearing)\s+(?:an?\s+)?{gap}{noun}\b" // with cold indifference
              $@"\b(?:look|mask|air)\s+of\s+{gap}{noun}\b"
              $@"\b(?:his|her|their|[A-Z][a-z]+'s)\s+{gap}{noun}\b" ],
        RegexOptions.IgnoreCase
    )

let words =
    [ Indifferent, Regex(@"\bindifferen(t|tly|ce)\b", RegexOptions.IgnoreCase), look "indifferent" "indifference"
      Friendly, Regex(@"\bfriendl(y|iness)\b", RegexOptions.IgnoreCase), look "friendly" "friendliness"
      Hostile, Regex(@"\bhostil(e|ely|ity)\b", RegexOptions.IgnoreCase), look "hostile" "hostility" ]

type Row =
    { Run: string
      Prose: string
      Beat: string
      Present: Set<Attitude>
      Turned: bool // an attitude changed on this page
      Already: int } // "is already <attitude>" rejections

let root = Path.GetFullPath fsi.CommandLineArgs[1]

let readStory (file: string) =
    File.ReadLines file
    |> Seq.filter (fun line -> line <> "")
    |> Seq.choose (fun line ->
        try
            Some(JsonSerializer.Deserialize<Line>(line, Json.options))
        with _ ->
            None)
    |> Seq.toList

let rows, unread =
    let results =
        [ for file in Directory.EnumerateFiles(root, "pages.jsonl", SearchOption.AllDirectories) |> Seq.sort do
              let run = Path.GetFileName(Path.GetDirectoryName file)

              for _, story in readStory file |> List.groupBy (fun line -> line.Scenario, line.Seed) do
                  let pages = story |> List.map _.Page

                  try
                      let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                      for page, world in List.zip pages (List.tail worlds) do
                          if page.Narration <> "" then
                              let present =
                                  World.present world
                                  |> List.filter (fun person -> person.Kind = NonPlayer)
                                  |> List.map _.Attitude
                                  |> Set.ofList

                              Ok
                                  { Run = run
                                    Prose = page.Narration
                                    Beat = page.Beat
                                    Present = present
                                    Turned =
                                      page.Events
                                      |> List.exists (function
                                          | AttitudeChanged _ -> true
                                          | _ -> false)
                                    Already =
                                      page.Rejected
                                      |> List.filter (fun rejection -> Regex.IsMatch(string rejection, "is already (Indifferent|Friendly|Hostile)"))
                                      |> List.length }
                  with _ ->
                      Error run ]

    let rows =
        results
        |> List.choose (function
            | Ok row -> Some row
            | Error _ -> None)
        |> List.distinctBy _.Prose

    rows,
    results
    |> List.filter (function
        | Error _ -> true
        | Ok _ -> false)
    |> List.length

let rate (hits: int) (total: int) =
    if total = 0 then "-" else $"{hits}/{total} = %.2f{100.0 * float hits / float total}%%"

printfn $"pages with prose: {rows.Length}; stories that would not fold: {unread}"
printfn $"'is already <attitude>' rejections: {rows |> List.sumBy _.Already}"

for attitude, anyUse, asLook in words do
    let withOne, without = rows |> List.partition (fun row -> row.Present.Contains attitude)

    let count (pattern: Regex) (group: Row list) =
        group |> List.filter (fun row -> pattern.IsMatch row.Prose) |> List.length

    printfn $"\n== {attitude}"
    printfn $"any use:  with such a person {rate (count anyUse withOne) withOne.Length}; without {rate (count anyUse without) without.Length}"
    printfn $"as a look: with such a person {rate (count asLook withOne) withOne.Length}; without {rate (count asLook without) without.Length}"
    let inBeat, notInBeat = withOne |> List.partition (fun row -> anyUse.IsMatch row.Beat)
    printfn $"beat has the word, with such a person {rate inBeat.Length withOne.Length}; without {rate (without |> List.filter (fun row -> anyUse.IsMatch row.Beat) |> List.length) without.Length}"
    printfn $"as a look, beat has the word {rate (count asLook inBeat) inBeat.Length}; beat has not {rate (count asLook notInBeat) notInBeat.Length}"
    let turned = withOne |> List.filter _.Turned
    printfn $"as a look, with such a person, on a page where an attitude changed: {rate (count asLook turned) turned.Length}"

    let perRun =
        withOne
        |> List.groupBy _.Run
        |> List.filter (fun (_, group) -> group.Length >= 40)
        |> List.map (fun (_, group) -> 100.0 * float (count asLook group) / float group.Length)
        |> List.sort

    if not perRun.IsEmpty then
        let at (share: float) = perRun[int (share * float (perRun.Length - 1))]
        printfn $"per run ({perRun.Length} runs of 40 pages or more): lowest %.1f{at 0.0}, median %.1f{at 0.5}, 90th %.1f{at 0.9}, highest %.1f{at 1.0}"

    if fsi.CommandLineArgs |> Array.contains "--list" then
        for row in withOne do
            for sentence in Regex.Split(row.Prose, @"(?<=[.!?])\s+") do
                if asLook.IsMatch sentence then
                    printfn $"""{row.Run} | {sentence.Replace("\n", " ")}"""
