// #179 prose audit: counts loose model fields in saved story runs (pages.jsonl). No model, no app DLLs:
// it reads the JSON shape (Engine Json.options: external tags, named fields).
// Usage: dotnet fsi prose-audit.fsx <run folder> [<run folder> ...]
open System
open System.IO
open System.Text.Json

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let prop (name: string) (element: JsonElement) =
    match element.ValueKind with
    | JsonValueKind.Object ->
        match element.TryGetProperty name with
        | true, value when value.ValueKind <> JsonValueKind.Null -> Some value
        | _ -> None
    | _ -> None

let items (element: JsonElement option) =
    match element with
    | Some value when value.ValueKind = JsonValueKind.Array -> value.EnumerateArray() |> Seq.toList
    | _ -> []

/// An externally tagged case: its name and body.
let case (element: JsonElement) =
    match element.ValueKind with
    | JsonValueKind.String -> element.GetString() |> string, None
    | JsonValueKind.Object ->
        let first = element.EnumerateObject() |> Seq.head
        first.Name, Some first.Value
    | _ -> "?", None

let text (element: JsonElement option) =
    match element with
    | Some value when value.ValueKind = JsonValueKind.String -> value.GetString() |> string
    | Some value -> value.GetRawText()
    | None -> ""

type Page =
    { Run: string
      Turn: JsonElement }

let pages =
    runs
    |> List.collect (fun run ->
        Directory.GetFiles(run, "pages.jsonl", SearchOption.AllDirectories)
        |> Array.toList
        |> List.collect (fun file ->
            File.ReadAllLines file
            |> Array.filter (fun line -> line.Trim() <> "")
            |> Array.map (fun line ->
                let root = JsonDocument.Parse(line).RootElement
                { Run = Path.GetFileName run
                  Turn = defaultArg (prop "Page" root) root })
            |> Array.toList))
    |> List.filter (fun page -> (prop "Number" page.Turn |> Option.map _.GetInt32()) <> Some 0)

printfn "runs: %s" (String.concat ", " (runs |> List.map Path.GetFileName))
printfn "turn pages: %d" pages.Length

let actions = pages |> List.collect (fun page -> items (prop "Actions" page.Turn))

let kinds =
    actions
    |> List.map (fun action -> action, case (prop "Kind" action |> Option.get))

// ---- Interpreter: advantage on checks
let checks = kinds |> List.filter (fun (_, (name, _)) -> name = "Check")

let advantage =
    checks
    |> List.countBy (fun (_, (_, body)) -> body |> Option.bind (prop "advantage") |> text)

printfn "\n[Check advantage] checks %d: %A" checks.Length advantage

checks
|> List.filter (fun (_, (_, body)) -> (body |> Option.bind (prop "advantage") |> text) <> "Normal")
|> List.truncate 12
|> List.iter (fun (action, (_, body)) ->
    printfn "  %s | %s | %s" (body |> Option.bind (prop "advantage") |> text) (prop "Intent" action |> text) (body |> Option.bind (prop "reason") |> text))

// ---- Interpreter: attack weapon
let attacks = kinds |> List.filter (fun (_, (name, _)) -> name = "Attack")

let noWeapon =
    attacks |> List.filter (fun (_, (_, body)) -> (body |> Option.bind (prop "weapon")).IsNone)

printfn "\n[Attack weapon] attacks %d, weapon null %d" attacks.Length noWeapon.Length

noWeapon
|> List.truncate 15
|> List.iter (fun (action, _) -> printfn "  %s: %s" (prop "Actor" action |> text) (prop "Intent" action |> text))

// ---- Interpreter: contests (Rulings.contestCondition reads Intent), NoRoll drinks (Rulings.drink reads Intent)
let contests = kinds |> List.filter (fun (_, (name, _)) -> name = "Contest")
printfn "\n[Contest] %d" contests.Length

contests
|> List.iter (fun (action, (_, body)) ->
    printfn "  %s | %s" (body |> Option.bind (prop "check") |> text) (prop "Intent" action |> text))

let drinkish =
    kinds
    |> List.filter (fun (action, _) ->
        let intent = (prop "Intent" action |> text).ToLowerInvariant()
        intent.Contains "potion" || intent.Contains "drink" || intent.Contains "quaff")

printfn "\n[Potion/drink intents] %d" drinkish.Length

drinkish
|> List.iter (fun (action, (name, _)) -> printfn "  %s | %s" name (prop "Intent" action |> text))

// ---- Rolls: refusals by reason
let rolls = pages |> List.collect (fun page -> items (prop "Rolls" page.Turn))

let refusals =
    rolls
    |> List.choose (fun roll ->
        match case roll with
        | "Refused", Some body -> Some(text (prop "reason" body))
        | _ -> None)

printfn "\n[Refused rolls] %d" refusals.Length
refusals |> List.countBy id |> List.sortByDescending snd |> List.iter (fun (reason, count) -> printfn "  %d  %s" count reason)

// ---- Resolver ops
let requested = pages |> List.collect (fun page -> items (prop "Requested" page.Turn))

