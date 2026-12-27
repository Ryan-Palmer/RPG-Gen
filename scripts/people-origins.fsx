// Who is she, he, they or it, by where they come from (#323, docs/design/fair-mix.md section 10): the heroes, those who stand in a
// story's opening, the plan's cast, a job's people and the road's (both from code's tables), and those a page makes. Reads the
// pages of saved runs and stories as plain JSON. A person counts once, by name and words, however many copies of a story are
// saved, and not at all if an older log has them. Prints numbers only, but for
// --list, which prints names and words too: never for Ryan's own stories.
//   dotnet fsi scripts/people-origins.fsx <first day, yyyymmdd> <folder of runs or stories, each named by its day>... [--list]
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

type Origin =
    | Hero
    | Opening
    | PlanPerson // in the plan's cast, met or not
    | PlanMet // the same people once they are made in the world
    | PlanCreature
    | Job
    | Road
    | Page
    | Unclear

type Person =
    { Origin: Origin
      Name: string
      Words: string
      Pronouns: string }

let tryChild (name: string) (node: JsonElement) =
    match node.ValueKind with
    | JsonValueKind.Object ->
        match node.TryGetProperty name with
        | true, value -> Some value
        | _ -> None
    | _ -> None

let items (node: JsonElement option) =
    match node with
    | Some node when node.ValueKind = JsonValueKind.Array -> List.ofSeq (node.EnumerateArray())
    | _ -> []

let text name node =
    match tryChild name node with
    | Some value when value.ValueKind = JsonValueKind.String -> value.GetString() |> Option.ofObj |> Option.defaultValue ""
    | _ -> ""

/// Every string in a tree: a job names its people by id in more than one field.
let rec strings (node: JsonElement) : string list =
    match node.ValueKind with
    | JsonValueKind.String -> node.GetString() |> Option.ofObj |> Option.toList
    | JsonValueKind.Array -> node.EnumerateArray() |> List.ofSeq |> List.collect strings
    | JsonValueKind.Object -> node.EnumerateObject() |> List.ofSeq |> List.collect (_.Value >> strings)
    | _ -> []

let person origin words (node: JsonElement) =
    { Origin = origin
      Name = text "Name" node
      Words = text words node
      Pronouns =
        match text "Pronouns" node with
        | "" -> "none"
        | known -> known }

/// The cast that one list of events adds to the plan.
let castIn (events: JsonElement list) =
    events
    |> List.collect (fun event ->
        [ yield! tryChild "ArcDrafted" event |> Option.bind (tryChild "Cast") |> items
          yield! tryChild "ActDetailed" event |> Option.bind (tryChild "cast") |> items ])
    |> List.choose (fun entry ->
        match text "Kind" entry with
        | "CastPerson" -> Some(person PlanPerson "Role" entry)
        | "CastCreature" -> Some(person PlanCreature "Role" entry)
        | _ -> None)

/// The people of one story: `cast`, the names planned on its earlier pages, and `creatures`, those of them that are no people.
let peopleOf (cast: Set<string>, creatures: Set<string>, found: Person list) (line: string) =
    use document = JsonDocument.Parse line
    let page = tryChild "Page" document.RootElement |> Option.defaultValue document.RootElement
    let lists = [ tryChild "Events" page |> items; tryChild "Arced" page |> items ]
    let planned = lists |> List.collect castIn
    let namesOf people = people |> List.map _.Name |> Set.ofList
    let cast = Set.union cast (namesOf planned)
    let creatures = Set.union creatures (planned |> List.filter _.Origin.IsPlanCreature |> namesOf)

    let asked =
        tryChild "Requested" page
        |> items
        |> List.choose (tryChild "CreateCharacter")
        |> List.map (text "Name")
        |> Set.ofList

    let isOpening =
        match tryChild "Number" page with
        | Some number when number.ValueKind = JsonValueKind.Number -> number.GetInt32() = 0
        | _ -> false

    let made =
        lists
        |> List.collect (fun events ->
            let jobs = events |> List.choose (tryChild "HooksSeeded") |> List.collect strings |> Set.ofList
            let bound = events |> List.choose (tryChild "CastBound") |> List.collect strings |> Set.ofList
            let isStop = events |> List.exists (tryChild "RoadStopped" >> Option.isSome)

            events
            |> List.choose (tryChild "CharacterCreated")
            |> List.choose (fun made ->
                let id, name = text "Id" made, text "Name" made

                let origin =
                    if text "Kind" made <> "NonPlayer" then Some Hero
                    elif jobs.Contains id then Some Job
                    elif bound.Contains id || cast.Contains name then
                        if creatures.Contains name then None else Some PlanMet
                    elif asked.Contains name then Some Page
                    elif isStop then Some Road
                    elif isOpening then Some Opening
                    else Some Unclear

                origin |> Option.map (fun origin -> person origin "Concept" made)))

    cast, creatures, found @ planned @ made

