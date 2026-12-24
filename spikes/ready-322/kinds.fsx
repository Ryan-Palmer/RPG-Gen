// #322, #317: what kind the Interpreter itself wrote (its raw answer, before any check) for acts that only get ready and
// for plain moves, in every saved story page that keeps the raw answer (#259). No model.
// Usage: dotnet fsi spikes/ready-322/kinds.fsx <runs folder> [ready|both|strike|move [<kind> [count]]]
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let matches (pattern: string) (text: string) = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)

let weapon = @"(\w+[- ])?(weapons?|swords?|\w*sword|mace|\w*hammer|daggers?|blades?|bow|\w*bow|staff|quarterstaff|axe|\w*axe|shield)"

let ready =
    matches (
        @"\b(read(y|ies|ying)|prepar(e|es|ing)|braces?|bracing|stands? guard|on guard|defensive (stance|position)|draws? (his|her|their|a|the) "
        + weapon
        + @"|raises? (his|her|their|a|the) "
        + weapon
        + ")"
    )

let blow =
    matches @"\b(strikes?|striking|attacks?|swings?|lunges?|stabs?|slash(es)?|hits?|shoots?|fires?|looses?|hurls?|throws?|smash(es)?|hacks?)\b"

let move =
    matches @"\b(moves?|walks?|balances?|climbs?|crawls?|scrambles?|retreats?|steps?|runs?|dives?|ducks?|descends?|edges|creeps?|sneaks?)\b"

let classOf intent =
    match ready intent, blow intent with
    | true, false -> "ready"
    | true, true -> "both"
    | false, true -> "strike"
    | false, false -> if move intent then "move" else "other"

let get (name: string) (element: JsonElement) =
    if element.ValueKind = JsonValueKind.Object then
        match element.TryGetProperty name with
        | true, value when value.ValueKind <> JsonValueKind.Null -> Some value
        | _ -> None
    else
        None

let kindOf (action: JsonElement) =
    get "Kind" action
    |> Option.map (fun kind ->
        if kind.ValueKind = JsonValueKind.Object then (Seq.head (kind.EnumerateObject())).Name else kind.ToString())
    |> Option.defaultValue "?"

let rows =
    [ for run in Directory.GetDirectories fsi.CommandLineArgs[1] |> Array.sort do
          for file in Directory.GetFiles(run, "pages.jsonl", SearchOption.AllDirectories) do
              for line in File.ReadLines file |> Seq.filter _.Contains("\"Interpreted\"") do
                  use document = JsonDocument.Parse line
                  let page = get "Page" document.RootElement |> Option.defaultValue document.RootElement

                  let begins = (page.ToString()).Contains "\"FightBegan\""

                  // A page that begins a fight was read by the same Interpreter; a later round by the orders call.
                  if (get "Round" page).IsNone || begins then
                      match page |> get "Interpreted" |> Option.bind (get "Answer") with
                      | Some answer when answer.ValueKind = JsonValueKind.Array ->
                          for action in answer.EnumerateArray() do
                              let intent = get "Intent" action |> Option.map string |> Option.defaultValue ""
                              Path.GetFileName run |> string, intent, kindOf action
                      | _ -> () ]

printfn "%d raw actions outside a fight" rows.Length

for name, group in rows |> List.groupBy (fun (_, intent, _) -> classOf intent) |> List.sortBy fst do
    let kinds =
        group
        |> List.countBy (fun (_, _, kind) -> kind)
        |> List.sortByDescending snd
        |> List.map (fun (kind, count) -> $"{kind} {count}")
        |> String.concat ", "

    printfn "%-7s %5d: %s" name group.Length kinds

match fsi.CommandLineArgs |> Array.toList |> List.skip 2 with
| wanted :: rest ->
    rows
    |> List.filter (fun (_, intent, kind) -> classOf intent = wanted && (rest.IsEmpty || rest.Head = kind))
    |> List.countBy (fun (_, intent, kind) -> kind, intent)
    |> List.sortByDescending snd
    |> List.truncate (rest |> List.tryItem 1 |> Option.map int |> Option.defaultValue 80)
    |> List.iter (fun ((kind, intent), count) -> printfn "%3d %-10s %s" count kind intent)
| [] -> ()
