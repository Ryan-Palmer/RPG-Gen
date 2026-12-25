/// #516: what code fetches when a player's line names something of a known world: only what cannot hold a secret
/// (docs/design/lore-in-play.md, the second design). No model.
///   dotnet fsi ask.fsx <store folder> <regions folder> <lines.tsv: line, expected title or -, what the answer is> <now> [cards.jsonl]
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

let store (folder: string) =
    Directory.GetFiles(folder, "*.jsonl")
    |> Array.filter (fun file -> not (List.contains (Path.GetFileNameWithoutExtension file) [ "adventure"; "published"; "book" ]))
    |> Array.Parallel.collect File.ReadAllLines
    |> Array.Parallel.map (fun line -> JsonSerializer.Deserialize<Entry> line)

// ---- time: it says how long ago, never a date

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

// ---- the name in the line

type Index =
    { Names: Map<string, string list>
      /// Words that stand in small letters in the store's own text.
      Plain: Set<string>
      Longest: int
      Entries: Map<string, Entry> }

let private wordsOf (said: string) = Regex.Matches(said, @"[\p{L}\d]+(?:['-][\p{L}\d]+)*")
let private key (said: string) = wordsOf said |> Seq.map (fun word -> Regex.Replace(word.Value.ToLowerInvariant(), "'s$", "")) |> String.concat " "

let index (entries: Entry array) =
    let plain =
        entries
        |> Array.Parallel.collect (fun entry -> Regex.Matches(entry.Text, @"(?<![\p{L}'-])\p{Ll}{2,}(?![\p{L}'])") |> Seq.map _.Value |> Seq.distinct |> Array.ofSeq)
        |> Array.countBy id
        |> Array.filter (fun (_, entries) -> entries >= 5)
        |> Array.map fst
        |> Set.ofArray

    // An exact title first; a name that several entries share is nobody's.
    let titles = entries |> Array.map (fun entry -> key entry.Title, entry.Title) |> Map.ofArray
    let others = entries |> Array.collect (fun entry -> [| yield! entry.Aliases; Regex.Replace(entry.Title, @" \(.*\)$", "") |] |> Array.map (fun name -> key name, entry.Title)) |> Array.distinct |> Array.groupBy fst |> Array.map (fun (name, all) -> name, all |> Array.map snd |> List.ofArray) |> Map.ofArray
    let names = titles |> Map.fold (fun all name title -> Map.add name [ title ] all) others |> Map.remove ""

    { Names = names
      Plain = plain
      Longest = names.Keys |> Seq.map (fun name -> name.Split(' ').Length) |> Seq.max |> min 7
      Entries = entries |> Array.map (fun entry -> entry.Title, entry) |> Map.ofArray }

/// The entry that the line names: the longest name, then the first. None in doubt.
let named (index: Index) (line: string) =
    let words = wordsOf line |> Array.ofSeq
    let opens (word: Match) = Regex.IsMatch(line.Substring(0, word.Index), @"(^|[.!?""])\s*$")

    seq {
        for length in min index.Longest words.Length .. -1 .. 1 do
            for start in 0 .. words.Length - length do
                let part = words[start .. start + length - 1]
                let name = part |> Array.map _.Value |> String.concat " " |> key
                let ordinary = name.Split ' ' |> Array.forall index.Plain.Contains
                let written = part |> Array.forall (fun word -> Char.IsUpper word.Value[0] || List.contains word.Value [ "of"; "the"; "and" ]) && not (opens part[0])

                match index.Names.TryFind name with
                | Some [ title ] when not ordinary || written -> title
                | _ -> ()
    }
    |> Seq.tryHead

// ---- what is fetched

let private hidden = Regex(@"secret|hidden|hideout|hid\b|disguis|true (name|identity|nature|form)|in truth|alias|posing|posed|pretend|polymorph|unknown|unbeknown|covert|\bspy|spied|clone|impersonat|masquerad|conceal|illusion|front for|conspir|\bcults?\b|lair\b|smuggl|rumou?r", RegexOptions.IgnoreCase)
/// A sentence that cannot stand alone.
let private leans = Regex(@"^(This|These|Those|Both|They|Such|Prior|Following|After|As|However|But|Another|Also|He|She|His|Her|Other|Likewise|In addition)\b")
let private more = "There is more to learn."

