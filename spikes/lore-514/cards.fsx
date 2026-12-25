/// #516, first step on paper: the cards of a region's places, picked by code from the store that lore.fsx makes. No model.
///   dotnet fsi cards.fsx cards <store folder> <region file> [--now year]
///   dotnet fsi cards.fsx sample <store folder> <folder of region files> <how many> <seed>
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

type Entry =
    { Title: string
      Kind: string
      Aliases: string list
      Summary: string
      Facts: Map<string, string>
      Categories: string list
      Links: string list
      Source: string
      Text: string }

type Card = { Name: string; Kind: string; Line: string }

let mostWords = 40
let mostCards = 6

let store (folder: string) =
    Directory.GetFiles(folder, "*.jsonl")
    |> Array.filter (fun file -> not (List.contains (Path.GetFileNameWithoutExtension file) [ "adventure"; "published"; "book" ]))
    |> Array.Parallel.collect File.ReadAllLines
    |> Array.Parallel.map (fun line -> JsonSerializer.Deserialize<Entry> line)

let field (name: string) (element: JsonElement) =
    match element.TryGetProperty name with
    | true, value when value.ValueKind <> JsonValueKind.Null -> Some value
    | _ -> None

let text name element = field name element |> Option.map (_.GetString() >> string)
let rows name element = field name element |> Option.map (fun value -> value.EnumerateArray() |> List.ofSeq) |> Option.defaultValue []

// ---- time: a card says how long ago, never a date

let private ago (now: int) (year: int) =
    match now - year with
    | gap when gap <= 2 -> "lately"
    | gap when gap < 10 -> "a few years ago"
    | gap when gap < 100 -> $"about {int (Math.Round(float gap / 10.0)) * 10} years ago"
    | gap when gap < 1000 -> $"about {int (Math.Round(float gap / 100.0)) * 100} years ago"
    | _ -> "in a far-off age"

let private seldom = RegexOptions.IgnoreCase
/// Taken out: the time around now, and a date that only marks another word ("the war of 1484 DR").
let private around = Regex(@"\s*\(\s*\)|,?\s*\b(?:(?:during|in|of|from|by|around|as of|since|throughout)\s+)?(?:the\s+)?(?:early|mid|late)(?:[ -]to[ -](?:early|mid|late))?[ -]+(?:the\s+)?15th century(?: DR)?|\s+of\s+\d{4} DR", seldom)
let private after = Regex(@"\b(?:some time )?(?:after|since) (\d{4})(?: DR)?\b", seldom)
let private dated = Regex(@"\b(?:(?:in|circa|around|about|by|as of)\s+)?(?:the\s+)?(?:year\s+)?(\d{4})(?: DR)?\b", seldom)

/// None: the sentence is about a time that has not come, or a date is left in it. In doubt it is left out.
let private timeless now (sentence: string) =
    let years = Regex.Matches(sentence, @"\b\d{4}\b") |> Seq.map (fun hit -> int hit.Value) |> List.ofSeq

    if years |> List.exists (fun year -> year > now) || Regex.IsMatch(sentence, @"\b(before|between|until|to|and) (the )?(year )?\d{4}\b|\d{4}s|\b(before|between|until) (the )?((early|mid|late)[ -]+)*(the )?\d+(st|nd|rd|th) centur", seldom) then
        None
    else
        let said = around.Replace(sentence, "").TrimStart([| ','; ' ' |])
        let said = after.Replace(said, "in the last few years")
        let said = dated.Replace(said, fun hit -> ago now (int hit.Groups[1].Value))
        if said = "" || Regex.IsMatch(said, @"\bDR\b|centur|\b\d{4}\b") then None else Some(string (Char.ToUpper said[0]) + said.Substring 1)

let private sentences (paragraph: string) = Regex.Split(paragraph, @"(?<=[a-z\)""][.!?])\s+(?=[A-Z])") |> List.ofArray
let private wordCount (said: string) = said.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length

/// The first sentences that fit in the words that are left. The store tells all as past, and the reader is told so once.
let private line now left (told: string list) =
    let rec fill said next =
        match next with
        | first :: rest when wordCount said + wordCount first <= left -> fill ((said + " " + first).Trim()) rest
        | _ -> said

    told |> List.truncate 4 |> List.choose (timeless now) |> fill ""

// ---- who is there now

let private years (entry: Entry) = Regex.Matches(entry.Text + " " + entry.Summary, @"(\d{4})s? DR|year (\d{4})") |> Seq.map (fun hit -> int (if hit.Groups[1].Success then hit.Groups[1].Value else hit.Groups[2].Value)) |> List.ofSeq
let private yearOf (fact: string) (entry: Entry) = entry.Facts.TryFind fact |> Option.bind (fun value -> let hit = Regex.Match(value, @"-?\d{3,4}") in if hit.Success then Some(int hit.Value) else None)

let private reaches now (entry: Entry) =
    let dead = [ "death"; "destroyed"; "disbanded" ] |> List.choose (fun fact -> yearOf fact entry) |> List.exists (fun year -> year <= now)
    let unborn = [ "dob"; "formed" ] |> List.choose (fun fact -> yearOf fact entry) |> List.exists (fun year -> year > now)
    let gone = Regex.IsMatch(entry.Summary, @"\b(deceased|undead|ghost|former|late (husband|wife|king))\b", RegexOptions.IgnoreCase)
    let near = years entry |> List.exists (fun year -> abs (year - now) <= 8)
    not dead && not unborn && not gone && near

