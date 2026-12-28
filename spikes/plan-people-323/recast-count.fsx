// Could code give a planned person other pronouns and another name after the plan is written (#323)? No model. Over every different plan of
// saved runs: what in the plan's words ties each unmet person to a he or a she.
// Run: dotnet fsi spikes/plan-people-323/recast-count.fsx <runs folder> <first day, yyyymmdd> [--show]
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let field (name: string) (node: JsonElement) =
    if node.ValueKind = JsonValueKind.Object then
        match node.TryGetProperty name with
        | true, value when value.ValueKind <> JsonValueKind.Null -> Some value
        | _ -> None
    else
        None

let items (node: JsonElement option) =
    match node with
    | Some list when list.ValueKind = JsonValueKind.Array -> List.ofSeq (list.EnumerateArray())
    | _ -> []

let text name node =
    match field name node with
    | Some value when value.ValueKind = JsonValueKind.String -> string (value.GetString())
    | _ -> ""

let regex words = Regex($@"\b(?:{words})\b", RegexOptions.IgnoreCase)
let pronoun = regex "he|him|his|himself|she|her|hers|herself"
let noun = regex @"\w*(?<!hu)(?<!wo)man|men|boy|son|father|brother|husband|widower|uncle|nephew|lord|sir|king|prince|duke|baron|monk|abbot|mr|master|\w*woman|women|girl|daughter|mother|sister|wife|widow|aunt|niece|lady|queen|princess|duchess|\w+ess|nun|mistress|matriarch|patriarch|matron|doge|fishwife|gentleman"
let band = regex "group|gang|band|crew|guild|syndicate|cabal|collection|network|cult|sect|order|society|family|patrol|collective|company|clan|squad|team|circle|crowd|members|smugglers|thugs|urchins|enforcers|guards|people"

type Person = { Name: string; Given: string; Own: string; World: string; Near: string list; Others: string list }

let plans =
    [ for dir in Directory.EnumerateDirectories fsi.CommandLineArgs[1] do
          if String.CompareOrdinal(Path.GetFileName dir, fsi.CommandLineArgs[2]) >= 0 then
              for file in Directory.EnumerateFiles(dir, "pages.jsonl", SearchOption.AllDirectories) do
                  for line in File.ReadLines file |> Seq.filter (fun line -> line.Contains "\"ArcDrafted\"") do
                      let root = (JsonDocument.Parse line).RootElement
                      let page = field "Page" root |> Option.defaultValue root
                      for event in items (field "Arced" page) @ items (field "Events" page) do
                          match field "ArcDrafted" event with
                          | Some arc -> yield (field "Arc" arc |> Option.defaultValue arc)
                          | None -> () ]
    |> List.distinctBy (fun arc -> text "Throughline" arc + text "Ending" arc + string (field "Cast" arc))

let titles = set [ "the"; "old"; "captain"; "elder"; "master"; "of"; "a" ]
let nameWords (name: string) =
    [ for found in Regex.Matches(name, @"[\w'’-]+") do
          if found.Length > 2 && not (titles.Contains(found.Value.ToLowerInvariant())) then found.Value ]

let people =
    [ for arc in plans do
          let front act = field "Front" act |> Option.map (fun front -> text "Wants" front) |> Option.defaultValue ""
          let lines =
              [ yield text "Throughline" arc
                yield text "Ending" arc
                yield field "Opening" arc |> Option.map (text "Situation") |> Option.defaultValue ""
                for act in items (field "Acts" arc) do
                    yield text "Question" act
                    yield front act
                for beat in items (field "Beats" arc) do
                    yield text "What" beat
                    yield text "Lead" beat
                for entry in items (field "Cast" arc) do
                    yield text "Role" entry
                    yield text "Wants" entry ]
          let sentences = lines |> List.collect (fun line -> Regex.Split(line, @"(?<=[.!?])\s+") |> List.ofArray)
          let names = items (field "Cast" arc) |> List.filter (fun entry -> (text "Kind" entry).StartsWith "CastPerson" || (text "Kind" entry).StartsWith "CastCreature") |> List.map (text "Name")
          for entry in items (field "Cast" arc) do
              let name = text "Name" entry
              if text "Kind" entry = "CastPerson" && (field "Bound" entry).IsNone && text "Pronouns" entry <> "" then
                  let own = text "Role" entry + ". " + text "Wants" entry
                  let owned =
                      items (field "Acts" arc) |> List.filter (fun act -> field "Front" act |> Option.map (text "Owner") = Some(text "Key" entry)) |> List.map front
                  let calls (name: string) (sentence: string) = nameWords name |> List.exists (fun word -> Regex.IsMatch(sentence, $@"\b{Regex.Escape word}\b"))
                  let near = sentences |> List.filter (calls name)
                  { Name = name
                    Given = text "Pronouns" entry
                    Own = String.concat " " (own :: owned)
                    World = text "Throughline" arc
                    Near = near
                    Others = near |> List.filter (fun sentence -> names |> List.exists (fun other -> other <> name && calls other sentence)) } ]

