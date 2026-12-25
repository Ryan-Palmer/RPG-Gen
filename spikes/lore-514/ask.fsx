/// #516: what code fetches from the store that lore.fsx makes when a player's line names something. No model.
///   dotnet fsi ask.fsx <store folder> <lines.tsv: line, expected title or -, what the answer is> <now>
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

let mostWords = 90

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

let private hidden = Regex(@"secret|disguis|true (name|identity|nature|form)|in truth|alias|posing|posed|pretend|polymorph|unknown to|unbeknown|covert|\bspy|spied|clone|impersonat|masquerad", RegexOptions.IgnoreCase)
let private openFacts = [ "race"; "occupation"; "home"; "ruler"; "leader"; "type"; "region"; "location"; "base"; "symbol"; "portfolio"; "population"; "races" ]

/// A fact by its plain name. The store numbers rulers by year, and a god's facts by the edition of the rules.
let private fact now (entry: Entry) (name: string) =
    let numbered = entry.Facts |> Map.toList |> List.choose (fun (key, value) -> let hit = Regex.Match(key, "^" + name + @"(\d+)$") in if hit.Success then Some(hit.Groups[1].Value, value) else None)

    let yearOf number = entry.Facts.TryFind(name + "year" + number) |> Option.bind (fun year -> let hit = Regex.Match(year, @"\d{3,4}") in if hit.Success then Some(int hit.Value) else None)

    match numbered |> List.choose (fun (number, value) -> yearOf number |> Option.map (fun year -> year, value)) |> List.filter (fun (year, _) -> year <= now) with
    | [] ->
        entry.Facts.TryFind name
        |> Option.orElse (entry.Facts |> Map.toList |> List.filter (fun (key, _) -> Regex.IsMatch(key, "^" + name + @"\de")) |> List.tryLast |> Option.map snd)
        |> Option.orElse (if name = "ruler" && numbered.Length = 1 then Some(snd numbered.Head) else None)
    | dated -> Some(dated |> List.maxBy fst |> snd)

let fetched now (entry: Entry) =
    let facts =
        openFacts
        |> List.choose (fun name -> fact now entry name |> Option.map (fun value -> name, Regex.Split(value, @"[;,]?\s*\(?formerly").[0]))
        |> List.filter (fun (_, value) -> not (hidden.IsMatch value))
        |> List.choose (fun (name, value) -> timeless now (Regex.Replace(value, @"\s*\([^)]*\d{4}[^)]*\)", "")) |> Option.map (fun said -> name, (said.Split(' ') |> Array.truncate 14 |> String.concat " ").Trim([| ' '; ';'; ',' |])))
        |> List.filter (fun (_, value) -> value <> "")
        |> List.map (fun (name, value) -> $"{name}: {value}")

    let body = entry.Text.Split '\n' |> Array.filter (fun line -> line.Length > 40 && Char.IsLetter line[0]) |> Array.truncate 8 |> List.ofArray
    let head = entry.Title + " (" + entry.Kind + "). " + (if facts.IsEmpty then "" else String.concat "; " facts + ". ")
    let told = body |> List.collect sentences |> List.filter (hidden.IsMatch >> not) |> List.choose (timeless now)

    let rec fill said next =
        match next with
        | first :: rest when wordCount said + wordCount first <= mostWords -> fill (said + first + " ") rest
        | _ -> said

    (fill head told).Trim()

Console.OutputEncoding <- Text.Encoding.UTF8

match fsi.CommandLineArgs |> List.ofArray |> List.tail with
| [ folder; file; now ] ->
    let clock = Diagnostics.Stopwatch.StartNew()
    let all = store folder |> index
    eprintfn "%d names, %.1f s to read" all.Names.Count clock.Elapsed.TotalSeconds

    let results =
        File.ReadAllLines file
        |> List.ofArray
        |> List.map (fun row ->
            let cells = row.Split '\t'
            let watch = Diagnostics.Stopwatch.StartNew()
            let title = named all cells[0]
            let took = watch.Elapsed.TotalMilliseconds
            let text = title |> Option.map (fun title -> fetched (int now) all.Entries[title]) |> Option.defaultValue ""
            printfn "\n%s\n  wanted: %s (%s)\n  found:  %s\n  %s" cells[0] cells[1] cells[2] (defaultArg title "-") text
            cells[1], defaultArg title "-", text, took)

    let real, traps = results |> List.partition (fun (wanted, _, _, _) -> wanted <> "-")
    let right rows = rows |> List.filter (fun (wanted, found, _, _) -> wanted = found) |> List.length
    let longest = results |> List.map (fun (_, _, text, _) -> wordCount text) |> List.max
    let dates = results |> List.filter (fun (_, _, text, _) -> Regex.IsMatch(text, @"\b\d{4}\b|\bDR\b")) |> List.length
    printfn "\nright %d of %d; traps left alone %d of %d; longest %d words; with a date %d; slowest %.1f ms" (right real) real.Length (right traps) traps.Length longest dates (results |> List.map (fun (_, _, _, took) -> took) |> List.max)
| _ -> printfn "<store folder> <lines.tsv> <now>"
