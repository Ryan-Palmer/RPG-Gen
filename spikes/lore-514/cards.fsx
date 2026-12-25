/// #516: finding the entry that a player's line names, and what of it may be passed on (docs/design/lore-in-play.md, the
/// second design). Loaded by ask.fsx and known.fsx.
module Cards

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
let wordCount (said: string) = said.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length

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
/// Ends every card, so that it gives nothing away.
let private more = "So travellers tell it; things may have changed since, and there is more to learn."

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
    |> Option.orElse (let hit = Regex.Match(entry.Summary, @"\b(?:was|is|were|are) (?:an?|the) ((?:[a-z-]+ ){0,3}[a-z-]+)") in if hit.Success then Some(Regex.Split(hit.Groups[1].Value, @" (?:in|on|of|at|that|which|located|found|founded|from|to|and|by|with|near)\b").[0]) else None)

/// A place that had ended by now.
let private gone now (entry: Entry) =
    let ended =
        [ "end date"; "destroyed"; "disbanded" ]
        |> List.choose entry.Facts.TryFind
        |> List.exists (fun date -> let hit = Regex.Match(date, @"-?\d+") in hit.Success && int hit.Value <= now)

    ended || List.contains "Former countries" entry.Categories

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
                   title, [ $"""{word "Name" person}: {race}{word "Role" person}."""; $"Found at: {at}." ] |])
    |> Map.ofArray

/// One thing that may be passed on, and the sentence before it.
type Item = { Said: string; Before: string }

let withBefore (said: string list) =
    said |> List.mapi (fun index one -> { Said = one; Before = (if index = 0 then "" else said[index - 1]) })

let bare (entry: Entry) = Regex.Replace(entry.Title, @" \(.*\)$", "")

let private fact now (limit: int) (value: string) =
    Regex.Replace(value, @"\s*\([^)]*\)", "") |> timeless now |> Option.map (fun said -> (said.Split(' ') |> Array.truncate limit |> String.concat " ").Trim([| ' '; ';'; ','; '.' |])) |> Option.filter ((<>) "")

/// A: only what cannot hold a secret. Empty where the kind of thing has no open field.
let openItems now (people: Map<string, string list>) (somebody: Set<string>) (entry: Entry) : string list =
    let name = bare entry
    let line label value = value |> Option.bind (fact now 14) |> Option.filter (hidden.IsMatch >> not) |> Option.map (fun said -> $"{label}: {said}.") |> Option.toList

    match entry.Kind with
    | "person" -> people.TryFind entry.Title |> Option.defaultValue [ $"{name}: a person." ]
    | "deity" -> [ yield (if entry.Categories |> List.exists (fun category -> category.Contains "deit" || category.Contains "Deit") then $"{name}: a god." else $"{name}."); yield! line "God of" (newest entry "portfolio"); yield! line "Sign" (newest entry "symbol") ]
    | "place" when kindOf entry |> Option.exists hidden.IsMatch -> []
    | "place" ->
        [ yield (if gone now entry then $"{name}, of old times. It is gone now." else $"{name}.")
          yield! line "Kind" (kindOf entry)
          yield! line (if gone now entry then "It lay in" else "Lies in") (newest entry "location" |> Option.orElse (newest entry "region"))
          if not (gone now entry) then
           yield! line "Made or sold there" (newest entry "exports" |> Option.orElse (newest entry "services"))
           yield! looks entry |> List.collect sentences |> List.filter (fun one -> not (leans.IsMatch one || hidden.IsMatch one || namesSomebody somebody one)) |> List.choose (timeless now) |> List.filter (fun one -> wordCount one <= 30) |> List.truncate 2 ]
    | _ -> []

/// A numbered fact ("ruler3"): the last one whose year has come.
let private numbered now (entry: Entry) (name: string) =
    entry.Facts
    |> Map.toList
    |> List.choose (fun (key, value) ->
        let hit = Regex.Match(key, "^" + name + @"(\d+)$")
        let year = if hit.Success then entry.Facts.TryFind(name + "year" + hit.Groups[1].Value) |> Option.map (fun year -> Regex.Match(year, @"\d{3,4}")) else None
        year |> Option.filter _.Success |> Option.map (fun year -> int year.Value, value) |> Option.filter (fun (year, _) -> year <= now))
    |> List.sortBy fst
    |> List.tryLast
    |> Option.map snd

/// B: the entry's plain facts and its first eight sentences, with no rule on fields.
let allItems now (entry: Entry) : string list =
    let name = bare entry
    let line label value = value |> Option.bind (fact now 14) |> Option.map (fun said -> $"{name}. {label}: {said}.") |> Option.toList

    [ if gone now entry then yield $"{name} is of old times, and gone now."
      yield! line "Kind" (if entry.Kind = "person" then None else kindOf entry)
      yield! line "People" (entry.Facts.TryFind "race")
      yield! line "Work" (entry.Facts.TryFind "occupation")
      yield! line "Home" (entry.Facts.TryFind "home")
      yield! line "Lies in" (newest entry "location" |> Option.orElse (newest entry "region"))
      yield! line "Made or sold there" (newest entry "exports" |> Option.orElse (newest entry "services"))
      yield! line "Ruled by" (numbered now entry "ruler" |> Option.orElse (entry.Facts.TryFind "ruler"))
      yield! line "Led by" (numbered now entry "leader" |> Option.orElse (entry.Facts.TryFind "leader"))
      yield! line "God of" (newest entry "portfolio")
      yield! line "Sign" (newest entry "symbol")
      yield! entry.Text.Split '\n' |> Array.filter (fun line -> line.Length > 40 && Char.IsLetter line[0]) |> List.ofArray |> List.collect sentences |> List.choose (timeless now) |> List.truncate 8 ]

/// The items in their order while they fit, and the words that end every card.
let card (most: int) (items: string list) =
    match items with
    | [] -> ""
    | _ -> ((("", items) ||> List.fold (fun said one -> if wordCount said + wordCount one <= most then said + " " + one else said)) + " " + more).Trim()

/// What the story hides or has changed, by the names in it: a sentence that holds one, or a longer word of one, is dropped.
let touches (names: string list) (said: string) =
    let words = wordsOf said |> Seq.map (_.Value >> key) |> Set.ofSeq

    names
    |> List.exists (fun name ->
        (" " + key said + " ").Contains(" " + key name + " ")
        || wordsOf name |> Seq.exists (fun word -> Char.IsUpper word.Value[0] && word.Value.Length >= 4 && words.Contains(key word.Value)))
