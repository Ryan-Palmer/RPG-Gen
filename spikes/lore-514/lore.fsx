/// A searchable store of a wiki's own backup (#514). The backup and all that is made from it stay in a folder that git ignores.
///   dotnet fsi lore.fsx build <dump.xml> <folder> <address of the wiki's pages>
///   dotnet fsi lore.fsx find <folder> <words> [--kind person,place] [--in <word in its facts or categories>] [--take 20]
///   dotnet fsi lore.fsx show <folder> <title> [--links]
open System
open System.IO
open System.Text
open System.Text.Encodings.Web
open System.Text.Json
open System.Text.RegularExpressions
open System.Xml
open System.Xml.Linq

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

let options = JsonSerializerOptions(Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping)

// ---- wiki text to plain text

let private once pattern = Regex(pattern, RegexOptions.Compiled ||| RegexOptions.Singleline ||| RegexOptions.IgnoreCase)
let private comments = once @"<!--.*?-->"
let private refs = once @"<ref[^>]*/>|<ref[^>]*>.*?</ref>|<gallery.*?</gallery>|<math.*?</math>"
let private breaks = once @"<br\s*/?>"
let private tags = once @"</?[a-z][^<>]*>"
let private link = once @"\[\[([^\[\]]*)\]\]"
let private template = once @"\{\{([^{}]*)\}\}"
let private table = once @"\{\|((?!\{\|).)*?\|\}"
let private external = once @"\[https?://\S+\s*([^\]]*)\]"
let private gaps = once @"[ \t\u00a0]+"
let private heading = Regex(@"^(=+)\s*(.*?)\s*=+\s*$", RegexOptions.Compiled ||| RegexOptions.Multiline)
let private emptySections = Regex(@"^(#+) [^\n]*\n\s*(?=^(?!\1#)#+ |\z)", RegexOptions.Compiled ||| RegexOptions.Multiline)
let private unwantedLinks = once @"^:?(file|image|category|[a-z]{2,3}(-[a-z]+)?):"

/// A fact box, by the name of its template, and the kind of thing that has one.
let private boxes =
    [ "person", [ "person" ]
      "place", [ "location"; "building"; "road"; "body of water"; "mountain"; "plane"; "celestial body"; "state"; "dungeon" ]
      "creature", [ "creature"; "ethnicity" ]
      "organization", [ "organization" ]
      "deity", [ "deity" ]
      "magic", [ "spell"; "psionic power"; "channel divinity" ]
      "item", [ "item"; "bgitem"; "substance"; "ship"; "game" ]
      "nature", [ "plant"; "fungus"; "disease" ]
      "history", [ "event"; "conflict"; "yearbox" ]
      "culture", [ "language"; "class" ]
      "book", [ "bookiu" ]
      "published", [ "book"; "comic"; "computer game"; "organized play"; "adventurers league"; "real-world person"; "dragon magazine"; "dungeon magazine"; "polyhedron magazine"; "dragon+" ] ]
    |> List.collect (fun (kind, names) -> names |> List.map (fun name -> (name, kind)))
    |> Map.ofList

let rec private untilSame (step: string -> string) (text: string) =
    let next = step text
    if next = text then text else untilSame step next

/// The text before a sign.
let private before (sign: char) (text: string) =
    let parts = text.Split(sign)
    parts[0].Trim()

let private beforeBar = before '|'

let private linkText (body: string) =
    if unwantedLinks.IsMatch body then "" else body.Substring(body.LastIndexOf("|") + 1)