/// Words that name a person or a group of the store.
let private namesSomebody (somebody: Set<string>) (sentence: string) =
    let words = wordsOf sentence |> Seq.map _.Value |> Array.ofSeq

    seq {
        for start in 0 .. words.Length - 1 do
            if Char.IsUpper((words[start])[0]) then
                for length in 1 .. min 5 (words.Length - start) -> words[start .. start + length - 1] |> String.concat " " |> key
    }
    |> Seq.exists somebody.Contains

/// The whole names of people and groups, and the family names and first names of people. Not a name that is a plain word.
let somebodies (index: Index) =
    index.Entries.Values
    |> Seq.filter (fun entry -> List.contains entry.Kind [ "person"; "organization" ])
    |> Seq.collect (fun entry -> seq { yield key entry.Title; yield! entry.Aliases |> Seq.map key; if entry.Kind = "person" then yield! (key entry.Title).Split ' ' })
    |> Seq.filter (fun name -> name.Length > 2 && not (name.Split ' ' |> Array.forall index.Plain.Contains))
    |> Set.ofSeq

let private newest (entry: Entry) (name: string) =
    entry.Facts |> Map.toList |> List.filter (fun (key, _) -> Regex.IsMatch(key, "^" + name + @"(\de)?$")) |> List.tryLast |> Option.map snd

/// The sections that tell of a place's look and land.
let private seenAs = set [ "description"; "geography"; "atmosphere"; "geographical features"; "structure" ]

let private looks (entry: Entry) =
    (("", []), entry.Text.Split '\n')
    ||> Array.fold (fun (section, kept) line ->
        let head = Regex.Match(line, @"^#+\s*(.*)$")

        if head.Success then head.Groups[1].Value.Trim().ToLowerInvariant(), kept
        elif seenAs.Contains section && line.Length > 40 && Char.IsLetter line[0] then section, line :: kept
        else section, kept)
    |> snd
    |> List.rev

/// "Cormyr was a kingdom in ...": a kingdom.
let private kindOf (entry: Entry) =
    entry.Facts.TryFind "type"
    |> Option.orElse (let hit = Regex.Match(entry.Summary, @"\b(?:was|is|were|are) (?:an?|the) ((?:[a-z-]+ ){0,3}[a-z-]+)") in if hit.Success then Some(Regex.Split(hit.Groups[1].Value, @" (?:in|on|of|at|that|which|located|found|to|and|by|with|near)\b").[0]) else None)

/// What the region files say openly: title, then the line.
let peopleOf (folder: string) =
    Directory.GetFiles(folder, "*.json")
    |> Array.sort
    |> Array.collect (fun file ->
        let region = JsonDocument.Parse(File.ReadAllText file).RootElement
        let word (name: string) (node: JsonElement) = match node.TryGetProperty name with | true, value when value.ValueKind = JsonValueKind.String -> value.GetString() | _ -> ""
        let list (name: string) (node: JsonElement) = match node.TryGetProperty name with | true, value -> List.ofSeq (value.EnumerateArray()) | _ -> []

        [| for where in region :: list "Places" region do
               for person in list "People" where do
                   let at = if word "Id" where <> "" then word "Name" region else word "Name" where + ", " + word "Name" region
                   let race = match word "Race" person with "" -> "" | race -> race + ", "
                   let title = match word "Page" person with "" -> word "Name" person | page -> page
                   title, $"""{word "Name" person}: {race}{word "Role" person}. Found at: {at}. {more}""" |])
    |> Map.ofArray