let firstOps =
    pages
    |> List.collect (fun page ->
        match prop "FirstOps" page.Turn with
        | Some _ as first -> items first
        | None -> items (prop "Requested" page.Turn))

let opsOf (name: string) (ops: JsonElement list) =
    ops |> List.choose (fun op -> match case op with | found, Some body when found = name -> Some body | _ -> None)

let creates = opsOf "CreateCharacter" requested

let attitude (body: JsonElement) = prop "Attitude" body |> text
let statBlock (body: JsonElement) = prop "StatBlock" body |> text

printfn "\n[CreateCharacter] final %d; by attitude and stat block set:" creates.Length

creates
|> List.countBy (fun body -> attitude body, statBlock body <> "")
|> List.sort
|> List.iter (fun ((att, has), count) -> printfn "  %s statBlock=%b: %d" att has count)

printfn "  hostile with no stat block (a commoner):"

creates
|> List.filter (fun body -> attitude body = "Hostile" && statBlock body = "")
|> List.iter (fun body -> printfn "    %s (%s)" (prop "Name" body |> text) (prop "Concept" body |> text))

printfn "  stat blocks asked: %A" (creates |> List.map statBlock |> List.filter ((<>) "") |> List.countBy id)

let firstCreates = opsOf "CreateCharacter" firstOps
printfn "  first-attempt stat blocks asked: %A" (firstCreates |> List.map statBlock |> List.filter ((<>) "") |> List.countBy id)

// ---- CreateItem SrdKey
let itemsMade = opsOf "CreateItem" firstOps

printfn "\n[CreateItem first attempt] %d; by category, SrdKey set:" itemsMade.Length

itemsMade
|> List.countBy (fun body -> prop "Category" body |> text, (prop "SrdKey" body |> text) <> "")
|> List.sort
|> List.iter (fun ((category, has), count) -> printfn "  %s srdKey=%b: %d" category has count)

itemsMade
|> List.filter (fun body -> (prop "SrdKey" body |> text) <> "")
|> List.iter (fun body -> printfn "    %s: %s -> %s" (prop "Category" body |> text) (prop "Name" body |> text) (prop "SrdKey" body |> text))

// ---- SpendResource, SetTag, SetFact
let spends = opsOf "SpendResource" firstOps
printfn "\n[SpendResource first attempt] %d: %A" spends.Length (spends |> List.map (fun body -> prop "resource" body |> text) |> List.countBy id)

let tags = opsOf "SetTag" requested
printfn "\n[SetTag final] %d" tags.Length

tags
|> List.countBy (fun body ->
    let target = prop "target" body |> Option.map (case >> fst) |> Option.defaultValue "?"
    target, prop "tag" body |> text)
|> List.sortByDescending snd
|> List.truncate 40
|> List.iter (fun ((target, tag), count) -> printfn "  %d  %s %s" count target tag)

let facts = opsOf "SetFact" requested
printfn "\n[SetFact final] %d; keys:" facts.Length
facts |> List.truncate 30 |> List.iter (fun body -> printfn "  %s = %s" (prop "key" body |> text) (prop "value" body |> text))

// ---- Rejections by message
let rejections =
    pages
    |> List.collect (fun page ->
        let final = items (prop "Rejected" page.Turn)

        let first =
            match prop "FirstRejected" page.Turn with
            | Some _ as found -> items found
            | None -> final
        (first |> List.map (fun rejection -> "first", rejection)) @ (final |> List.map (fun rejection -> "final", rejection)))

let patterns =
    [ "unknown stat block"; "needs an SRD key"; "has no resource"; "tag must be"; "fact key"; "spell slots"; "class feature"; "is already here" ]

printfn "\n[Rejections by message] first-attempt total %d, final total %d"
    (rejections |> List.filter (fst >> (=) "first") |> List.length)
    (rejections |> List.filter (fst >> (=) "final") |> List.length)

for pattern in patterns do
    let matching stage =
        rejections
        |> List.filter (fun (found, rejection) -> found = stage && (items (prop "Errors" rejection) |> List.exists (fun error -> (text (Some error)).Contains pattern)))
        |> List.length

    printfn "  %-20s first %d, final %d" pattern (matching "first") (matching "final")

    rejections
    |> List.filter (fun (_, rejection) -> items (prop "Errors" rejection) |> List.exists (fun error -> (text (Some error)).Contains pattern))
    |> List.iter (fun (stage, rejection) ->
        match prop "Op" rejection |> Option.map case with
        | Some(name, Some body) ->
            let key = [ "StatBlock"; "SrdKey"; "resource"; "tag"; "key" ] |> List.tryPick (fun field -> prop field body)
            printfn "      %s %s %s (%s)" stage name (text key) (prop "Name" body |> text)
        | _ -> ())

// ---- Shot: who the shot names vs who is present is not in pages.jsonl; just count shots
let shots = pages |> List.choose (fun page -> prop "Shot" page.Turn)
printfn "\n[Shot] pages with a shot: %d" shots.Length