/// What a template says in the running text. Most say nothing that we need.
let private inlined (body: string) =
    let parts = body.Split '|' |> Array.map (fun part -> part.Trim()) |> List.ofArray
    let given = parts.Tail |> List.filter (fun part -> not (Regex.IsMatch(part, @"^[\w .-]+=")))

    match parts.Head.ToLowerInvariant(), given with
    | "yearlinkname", year :: _ -> $"year {year} DR"
    | ("yearlink" | "yearlinkconvert"), year :: _ -> year + " DR"
    | ("si" | "siadj" | "sispeed" | "siarea"), number :: unit :: _ -> $"{number} {unit}"
    | "sirange", low :: high :: unit :: _ -> $"{low} to {high} {unit}"
    | "former", _ -> "(formerly)"
    | ("small" | "smallcaps" | "main" | "block indent"), text :: _ when parts.Head.ToLowerInvariant() <> "main" -> text
    | ("quote" | "fq"), text :: said -> "\"" + text + "\"" + (said |> List.tryHead |> Option.map (fun by -> " (" + by + ")") |> Option.defaultValue "")
    | "frac", [ top; under ] -> $"{top}/{under}"
    | ("th" | "st" | "nd" | "rd"), _ -> parts.Head.ToLowerInvariant()
    | "roll of years", year :: name :: _ -> $"\n{year} DR was the Year of {name}.\n"
    | name, _ when name.StartsWith "yearbox/" -> "\n\n## " + name.Substring(8).Replace("in-", "") + "\n" + String.concat "\n" (parts.Tail |> List.map (fun part -> Regex.Replace(part, @"^[\w .-]+=\s*", "")))
    | _ -> ""

let private factsOf (body: string) =
    body.Split '|'
    |> Array.skip 1
    |> Array.choose (fun part ->
        match part.IndexOf '=' with
        | -1 -> None
        | at -> Some(part.Substring(0, at).Trim(), gaps.Replace(part.Substring(at + 1).Replace("\n", " "), " ").Trim([| ' '; ';' |])))
    |> Array.filter (fun (name, value) ->
        value <> "" && value <> "yes" && name <> "" && not (Regex.IsMatch(name, @"refs?$|^image|^caption|^use|^isbn|^cite|roll20|ean-upc|booksamill", RegexOptions.IgnoreCase)))
    |> Array.distinctBy fst
    |> Map.ofArray

let private tidy (text: string) =
    let text = external.Replace(text, "$1")
    let text = tags.Replace(text, "").Replace("'''''", "").Replace("'''", "").Replace("''", "")
    let text = gaps.Replace(Net.WebUtility.HtmlDecode text, " ")
    let text = heading.Replace(text, fun found -> String('#', found.Groups[1].Length) + " " + found.Groups[2].Value)
    let text = Regex.Replace(text, @" *\n *", "\n")
    let text = Regex.Replace(text, @"\n{3,}", "\n\n").Trim()
    (untilSame (fun part -> emptySections.Replace(part, "")) (text + "\n")).Trim()

let private firstParagraph (text: string) =
    text.Split "\n"
    |> Array.tryFind (fun line -> line.Length > 40 && not (line.StartsWith '#' || line.StartsWith '"' || line.StartsWith '*' || line.StartsWith ':' || line.StartsWith '|'))
    |> Option.orElse (text.Split "\n" |> Array.tryFind (fun line -> line <> "" && not (line.StartsWith '#')))
    |> Option.defaultValue ""

type private Page = { Name: string; Raw: string; Redirect: string option }

let private pages (dump: string) =
    seq {
        use reader = XmlReader.Create dump
        reader.MoveToContent() |> ignore

        while reader.ReadToFollowing "page" do
            use inner = reader.ReadSubtree()
            let page = XElement.Load inner
            let space = page.Name.Namespace
            let text (parent: XElement) (name: string) = parent.Element(space + name) |> Option.ofObj |> Option.map _.Value |> Option.defaultValue ""

            if text page "ns" = "0" then
                { Name = text page "title"
                  Raw = text (page.Element(space + "revision")) "text"
                  Redirect = page.Element(space + "redirect") |> Option.ofObj |> Option.map (fun found -> found.Attribute(XName.Get "title").Value) }
    }

