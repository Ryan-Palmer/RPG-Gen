// #317: the check the Interpreter wrote (raw answer, before any code check) against the skill its own words name, in every
// saved story page that keeps the raw answer. A skill named in Intent or Reason that came back as a save, an ability check
// or an attack is a sign that the grammar turned one name into another. No model.
// Usage: dotnet fsi spikes/ready-322/checks.fsx <runs folder> [<written kind> [count]]
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

/// Words for the skills that begin with A or S, and for the ones that begin with neither as the comparison.
let skillWords =
    [ "Acrobatics", @"\b(balanc\w*|tumbl\w*|scrambl\w*|dodg\w*|vault\w*|acrobat\w*)\b"
      "Athletics", @"\b(climb\w*|swim\w*|jump\w*|leap\w*|athletic\w*)\b"
      "Arcana", @"\b(arcan\w*|runes?|sigils?|magical)\b"
      "Sleight of Hand", @"\b(pick(s|ing)? (the |a )?(lock|pocket)\w*|palm(s|ing)|sleight|pickpocket\w*|snatch\w*|grab\w*)\b"
      "Stealth", @"\b(sneak\w*|stealth\w*|creep\w*|unseen|unnoticed)\b"
      "Survival", @"\b(tracks?|tracking|forag\w*|surviv\w*)\b"
      "Perception", @"\b(listen\w*|peer\w*|spot\w*|scan\w*)\b"
      "Persuasion", @"\b(persuad\w*|convinc\w*|calm\w*)\b"
      "Investigation", @"\b(search\w*|examin\w*|inspect\w*)\b" ]

let get (name: string) (element: JsonElement) =
    if element.ValueKind = JsonValueKind.Object then
        match element.TryGetProperty name with
        | true, value when value.ValueKind <> JsonValueKind.Null -> Some value
        | _ -> None
    else
        None

let single (element: JsonElement) =
    if element.ValueKind = JsonValueKind.Object then
        let field = element.EnumerateObject() |> Seq.head
        field.Name, Some field.Value
    else
        element.ToString(), None

let written (action: JsonElement) =
    match get "Kind" action |> Option.map single with
    | Some("Check", Some check) ->
        let reason = get "reason" check |> Option.map string |> Option.defaultValue ""

        let kind =
            match get "check" check |> Option.map single with
            | Some(name, Some value) ->
                // One field: its value, whether the case is unwrapped or an object.
                let of' = if value.ValueKind = JsonValueKind.Object then (single value |> snd |> Option.map string |> Option.defaultValue "") else string value
                (if name = "SkillCheck" then of' else $"{name} {of'}")
            | _ -> "Check ?"

        kind, reason
    | Some(name, _) -> name, ""
    | None -> "?", ""

let rows =
    [ for run in Directory.GetDirectories fsi.CommandLineArgs[1] |> Array.sort do
          for file in Directory.GetFiles(run, "pages.jsonl", SearchOption.AllDirectories) do
              for line in File.ReadLines file |> Seq.filter _.Contains("\"Interpreted\"") do
                  use document = JsonDocument.Parse line
                  let page = get "Page" document.RootElement |> Option.defaultValue document.RootElement

                  if (get "Round" page).IsNone then
                      match page |> get "Interpreted" |> Option.bind (get "Answer") with
                      | Some answer when answer.ValueKind = JsonValueKind.Array ->
                          for action in answer.EnumerateArray() do
                              let intent = get "Intent" action |> Option.map string |> Option.defaultValue ""
                              let kind, reason = written action
                              Path.GetFileName run |> string, intent, kind, reason
                      | _ -> () ]

printfn "%d raw actions outside a fight" rows.Length

for kind, group in rows |> List.countBy (fun (_, _, kind, _) -> kind) |> List.sortByDescending snd do
    printfn "  %-30s %d" kind group

for skill, words in skillWords do
    let named = rows |> List.filter (fun (_, intent, _, reason) -> Regex.IsMatch($"{intent} {reason}", words, RegexOptions.IgnoreCase))

    let kinds =
        named |> List.countBy (fun (_, _, kind, _) -> kind) |> List.sortByDescending snd |> List.truncate 7
        |> List.map (fun (kind, count) -> $"{kind} {count}") |> String.concat ", "

    printfn "%s words (%d): %s" skill named.Length kinds

match fsi.CommandLineArgs |> Array.toList with
| _ :: _ :: kind :: rest ->
    let count = rest |> List.tryHead |> Option.map int |> Option.defaultValue 40

    for run, intent, _, reason in rows |> List.filter (fun (_, _, written, _) -> written = kind) |> List.distinctBy (fun (_, intent, _, _) -> intent) |> List.truncate count do
        printfn "%s | %s | %s" run intent reason
| _ -> ()

// Every "Check" and "Damage" object anywhere in a saved page, each distinct text once: what a reason that opens with a
// skill's name was written as, and what was called Necrotic (the one damage type that begins with N).
let rec objects (element: JsonElement) : (string * JsonElement) list =
    match element.ValueKind with
    | JsonValueKind.Object ->
        [ for field in element.EnumerateObject() do
              if (field.Name = "Check" || field.Name = "Damage") && field.Value.ValueKind = JsonValueKind.Object then
                  field.Name, field.Value.Clone()

              yield! objects field.Value ]
    | JsonValueKind.Array -> [ for item in element.EnumerateArray() do yield! objects item ]
    | _ -> []

let distinct =
    [ for run in Directory.GetDirectories fsi.CommandLineArgs[1] do
          for file in Directory.GetFiles(run, "pages.jsonl", SearchOption.AllDirectories) do
              for line in File.ReadLines file do
                  use document = JsonDocument.Parse line
                  yield! objects document.RootElement |> List.map (fun (name, value) -> name, string (get "reason" value), value.ToString()) ]
    |> List.distinct

let opening =
    [ for name, _, text in distinct do
          if name = "Check" then
              use document = JsonDocument.Parse text
              let reason = get "reason" document.RootElement |> Option.map string |> Option.defaultValue ""
              let opens = Regex.Match(reason, "^(Athletics|Acrobatics|Arcana|Stealth|Sleight|Survival)", RegexOptions.IgnoreCase)

              match get "check" document.RootElement |> Option.map single with
              | Some(kind, Some _) when opens.Success -> opens.Value.ToLowerInvariant(), kind, reason
              | _ -> () ]
    |> List.distinct

printfn "reasons that open with a skill's name, each once:"

for (skill, kind), group in opening |> List.groupBy (fun (skill, kind, _) -> skill, kind) |> List.sortBy fst do
    printfn "  %-12s %-13s %d" skill kind group.Length

let harm =
    [ for name, _, text in distinct do
          if name = "Damage" then
              use document = JsonDocument.Parse text

              match get "damageType" document.RootElement, get "reason" document.RootElement with
              | Some damageType, Some reason -> string damageType, string reason
              | _ -> () ]
    |> List.distinct

printfn "damage reasons by type: %A" (harm |> List.countBy fst)

for _, reason in harm |> List.filter (fun (damageType, _) -> damageType = "Necrotic") do
    printfn "  Necrotic: %s" reason