let kind (person: Person) =
    let near = String.concat " " person.Near
    if person.Given = "They" && (band.IsMatch person.Own || person.Name.EndsWith "s") then "a band"
    elif noun.IsMatch person.Name then "the name says it (Ferryman, Lord)"
    elif noun.IsMatch person.Own then "a noun of their own (his son, a man)"
    elif pronoun.IsMatch person.Own || pronoun.IsMatch near then
        if person.Others |> List.exists pronoun.IsMatch then "a pronoun in a sentence with others" else "a pronoun, nobody else near"
    else "nothing says it"

printfn $"{plans.Length} different plans, {people.Length} unmet people with pronouns"
for given, all in people |> List.groupBy _.Given do
    printfn $"\n{given}: {all.Length}"
    for name, some in all |> List.countBy kind |> List.sortByDescending snd do printfn "  %4d  %s" some name

if fsi.CommandLineArgs |> Array.contains "--show" then
    let shuffled = people |> List.filter (fun person -> person.Given = "He") |> List.sortBy (fun person -> hash (person.Name + person.Own) % 9973)
    for name, some in shuffled |> List.groupBy kind do
        printfn $"\n## {name}"
        for person in some |> List.truncate 14 do printfn "- %s | %s | %s" person.Name person.Own (person.Near |> List.truncate 2 |> String.concat " / ")

// ---------- Tried on the saved plans: a hand of 4 she, 4 he, 1 they; a new name for a name of their own ----------

let free person = kind person = "nothing says it"
let swappable person = kind person = "a pronoun, nobody else near"
let hand = [| "She"; "He"; "She"; "He"; "They"; "She"; "He"; "She"; "He" |]

let swap (given: string) (sentence: string) =
    let toShe = Map [ "he", "she"; "him", "her"; "his", "her"; "himself", "herself" ]
    Regex.Replace(
        sentence,
        @"\b(he|him|his|himself)\b",
        (fun (found: Match) ->
            let word = found.Value
            let other = if given = "She" then toShe[word.ToLowerInvariant()] else word
            if Char.IsUpper word[0] then string (Char.ToUpperInvariant other[0]) + other[1..] else other),
        RegexOptions.IgnoreCase
    )

let single = people |> List.filter (fun person -> kind person <> "a band")

let after =
    single
    |> List.indexed
    |> List.map (fun (index, person) ->
        let dealt = hand[(index * 7 + index / 9) % 9]
        // "He is" to "they are" needs more than a swap, so they only where nothing says it.
        let dealt = if dealt = "They" && not (free person) then person.Given else dealt
        // A she's "her" may be his or him, so a she with a pronoun stays.
        let canChange = free person || (swappable person && person.Given = "He")
        person, (if canChange then dealt else person.Given))

let share (all: string list) = all |> List.countBy id |> List.map (fun (word, count) -> $"{word} {count} ({100 * count / all.Length}%%)") |> String.concat ", "
printfn $"\nSingle people: {single.Length}\n  before: {single |> List.map _.Given |> share}\n  after:  {after |> List.map snd |> share}"

let nameKinds =
    single
    |> List.countBy (fun person ->
        if person.Name.StartsWith "The " || person.Name.Contains '-' || Regex.IsMatch(person.Name, @"\d") then "called by what they are, or a nickname" else "a name of their own")
printfn $"  names: %A{nameKinds}"

let words = single |> List.collect (fun person -> nameWords person.Name |> List.distinct) |> List.countBy id |> List.sortByDescending snd
printfn $"  most used name words: %A{words |> List.truncate 8}"

if fsi.CommandLineArgs |> Array.contains "--swapped" then
    for person, dealt in after |> List.filter (fun (person, dealt) -> swappable person && person.Given = "He" && dealt = "She") |> List.truncate 45 do
        let changed = person.Own :: person.Near |> List.filter pronoun.IsMatch |> List.map (swap dealt)
        printfn "- %s | %s" person.Name (String.concat " / " changed)