let private entryOf (address: string) (aliases: Map<string, string list>) (page: Page) =
    let raw = refs.Replace(comments.Replace(page.Raw, ""), "")
    let found = link.Matches raw |> Seq.map (fun hit -> hit.Groups[1].Value) |> List.ofSeq
    let categories = found |> List.filter (fun body -> body.StartsWith "Category:") |> List.map (fun body -> beforeBar (body.Substring 9)) |> List.distinct
    let links = found |> List.filter (unwantedLinks.IsMatch >> not) |> List.map (beforeBar >> before '#') |> List.filter ((<>) "") |> List.distinct
    let flat = untilSame (fun text -> link.Replace(text, fun found -> linkText found.Groups[1].Value)) (breaks.Replace(raw, "; "))

    // Templates from the inside out. A fact box is taken out as its own part, marked by a rare sign.
    let mark = "\u0001"

    let step (text: string) =
        template.Replace(text, fun found ->
            let body = found.Groups[1].Value
            let name = (beforeBar body).ToLowerInvariant()
            if boxes.ContainsKey name then mark + body.Replace("{", "").Replace("}", "") + mark else inlined body)

    let parts = (untilSame step flat).Split mark
    let boxed = parts |> Array.indexed |> Array.filter (fun (index, _) -> index % 2 = 1) |> Array.map snd
    let text = parts |> Array.indexed |> Array.filter (fun (index, _) -> index % 2 = 0) |> Array.map snd |> String.concat "\n" |> fun text -> tidy (untilSame (fun part -> table.Replace(part, "")) text)
    let has (pattern: string) = categories |> List.exists (fun category -> Regex.IsMatch(category, pattern, RegexOptions.IgnoreCase))

    let kind =
        if has @"\badventures$|^adventures$" then "adventure"
        elif has "disambiguation" || Regex.IsMatch(page.Raw, @"\{\{disambig", RegexOptions.IgnoreCase) then "disambiguation"
        else
            boxed
            |> Array.tryHead
            |> Option.bind (fun body -> boxes.TryFind((beforeBar body).ToLowerInvariant()))
            |> Option.defaultWith (fun () ->
                if has "^(inhabitants|members)" then "person"
                elif has "^(locations|settlements)" then "place"
                elif has "^(items|food)" then "item"
                elif has "^organi[sz]ations" then "organization"
                elif has "(publications|magazine|sourcebooks|novel|short stories|index|^published|video games|^works by|^imagemaps|portals|^lists)" then "published"
                elif has "^(history|battles|wars|year|events|chronology)" then "history"
                elif has "^(magic|rituals|schools|spheres|deity domains|psionic)" then "magic"
                elif has "^(titles|dictionaries|games|martial arts|holidays|family trees)" then "culture"
                else "other")

    { Title = page.Name
      Kind = kind
      Aliases = aliases.TryFind page.Name |> Option.defaultValue []
      Summary = firstParagraph text
      Facts = boxed |> Array.tryHead |> Option.map factsOf |> Option.defaultValue Map.empty |> Map.map (fun _ value -> (tidy value).Trim([| ' '; ';' |]))
      Categories = categories
      Links = links
      Source = address.TrimEnd '/' + "/" + page.Name.Replace(' ', '_')
      Text = text }

let build (dump: string) (folder: string) (address: string) =
    let clock = Diagnostics.Stopwatch.StartNew()
    let redirects, whole = pages dump |> List.ofSeq |> List.partition _.Redirect.IsSome
    let aliases = redirects |> List.groupBy _.Redirect.Value |> List.map (fun (target, from) -> before '#' target, from |> List.map _.Name) |> List.groupBy fst |> List.map (fun (target, all) -> target, all |> List.collect snd) |> Map.ofList
    let entries = whole |> Array.ofList |> Array.Parallel.map (entryOf address aliases) |> Array.filter (fun entry -> entry.Kind <> "disambiguation")
    Directory.CreateDirectory folder |> ignore

    for kind, all in entries |> Array.groupBy _.Kind |> Array.sortByDescending (snd >> _.Length) do
        File.WriteAllLines(Path.Combine(folder, kind + ".jsonl"), all |> Array.sortBy _.Title |> Array.Parallel.map (fun entry -> JsonSerializer.Serialize(entry, options)))
        printfn "%-14s %6d, no summary %5d, no facts %5d" kind all.Length (all |> Array.filter (fun entry -> entry.Summary = "") |> Array.length) (all |> Array.filter _.Facts.IsEmpty |> Array.length)

    printfn "%d pages, %d redirects, %d entries, %.0f s" whole.Length redirects.Length entries.Length clock.Elapsed.TotalSeconds

// ---- search

let private read (folder: string) (kinds: string list) (wanted: string -> bool) =
    Directory.GetFiles(folder, "*.jsonl")
    |> Array.filter (fun file -> kinds.IsEmpty || List.contains (Path.GetFileNameWithoutExtension file) kinds)
    |> Array.Parallel.collect (File.ReadAllLines >> Array.filter wanted)
    |> Array.Parallel.map (fun line -> JsonSerializer.Deserialize<Entry>(line, options))

