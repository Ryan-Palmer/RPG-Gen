// #184 gate counts: what the Resolver wrote for StatBlock and SrdKey, and what became of it, in saved story runs
// (pages.jsonl). No model, no app DLLs: it reads the JSON shape (Engine Json.options: external tags, named fields).
// Usage: dotnet fsi srd_keys.fsx <run folder> [<run folder> ...]   (one block per run, so head and new compare side by side)
open System
open System.IO
open System.Text.Json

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

/// A field as text: "(null)" for JSON null or missing, so the old null and the new "none" stay apart.
let text (element: JsonElement option) =
    match element with
    | Some value when value.ValueKind = JsonValueKind.String -> value.GetString() |> string
    | Some value -> value.GetRawText()
    | None -> "(null)"

let pagesOf (run: string) =
    Directory.GetFiles(run, "pages.jsonl", SearchOption.AllDirectories)
    |> Array.toList
    |> List.collect (fun file ->
        File.ReadAllLines file
        |> Array.filter (fun line -> line.Trim() <> "")
        |> Array.map (fun line ->
            let root = JsonDocument.Parse(line).RootElement
            defaultArg (prop "Page" root) root)
        |> Array.toList)
    |> List.filter (fun page -> (prop "Number" page |> Option.map _.GetInt32()) <> Some 0)

let opsOf (name: string) (ops: JsonElement list) =
    ops
    |> List.choose (fun op ->
        match case op with
        | found, Some body when found = name -> Some body
        | _ -> None)

let errorsOf (rejection: JsonElement) =
    items (prop "Errors" rejection) |> List.map (Some >> text) |> String.concat " | "

/// A rejection's reason, in a few classes.
let reasonOf (errors: string) =
    if errors.Contains "unknown stat block" then "unknown stat block"
    elif errors.Contains "cannot come Hostile" || errors.Contains "XP are left" then "encounter budget"
    elif errors.Contains "is already here" then "already here"
    elif errors.Contains "needs an SRD key" then "needs an SRD key"
    else "other: " + (if errors.Length > 70 then errors.Substring(0, 70) else errors)

let rejectedOps (key: string) (page: JsonElement) =
    items (prop key page)
    |> List.choose (fun rejection ->
        prop "Op" rejection
        |> Option.map case
        |> Option.map (fun (name, body) -> name, body, reasonOf (errorsOf rejection)))

let countsOf (label: string) (values: string list) =
    let counted = values |> List.countBy id |> List.sortByDescending snd
    printfn "  %s (%d): %s" label values.Length (counted |> List.map (fun (value, count) -> $"{value} {count}") |> String.concat ", ")

let made (page: JsonElement) =
    items (prop "Events" page)
    |> List.filter (fun event -> fst (case event) = "CharacterCreated")
    |> List.length

for run in fsi.CommandLineArgs |> Array.skip 1 do
    let pages = pagesOf run

    let firstOps page =
        match prop "FirstOps" page with
        | Some _ as first -> items first
        | None -> items (prop "Requested" page)

    let firstRejected page =
        match prop "FirstRejected" page with
        | Some _ -> rejectedOps "FirstRejected" page
        | None -> rejectedOps "Rejected" page

    let first = pages |> List.collect firstOps
    let final = pages |> List.collect (fun page -> items (prop "Requested" page))
    let finalRejected = pages |> List.collect (rejectedOps "Rejected")
    let firstRejections = pages |> List.collect firstRejected

    printfn "\n== %s: %d turn pages" (Path.GetFileName run) pages.Length

    // People
    let firstPeople = opsOf "CreateCharacter" first
    let finalPeople = opsOf "CreateCharacter" final
    let rejectedPeople stage = stage |> List.filter (fun (name, _, _) -> name = "CreateCharacter")

    printfn
        "  CreateCharacter: first asked %d, final asked %d, people made (CharacterCreated events) %d"
        firstPeople.Length
        finalPeople.Length
        (pages |> List.sumBy made)

    countsOf "CreateCharacter first rejected, by reason" (rejectedPeople firstRejections |> List.map (fun (_, _, reason) -> reason))
    countsOf "CreateCharacter never made (final rejected), by reason" (rejectedPeople finalRejected |> List.map (fun (_, _, reason) -> reason))

    for _, body, reason in rejectedPeople finalRejected do
        let field name = body |> Option.bind (prop name) |> text
        printfn "    never made: %s (%s, %s) %s" (field "Name") (field "StatBlock") (field "Attitude") reason

    countsOf "StatBlock first asked" (firstPeople |> List.map (prop "StatBlock" >> text))
    countsOf "StatBlock of Hostile first asked" (firstPeople |> List.filter (fun body -> text (prop "Attitude" body) = "Hostile") |> List.map (prop "StatBlock" >> text))

    // Items
    let firstItems = opsOf "CreateItem" first

    for category in [ "Weapon"; "Armor"; "Gear"; "Treasure" ] do
        countsOf
            $"SrdKey first asked, {category}"
            (firstItems |> List.filter (fun body -> text (prop "Category" body) = category) |> List.map (prop "SrdKey" >> text))

    let rejectedItems stage = stage |> List.filter (fun (name, _, _) -> name = "CreateItem")
    countsOf "CreateItem first rejected, by reason" (rejectedItems firstRejections |> List.map (fun (_, _, reason) -> reason))
    countsOf "CreateItem final rejected, by reason" (rejectedItems finalRejected |> List.map (fun (_, _, reason) -> reason))

    // First-answer op mix (displacement watch, #137)
    countsOf "first-answer ops by kind" (first |> List.map (case >> fst))

// Purchases (#133 prices; advisor 11 Dec): a first-answer CreateItem given to someone who pays (a negative ChangeGold
// with the same id) in the same answer. Rulings.fixPrices prices it by its SrdKey before its name, so a stray key there
// changes the charge with no rejection. Listed per run, for reading.
for run in fsi.CommandLineArgs |> Array.skip 1 do
    let pages = pagesOf run

    let bought =
        pages
        |> List.collect (fun page ->
            let ops =
                match prop "FirstOps" page with
                | Some _ as first -> items first
                | None -> items (prop "Requested" page)

            let payers =
                opsOf "ChangeGold" ops
                |> List.filter (fun body -> prop "cp" body |> Option.exists (fun cp -> cp.GetInt32() < 0))
                |> List.map (prop "who" >> text)
                |> Set.ofList

            opsOf "CreateItem" ops
            |> List.filter (fun body -> payers.Contains(text (prop "Destination" body))))

    printfn "\n== %s: bought things %d" (Path.GetFileName run) bought.Length

    for body in bought do
        let field name = prop name body |> text
        printfn "    %s %s x%s, key %s" (field "Category") (field "Name") (field "Quantity") (field "SrdKey")
