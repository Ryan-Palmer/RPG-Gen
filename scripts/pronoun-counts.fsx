// Whom the model makes she, he, they or it, by who makes them (#323, docs/design/fair-mix.md). Reads saved runs and stories as
// plain JSON, so any age of log is read. A character counts once, by name and words, however many copies of its story are saved.
// Prints numbers only.
//   dotnet fsi scripts/pronoun-counts.fsx <folder of runs or stories, or one run>...
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

type Maker =
    | Resolver
    | ResolverSet // the labelled sets' fixed lines, asked again and again
    | ArcWriter
    | QuestBuilder
    | SideQuestDraft

/// `Chosen`: the field of #311. `Said`: with no field, the first word of its own lines that says she or he.
type Made =
    { Maker: Maker
      Name: string
      Words: string
      Chosen: string option
      Creature: bool }

let (|Text|_|) (name: string) (node: JsonElement) =
    match node.ValueKind with
    | JsonValueKind.Object ->
        match node.TryGetProperty name with
        | true, value when value.ValueKind = JsonValueKind.String -> value.GetString() |> Option.ofObj
        | _ -> None
    | _ -> None

let (|Child|_|) (name: string) (node: JsonElement) =
    match node.ValueKind with
    | JsonValueKind.Object ->
        match node.TryGetProperty name with
        | true, value -> Some value
        | _ -> None
    | _ -> None

let items (node: JsonElement) =
    if node.ValueKind = JsonValueKind.Array then List.ofSeq (node.EnumerateArray()) else []

let text name node =
    match node with
    | Text name value -> value
    | _ -> ""

let made maker (fields: string list) (node: JsonElement) =
    { Maker = maker
      Name = text "Name" node
      Words = fields |> List.map (fun field -> text field node) |> String.concat " "
      Chosen =
        (match node with
         | Text "Pronouns" value -> Some value
         | _ -> None)
      Creature = (text "Kind" node).EndsWith "Creature" }

let castOf maker (node: JsonElement) =
    items node
    |> List.filter (fun entry -> (text "Kind" entry).EndsWith "Person" || (text "Kind" entry).EndsWith "Creature")
    |> List.map (made maker [ "Role"; "Wants" ])

/// Every character one JSON tree says was made. The Resolver's are its accepted ops; code's own setup and the arc's people
/// made real are neither, so `CharacterCreated` is not read.
let rec madeIn (node: JsonElement) : Made list =
    match node.ValueKind with
    | JsonValueKind.Array -> items node |> List.collect madeIn
    | JsonValueKind.Object ->
        [ for field in node.EnumerateObject() do
              match field.Name, field.Value with
              | "CreateCharacter", op -> made Resolver [ "Concept"; "Visual"; "Description" ] op
              | "ArcDrafted", Child "Cast" cast -> yield! castOf ArcWriter cast
              | "Arc", Child "Cast" cast -> yield! castOf ArcWriter cast
              | "ActDetailed", detailed ->
                  match detailed with
                  | Child "cast" cast -> yield! castOf ArcWriter cast
                  | _ -> ()
              | "BriefGiven", Child "People" people
              | "Brief", Child "People" people -> yield! items people |> List.map (made QuestBuilder [ "Nature" ])
              | "Side", Child "Cast" cast -> yield! castOf SideQuestDraft cast
              // The first answer and the refused ops say again what `Requested` says.
              | ("FirstOps" | "FirstRejected" | "Rejected" | "Drafts"), _ -> ()
              | _, value -> yield! madeIn value ]
    | _ -> []

let she = "she|her|hers|herself|woman|women|girl|lady|female|mother|daughter|sister|wife|widow|queen|priestess|matron|crone"
let he = "he|him|his|himself|man|men|boy|lord|male|father|son|brother|husband|widower|king|gentleman"
let sexed = Regex($@"\b(?:(?<she>{she})|(?<he>{he}))\b", RegexOptions.IgnoreCase)

let reading (person: Made) =
    match person.Chosen with
    | Some chosen -> chosen
    | None ->
        let found = sexed.Match(person.Name + ". " + person.Words)

        if not found.Success then "(not said)"
        elif found.Groups["she"].Success then "She"
        else "He"

let files =
    fsi.CommandLineArgs
    |> List.ofArray
    |> List.skip 1
    |> List.collect (fun folder ->
        Directory.EnumerateFiles(folder, "*.jsonl", SearchOption.AllDirectories)
        |> Seq.filter (fun file ->
            List.contains (Path.GetFileName file) [ "pages.jsonl"; "notebook.jsonl"; "arcs.jsonl"; "controls.jsonl"; "briefs.jsonl"; "outcomes.jsonl" ])
        |> List.ofSeq)

let everyone =
    files
    |> List.collect (fun file ->
        File.ReadLines file
        |> Seq.filter (String.IsNullOrWhiteSpace >> not)
        |> Seq.collect (fun line ->
            try
                use document = JsonDocument.Parse line
                let made = madeIn document.RootElement

                if Path.GetFileName file = "outcomes.jsonl" then
                    made
                    |> List.map (fun person ->
                        if person.Maker.IsResolver then
                            { person with Maker = ResolverSet }
                        else
                            person)
                else
                    made
            with :? JsonException ->
                [])
        |> List.ofSeq)
    |> List.distinctBy (fun person -> person.Maker, person.Name, person.Words)

// Someone the player's brief named is in the arc's cast too: they are the brief's.
let briefed = everyone |> List.filter _.Maker.IsQuestBuilder |> List.map _.Name |> Set.ofList

printfn $"{files.Length} files"
printfn "%-16s %-8s %-10s %5s %5s %5s %5s %5s %9s" "maker" "field" "what" "all" "she" "he" "they" "it" "not said"

for maker in [ Resolver; ResolverSet; ArcWriter; QuestBuilder; SideQuestDraft ] do
    for chosen in [ false; true ] do
        for creature in [ false; true ] do
            let group =
                everyone
                |> List.filter (fun person ->
                    person.Maker = maker
                    && person.Chosen.IsSome = chosen
                    && person.Creature = creature
                    && not (maker.IsArcWriter && briefed.Contains person.Name))

            let count word = group |> List.filter (fun person -> reading person = word) |> List.length

            if not group.IsEmpty then
                printfn
                    "%-16s %-8s %-10s %5d %5d %5d %5d %5d %9d"
                    (string maker)
                    (if chosen then "chosen" else "none")
                    (if creature then "creature" else "")
                    group.Length
                    (count "She")
                    (count "He")
                    (count "They")
                    (count "It")
                    (count "(not said)")