/// The entry's own facts name the place, as one of the values and not inside a longer name.
let private stands (names: Set<string>) (facts: string list) (entry: Entry) =
    facts
    |> List.choose entry.Facts.TryFind
    |> List.exists (fun value -> value.Split([| ';'; ',' |]) |> Array.exists (fun part -> names.Contains(part.Trim())))

let cards (entries: Entry array) now (place: JsonElement) =
    let byTitle title = entries |> Array.tryFind (fun entry -> entry.Title = title)
    let card (entry: Entry) = { Name = entry.Title; Kind = entry.Kind; Line = line now mostWords (sentences entry.Summary) }
    let own = text "Page" place |> Option.bind byTitle

    // Our own words for who they are, so the entry's first sentence would only say it again.
    let known (person: JsonElement) (entry: Entry) =
        let look = [ "sex"; "race" ] |> List.choose entry.Facts.TryFind |> String.concat " " |> _.ToLowerInvariant()
        let role = [ look; text "Role" person |> Option.defaultValue "" ] |> List.filter ((<>) "") |> String.concat ", "
        { Name = entry.Title; Kind = entry.Kind; Line = (role + ". " + line now (mostWords - wordCount role) (sentences entry.Summary |> List.skip 1)).Trim() }

    let named = rows "People" place |> List.choose (fun person -> text "Name" person |> Option.bind byTitle |> Option.map (known person))
    let names = own |> Option.map (fun entry -> Set.ofList (entry.Title :: entry.Aliases)) |> Option.defaultValue Set.empty
    let taken = Set.ofList (named |> List.map _.Name)

    let found kind facts =
        entries
        |> Array.filter (fun entry -> entry.Kind = kind && not (taken.Contains entry.Title) && stands names facts entry && reaches now entry)
        |> Array.sortByDescending _.Text.Length
        |> List.ofArray

    let people = List.truncate 4 (named @ (found "person" [ "home" ] |> List.map card))

    [ yield! own |> Option.map card |> Option.toList
      yield! people
      yield! found "organization" [ "base" ] |> List.truncate 1 |> List.map card
      yield! text "Past" place |> Option.map (fun past -> { Name = "Past"; Kind = "history"; Line = line now mostWords (sentences past) }) |> Option.toList ]
    |> List.filter (fun card -> card.Line <> "")
    |> List.truncate mostCards

let options = JsonDocumentOptions()
let load (file: string) = JsonDocument.Parse(File.ReadAllText file, options).RootElement
let args = fsi.CommandLineArgs |> List.ofArray |> List.tail
Console.OutputEncoding <- Text.Encoding.UTF8

match args with
| "cards" :: folder :: file :: rest ->
    let region = load file
    let now = match rest with [ "--now"; year ] -> int year | _ -> region.GetProperty("Year").GetInt32()
    let entries = store folder
    let all = rows "Places" region |> List.map (fun place -> (text "Name" place).Value, cards entries now place)

    printfn "Every card is told as past, but holds now."

    for name, made in all do
        printfn "\n## %s" name
        made |> List.iteri (fun index card -> printfn "%d. [%s] %s: %s" (index + 1) card.Kind card.Name card.Line)

    let every = all |> List.collect snd
    let tokens = all |> List.map (fun (_, made) -> (made |> List.sumBy (fun card -> card.Name.Length + card.Kind.Length + card.Line.Length + 8)) / 4)
    eprintfn "%d places, %d cards; longest %d words; most cards %d; most tokens %d, middle %d; with a date %d" all.Length every.Length (every |> List.map (_.Line >> wordCount) |> List.max) (all |> List.map (snd >> _.Length) |> List.max) (List.max tokens) (tokens |> List.sort |> List.item (tokens.Length / 2)) (every |> List.filter (fun card -> Regex.IsMatch(card.Line, @"\b\d{4}\b|\bDR\b")) |> List.length)
| [ "sample"; folder; files; count; seed ] ->
    let entries = store folder |> Array.map (fun entry -> entry.Title, entry) |> Map.ofArray

    let pointed =
        Directory.GetFiles(files, "*.json")
        |> Array.sort
        |> List.ofArray
        |> List.collect (fun file -> rows "Places" (load file) |> List.collect (fun place -> [ "Page"; "Near" ] |> List.choose (fun kind -> text kind place |> Option.map (fun title -> file, place, kind, title))))

    let dice = Random(int seed)

    printfn "%d places have a pointer" pointed.Length

    for file, place, kind, title in pointed |> List.sortBy (fun _ -> dice.Next()) |> List.truncate (int count) do
        printfn "\n%s | %s | %s: %s\n  file:  %s\n  entry: %s" (Path.GetFileNameWithoutExtension file) (text "Name" place).Value kind title (text "See" place).Value (let said = entries[title].Summary in said.Substring(0, min 260 said.Length))
| _ -> printfn "cards <store folder> <region file> [--now year] | sample <store folder> <folder of region files> <how many> <seed>"