let first = fsi.CommandLineArgs[1]

let logs =
    fsi.CommandLineArgs
    |> List.ofArray
    |> List.skip 2
    |> List.filter ((<>) "--list")
    |> List.collect (Directory.EnumerateDirectories >> List.ofSeq)
    |> List.collect (fun folder ->
        Directory.EnumerateFiles(folder, "pages.jsonl", SearchOption.AllDirectories)
        |> Seq.map (fun file -> String.CompareOrdinal(Path.GetFileName folder, first) >= 0, file)
        |> List.ofSeq)

let peopleIn (files: string list) =
    files
    |> List.collect (fun file ->
        File.ReadLines file
        |> Seq.filter (String.IsNullOrWhiteSpace >> not)
        |> Seq.fold peopleOf (Set.empty, Set.empty, [])
        |> fun (_, _, found) -> found)
    |> List.distinctBy (fun person -> person.Name, person.Words, person.Origin)

let older, newer = logs |> List.partition (fst >> not)
let known = older |> List.map snd |> peopleIn |> List.map (fun person -> person.Name, person.Words) |> Set.ofList
let people = newer |> List.map snd |> peopleIn |> List.filter (fun person -> not (known.Contains(person.Name, person.Words)))

/// More than one person, by name or words, read roughly: the plan's "they" is mostly bands.
let band =
    Regex(
        @"\b(a|an|the|of) ([\w-]+,? ){0,3}(group|gang|band|crew|guild|syndicate|cabal|ring|faction|collection|network|cult|sect|order|society|organi[sz]ation|brotherhood|family|patrol|pack|swarm|collective|company|clan|tribe|cartel|squad|team|circle|coven|crowd|pair)\b|\b(two|three|four|five|six|several|men|women|people|guards|thugs|smugglers|merchants|urchins|enforcers|workers|sailors|cultists|bandits|thieves|miners|laborers|labourers|scavengers|mercenaries|monks|priests|mages|officials|collectors|goblins|kin)\b",
        RegexOptions.IgnoreCase
    )

let isBand (person: Person) =
    band.IsMatch person.Words
    || Regex.IsMatch(person.Name, @"\b(Crew|Guild|Syndicate|Gang|Watch|Patrol|Choir|Hands|Order|\w+[^s'’u]s)$")

// Somebody with no pronouns is a hand-written fixture of an eval, or older than #311.
let counted = people |> List.filter (fun person -> person.Pronouns <> "none")

printfn $"{newer.Length} stories since {first}, {older.Length} before; {people.Length - counted.Length} people with no pronouns left out"
printfn "%-14s %6s %6s %6s %6s %6s %6s" "origin" "all" "she" "he" "they" "bands" "it"

for origin in [ Hero; Opening; PlanPerson; PlanMet; PlanCreature; Job; Road; Page; Unclear ] do
    let group = counted |> List.filter (fun person -> person.Origin = origin)
    let of' word = group |> List.filter (fun person -> person.Pronouns = word)
    let bands, single = of' "They" |> List.partition isBand

    printfn
        "%-14s %6d %6d %6d %6d %6d %6d"
        (string origin)
        group.Length
        (of' "She").Length
        (of' "He").Length
        single.Length
        bands.Length
        (of' "It").Length

if fsi.CommandLineArgs |> Array.contains "--list" then
    for person in counted do
        printfn "%s\t%s\t%b\t%s\t%s" (string person.Origin) person.Pronouns (isBand person) person.Name (person.Words.Replace('\n', ' '))
