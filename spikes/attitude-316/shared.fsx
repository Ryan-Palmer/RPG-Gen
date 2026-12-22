// What count.fsx and replay.fsx both use: a saved page's line, and the patterns they count by.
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

let readStory (file: string) =
    File.ReadLines file
    |> Seq.filter (fun line -> line <> "")
    |> Seq.choose (fun line ->
        try
            Some(JsonSerializer.Deserialize<Line>(line, Json.options))
        with _ ->
            None)
    |> Seq.toList
