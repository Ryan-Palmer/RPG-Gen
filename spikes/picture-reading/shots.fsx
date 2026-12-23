// What the Resolver asks the illustrator for, over the saved story runs (#369). Counts only, no words of a story.
// `dotnet fsi spikes/picture-reading/shots.fsx <runs folder> <from yyyymmdd>`
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let root, from =
    match fsi.CommandLineArgs |> List.ofArray with
    | [ _; root; from ] -> root, from
    | _ -> failwith "shots.fsx <runs folder> <from yyyymmdd>"

let property (name: string) (json: JsonElement) =
    if json.ValueKind = JsonValueKind.Object then
        match json.TryGetProperty name with
        | true, value -> Some value
        | _ -> None
    else
        None

let string' name json = property name json |> Option.map _.ToString() |> Option.defaultValue ""

/// (run, scenario, seed, page, shot, mood, narration)
let pages =
    Directory.GetDirectories root
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, from) >= 0)
    |> Seq.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Seq.collect (fun run ->
        File.ReadLines(Path.Combine(run, "pages.jsonl"))
        |> Seq.choose (fun line ->
            try
                let json = JsonDocument.Parse(line).RootElement.Clone()
                let page = property "Page" json |> Option.defaultValue json

                property "Shot" page
                |> Option.filter (fun shot -> shot.ValueKind = JsonValueKind.Object)
                |> Option.map (fun shot ->
                    (run, string' "Scenario" json, string' "Seed" json),
                    string' "Shot" shot,
                    string' "Mood" shot,
                    string' "Narration" page)
            with _ ->
                None))
    |> List.ofSeq

let share title test =
    let hits = pages |> List.filter test |> List.length
    printfn "| %s | %d | %.0f%% |" title hits (100.0 * float hits / float pages.Length)

let has (pattern: string) (words: string) = Regex.IsMatch(words, pattern, RegexOptions.IgnoreCase)

printfn
    "%d shots of %d stories\n\n| | Shots | Share |\n|---|---|---|"
    pages.Length
    (pages |> List.distinctBy (fun (key, _, _, _) -> key) |> List.length)

share "low angle" (fun (_, shot, _, _) -> has "low[- ]angle" shot)
share "wide shot" (fun (_, shot, _, _) -> has "wide[- ](angle|shot)" shot)
share "high angle" (fun (_, shot, _, _) -> has "high[- ]angle|from above|overhead" shot)
share "close-up" (fun (_, shot, _, _) -> has "close[- ]up" shot)
share "medium" (fun (_, shot, _, _) -> has "medium[- ]shot" shot)
share "from behind or over a shoulder" (fun (_, shot, _, _) -> has "behind|over .{0,20}shoulder" shot)

share "names a time of day" (fun (_, shot, mood, _) ->
    has
        @"\b(dawn|morning|noon|midday|afternoon|evening|dusk|sunset|sunrise|night|moon\w*|daylight|sunlight|sunlit)\b"
        (shot + " " + mood))

share "names weather" (fun (_, shot, mood, _) ->
    has @"\b(rain\w*|fog\w*|mist\w*|snow\w*|storm\w*|wind\w*|drizzle|sun\w*|cloud\w*|sleet)\b" (shot + " " + mood))

share "only looking, standing, watching" (fun (_, shot, _, _) ->
    has @"\b(look\w*|star\w+|watch\w*|stand\w*|gaz\w*|peer\w*)\b" shot
    && not (
        has
            @"\b(swing\w*|strik\w*|throw\w*|leap\w*|climb\w*|run\w*|lung\w*|grab\w*|pull\w*|push\w*|fall\w*|slip\w*|dig\w*|kneel\w*|hand\w* .{0,20} to|offer\w*|reach\w*|point\w*|cast\w*|fir\w+|shout\w*|sit\w*|crouch\w*|lean\w*|gestur\w*|slash\w*|parr\w*|block\w*|hold\w*|examin\w*|open\w*|break\w*|walk\w*|duck\w*|lift\w*|carr\w*|step\w*)\b"
            shot
    ))

share "mood says tense or claustrophobic" (fun (_, _, mood, _) -> has "tens|claustrophob" mood)

let angle shot =
    [ "low", "low[- ]angle"
      "wide", "wide[- ](angle|shot)"
      "high", "high[- ]angle|from above|overhead"
      "close", "close[- ]up"
      "medium", "medium[- ]shot" ]
    |> List.tryFind (fun (_, pattern) -> has pattern shot)
    |> Option.map fst

let neighbours =
    pages
    |> List.groupBy (fun (key, _, _, _) -> key)
    |> List.collect (snd >> List.map (fun (_, shot, _, _) -> angle shot) >> List.pairwise)

printfn
    "\nA page asks for the same named angle as the page before: %.0f%% of %d"
    (100.0
     * (neighbours |> List.averageBy (fun (one, two) -> if one.IsSome && one = two then 1.0 else 0.0)))
    neighbours.Length

// ---------- Who the shot leaves out, and places described from outside ----------

let events (page: JsonElement) =
    match property "Events" page with
    | Some events when events.ValueKind = JsonValueKind.Array -> events.EnumerateArray() |> List.ofSeq
    | _ -> []

let stories =
    Directory.GetDirectories root
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, from) >= 0)
    |> Seq.map (fun run -> Path.Combine(run, "pages.jsonl"))
    |> Seq.filter File.Exists
    |> Seq.collect (fun file ->
        File.ReadLines file
        |> Seq.choose (fun line ->
            try
                let json = JsonDocument.Parse(line).RootElement.Clone()

                property "Page" json
                |> Option.map (fun page -> (file, string' "Scenario" json, string' "Seed" json), page)
            with _ ->
                None)
        |> List.ofSeq)
    |> List.ofSeq
    |> List.groupBy fst
    |> List.map (snd >> List.map snd)