/// Only what cannot hold a secret. "" where the kind of thing has no open field.
let fetched now (people: Map<string, string>) (somebody: Set<string>) (entry: Entry) =
    let name = Regex.Replace(entry.Title, @" \(.*\)$", "")
    let clean (value: string) = Regex.Replace(value, @"\s*\([^)]*\)", "") |> timeless now |> Option.filter (hidden.IsMatch >> not) |> Option.map (fun said -> (said.Split(' ') |> Array.truncate 14 |> String.concat " ").Trim([| ' '; ';'; ','; '.' |]))
    let line label value = value |> Option.bind clean |> Option.filter (fun said -> said <> "") |> Option.map (fun said -> $"{label}: {said}.") |> Option.toList

    match entry.Kind with
    | "person" -> people.TryFind entry.Title |> Option.defaultValue $"{name}: a person. {more}"
    | "deity" -> String.concat " " [ yield $"{name}: a god."; yield! line "God of" (newest entry "portfolio"); yield! line "Sign" (newest entry "symbol"); yield more ]
    | "place" when kindOf entry |> Option.exists hidden.IsMatch -> ""
    | "place" ->
        let facts = [ yield! line "Kind" (kindOf entry); yield! line "Lies in" (newest entry "location" |> Option.orElse (newest entry "region")); yield! line "Made or sold there" (newest entry "exports" |> Option.orElse (newest entry "services")) ]
        let seen = looks entry |> List.collect sentences |> List.filter (fun one -> not (leans.IsMatch one || hidden.IsMatch one || namesSomebody somebody one)) |> List.choose (timeless now) |> List.filter (fun one -> wordCount one <= 30) |> List.truncate 2
        let head = String.concat " " ($"{name}." :: facts)
        let told = (head, seen) ||> List.fold (fun said one -> if wordCount said + wordCount one <= 55 then said + " " + one else said)
        told + " " + more
    | _ -> ""

Console.OutputEncoding <- Text.Encoding.UTF8

match fsi.CommandLineArgs |> List.ofArray |> List.tail with
| folder :: regions :: file :: now :: out ->
    let clock = Diagnostics.Stopwatch.StartNew()
    let all = store folder |> index
    eprintfn "%d names, %.1f s to read" all.Names.Count clock.Elapsed.TotalSeconds

    let people = peopleOf regions
    let somebody = somebodies all

    let results =
        File.ReadAllLines file
        |> List.ofArray
        |> List.map (fun row ->
            let cells = row.Split '\t'
            let watch = Diagnostics.Stopwatch.StartNew()
            let title = named all cells[0]
            let took = watch.Elapsed.TotalMilliseconds
            let text = title |> Option.map (fun title -> fetched (int now) people somebody all.Entries[title]) |> Option.defaultValue ""
            printfn "\n%s\n  wanted: %s (%s)\n  found:  %s\n  %s" cells[0] cells[1] cells[2] (defaultArg title "-") text
            for path in out do File.AppendAllText(path, JsonSerializer.Serialize {| Asked = cells[0]; Title = cells[1]; Found = defaultArg title "-"; Card = text |} + "\n")
            cells[1], defaultArg title "-", text, took)

    let real, traps = results |> List.partition (fun (wanted, _, _, _) -> wanted <> "-")
    let right rows = rows |> List.filter (fun (wanted, found, _, _) -> wanted = found) |> List.length
    let longest = results |> List.map (fun (_, _, text, _) -> wordCount text) |> List.max
    let dates = results |> List.filter (fun (_, _, text, _) -> Regex.IsMatch(text, @"\b\d{3,4}\b|\bDR\b|centur|\b(Hammer|Alturiak|Ches|Tarsakh|Mirtul|Kythorn|Flamerule|Eleasis|Eleint|Marpenoth|Uktar|Nightal)\b")) |> List.length
    printfn "\nright %d of %d; traps left alone %d of %d; longest %d words; with a date %d; slowest %.1f ms" (right real) real.Length (right traps) traps.Length longest dates (results |> List.map (fun (_, _, _, took) -> took) |> List.max)
| _ -> printfn "<store folder> <regions folder> <lines.tsv> <now> [cards.jsonl]"