/// A word from its start: "ice" is in "icy ice", not in "spice".
let private tells (word: string) (text: string) = Regex.IsMatch(text, @"\b" + Regex.Escape word, RegexOptions.IgnoreCase)

let private holds (part: string) (text: string) = text.Contains(part, StringComparison.OrdinalIgnoreCase)

let private count (word: string) (text: string) = Regex.Count(text, @"\b" + Regex.Escape word, RegexOptions.IgnoreCase)

let private score (words: string list) (entry: Entry) =
    let names = entry.Title :: entry.Aliases
    let phrase = String.concat " " words

    let each word =
        (if names |> List.exists (tells word) then 20 else 0)
        + 5 * min 2 (count word entry.Summary)
        + 3 * (if entry.Facts.Values |> Seq.exists (tells word) then 1 else 0)
        + 3 * (if entry.Categories |> List.exists (tells word) then 1 else 0)
        + min 6 (count word entry.Text)

    (if names |> List.exists (fun name -> name.Equals(phrase, StringComparison.OrdinalIgnoreCase)) then 200 else 0) + (words |> List.sumBy each)

let find folder (words: string list) kinds within take =
    let hits =
        read folder kinds (fun line -> words |> List.forall (fun word -> holds word line))
        |> Array.Parallel.filter (fun entry ->
            let said = Seq.concat [ Seq.ofList (entry.Title :: entry.Aliases); entry.Facts.Values; Seq.ofList entry.Categories; Seq.singleton entry.Text ] |> String.concat "\n"
            words |> List.forall (fun word -> tells word said))
        |> Array.filter (fun entry -> within |> List.forall (fun word -> Seq.append entry.Facts.Values entry.Categories |> Seq.exists (holds word)))
        |> Array.sortByDescending (score words)

    printfn "%d found: %s" hits.Length (hits |> Array.countBy _.Kind |> Array.map (fun (kind, number) -> $"{kind} {number}") |> String.concat ", ")

    for entry in Array.truncate take hits do
        printfn "\n%s [%s]\n  %s" entry.Title entry.Kind (if entry.Summary.Length > 260 then entry.Summary.Substring(0, 260) + "..." else entry.Summary)

let show folder (title: string) links =
    let named (entry: Entry) = entry.Title :: entry.Aliases |> List.exists (fun name -> name.Equals(title, StringComparison.OrdinalIgnoreCase))

    match read folder [] (holds (JsonSerializer.Serialize(title, options).Trim '"')) |> Array.filter named |> Array.sortByDescending (fun entry -> entry.Title.Equals(title, StringComparison.OrdinalIgnoreCase)) |> Array.tryHead with
    | None -> printfn "No entry is called %s." title
    | Some entry ->
        printfn "%s [%s] %s\nalso: %s\n" entry.Title entry.Kind entry.Source (String.concat ", " entry.Aliases)
        entry.Facts |> Map.iter (printfn "  %s: %s")
        printfn "\n%s\n\ncategories: %s" entry.Text (String.concat ", " entry.Categories)
        if links then printfn "links: %s" (String.concat ", " entry.Links)

let private flag name (args: string list) = args |> List.pairwise |> List.tryPick (fun (one, next) -> if one = name then Some next else None)
let private listed name args = flag name args |> Option.map (fun (value: string) -> value.Split ',' |> List.ofArray) |> Option.defaultValue []

Console.OutputEncoding <- Encoding.UTF8

match fsi.CommandLineArgs |> List.ofArray |> List.tail with
| [ "build"; dump; folder; address ] -> build dump folder address
| "find" :: folder :: words :: rest -> find folder (words.Split(' ', StringSplitOptions.RemoveEmptyEntries) |> List.ofArray) (listed "--kind" rest) (listed "--in" rest) (flag "--take" rest |> Option.map int |> Option.defaultValue 20)
| "show" :: folder :: title :: rest -> show folder title (List.contains "--links" rest)
| _ -> printfn "build <dump.xml> <folder> <address> | find <folder> <words> [--kind a,b] [--in word] [--take n] | show <folder> <title> [--links]"