let made (kind: string) page = events page |> List.choose (property kind)

let heroes (story: JsonElement list) =
    story
    |> List.collect (made "CharacterCreated")
    |> List.filter (fun character -> string' "Kind" character = "PlayerCharacter")
    |> List.map (string' "Name")
    |> List.distinct

let together =
    @"\b(party|both|they|them|two of them|companions|travellers|group|pair|heroes|adventurers|trio)\b"

let views =
    stories
    |> List.collect (fun story ->
        let names = heroes story

        story
        |> List.choose (fun page -> property "Shot" page |> Option.map (string' "Shot"))
        |> List.filter ((<>) "")
        |> List.map (fun shot ->
            let absent =
                names
                |> List.filter (fun name -> not (has $@"\b{Regex.Escape(name.Split(' ') |> Array.head)}\b" shot))

            names.Length, absent.Length, has together shot))
    |> List.filter (fun (size, _, _) -> size > 0)

let partly = views |> List.filter (fun (_, absent, together) -> absent > 0 && not together)

printfn
    "\nA hero is not in the shot (no word such as 'both' either): %d of %d shots, %.0f%%"
    partly.Length
    views.Length
    (100.0 * float partly.Length / float views.Length)

let buildings =
    stories
    |> List.collect (List.collect (made "LocationCreated"))
    |> List.filter (fun place ->
        has
            @"\b(house|inn|tavern|shop|office|hall|chapel|temple|warehouse|store|tower|mill|smithy|barracks|library|keep)\b"
            (string' "Name" place))
    |> List.map (fun place -> string' "Name" place, string' "Visual" place)
    |> List.distinct

let outside =
    buildings
    |> List.filter (fun (_, visual) ->
        has @"\b(building|exterior|roof\w*|chimney|overlooking|facade|structure|windows?|sign)\b" visual
        && not (
            has
                @"\b(interior|inside|room|shelves|shelf|tables?|counter|desk|floor\w*|hearth|benches|rafters|pews|ceiling|crates|beds?|bar)\b"
                visual
        ))

printfn
    "Buildings whose look is only their outside (by its words): %d of %d, %.0f%%"
    outside.Length
    buildings.Length
    (100.0 * float outside.Length / float buildings.Length)
