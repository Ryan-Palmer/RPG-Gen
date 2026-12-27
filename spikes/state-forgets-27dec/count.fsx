// #495: a light a hero holds, and the pages that put it out. No model. Reads the saved runs since 17 December and the copies in .run/lights-495/stories.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let words pattern = Regex(pattern, RegexOptions.IgnoreCase)
let light = words @"\b(?:torch(?:es)?|lanterns?|lamps?|candles?)\b"
let flame = words @"\b(?:torch(?:es)?|torchlight|lanterns?|lanternlight|lamps?|lamplight|candles?|candlelight|flames?)\b"

let dies =
    words
        @"\b(?:snuff\w*|extinguish\w*|douse\w*|dousing|gutter(?:s|ed)? out|goes out|go out|went out|going out|gone out|blows? out|blew out|blown out|put(?:s|ting)? out|dies|died|dead|unlit|sputter\w* out|flickers? out|flickered out|winks? out|hiss\w*|drown\w*|smother\w*|quench\w*|burn(?:s|ed|t) out|out cold)\b"

let lights = words @"\b(?:lit|lights?|lighting|relit|relights?|ignit\w*|kindl\w*|strikes? (?:a|the) (?:spark|flint)|flares?|flared|catches|caught)\b"
let sentences (text: string) = Regex.Split(text, @"(?<=[.!?][""”]?)\s+") |> Array.toList

let key (root: JsonElement) =
    [ "Scenario"; "Key"; "Seed"; "Repeat" ]
    |> List.map (fun name ->
        match root.TryGetProperty name with
        | true, value -> string value
        | _ -> "")
    |> String.concat "/"

let saved (line: string) =
    try
        let root = (JsonDocument.Parse line).RootElement

        let page =
            match root.TryGetProperty "Page" with
            | true, page -> page
            | _ -> root

        Json.deserialize<Page> (page.GetRawText()) |> Result.toOption |> Option.map (fun page -> key root, page)
    with _ ->
        None

let whole pages =
    pages |> List.sortBy (fun (page: Page) -> page.Number) |> List.indexed |> List.takeWhile (fun (index, page) -> page.Number = index) |> List.map snd

let stories (file: string) =
    let lines = File.ReadLines file |> Seq.filter (fun line -> line.Contains "\"Beat\":") |> Seq.toList
    let read = lines |> List.choose saved
    let kept = read |> List.groupBy fst |> List.map (fun (story, rows) -> story, rows |> List.map snd |> whole)
    // Pages that this build cannot read, and pages after such a hole, are left out.
    printfn "LEFT %d of %d %s" (lines.Length - (kept |> List.sumBy (fun (_, pages) -> pages.Length))) lines.Length file
    kept

let runs =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, "20261217") > 0 && File.Exists $"{run}/pages.jsonl")
    |> Array.map (fun run -> Path.GetFileName run, $"{run}/pages.jsonl")

let own =
    Directory.GetFiles(".run/lights-495/stories", "pages.jsonl", SearchOption.AllDirectories) |> Array.map (fun file -> "OWN " + Path.GetFileName(Path.GetDirectoryName file), file)

type Row =
    { Run: string
      Story: string
      Page: int
      Input: string
      Beat: string
      Narration: string
      Round: bool
      Held: string list
      Tags: string list
      Marks: string list
      Here: string
      Blind: bool
      Out: string list
      Lit: string list }

let rows =
    Array.append runs own
    |> Array.toList
    |> List.collect (fun (run, file) ->
        stories file
        |> List.collect (fun (story, pages) ->
            try
                let worlds = pages |> List.scan (fun world page -> Evolve.pageEvents page |> Evolve.fold world) Evolve.empty

                List.zip pages (List.pairwise worlds)
                |> List.choose (fun (page, (before, after)) ->
                    let held world = world.Items.Values |> Seq.filter (fun (item: Item) -> light.IsMatch item.Name && (match item.Holder with HeldBy who -> List.contains who world.Party | _ -> false)) |> Seq.toList
                    let mine = held before @ held after |> List.distinctBy _.Id

                    if mine.IsEmpty then
                        None
                    else
                        let ids = mine |> List.map (fun item -> EntityRef.Item item.Id) |> set
                        let text = sentences page.Beat @ sentences page.Narration

                        Some
                            { Run = run
                              Story = story
                              Page = page.Number
                              Input = page.Input
                              Beat = page.Beat
                              Narration = page.Narration
                              Round = page.Round.IsSome
                              Held = mine |> List.map _.Name
                              Tags = held after |> List.collect (fun item -> item.Tags |> Set.toList |> List.map (fun tag -> $"{item.Name}:{tag}"))
                              Marks =
                                page.Events
                                |> List.choose (function
                                    | TagSet(target, tag) when ids.Contains target -> Some("+" + tag)
                                    | TagRemoved(target, tag) when ids.Contains target -> Some("-" + tag)
                                    | TagSet(EntityRef.Location _, tag) when (words "dark|lit|light|black").IsMatch tag -> Some("place+" + tag)
                                    | _ -> None)
                              Here = after.Locations |> Map.tryFind after.PartyLocation |> Option.map (fun place -> String.Join(",", place.Tags)) |> Option.defaultValue ""
                              Blind = after.Party |> List.exists (fun id -> after.Characters[id].Conditions |> Seq.exists (fun held -> $"%A{held}".Contains "Blinded"))
                              Out = text |> List.filter (fun line -> flame.IsMatch line && dies.IsMatch line)
                              Lit = text |> List.filter (fun line -> flame.IsMatch line && lights.IsMatch line) })
            with error ->
                printfn "cannot replay %s %s: %s" run story error.Message
                []))

let distinct = rows |> List.distinctBy (fun row -> row.Input, row.Beat, row.Narration)
printfn "%d rows, %d distinct pages with a light held, %d off fights, %d stories" rows.Length distinct.Length (distinct |> List.filter (_.Round >> not) |> List.length) (distinct |> List.distinctBy (fun row -> row.Run, row.Story) |> List.length)
printfn "pages with a candidate sentence: %d" (distinct |> List.filter (_.Out.IsEmpty >> not) |> List.length)
printfn "marks on a light: %A" (distinct |> List.collect _.Marks |> List.countBy id |> List.sortByDescending snd |> List.truncate 40)
printfn "tags on a light: %A" (distinct |> List.collect _.Tags |> List.countBy id |> List.sortByDescending snd |> List.truncate 40)
let write name (rows: Row list) = File.WriteAllLines($".run/lights-495/{name}.jsonl", rows |> List.map (fun row -> JsonSerializer.Serialize row))
write "rows" distinct
write "all" rows
