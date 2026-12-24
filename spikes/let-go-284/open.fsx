/// #284, offline: the reader's losses against the log: the ops on that page, whether the hero still holds the thing, and later pages.
///   dotnet fsi spikes/let-go-284/open.fsx <since> <key.jsonl> <answers.jsonl> <later.md>
#load "../condition-sources-281/pages.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open Pages

let since, keyFile, answersFile, laterFile = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], fsi.CommandLineArgs[4]
let json (file: string) = File.ReadAllLines file |> Array.filter (fun line -> line.Trim() <> "") |> Array.toList |> List.map (fun line -> JsonDocument.Parse(line).RootElement)
let text (row: JsonElement) (name: string) = row.GetProperty(name).GetString()
let key = json keyFile |> List.map (fun row -> row.GetProperty("n").GetInt32(), row) |> Map.ofList
let runs = key.Values |> Seq.map (fun row -> text row "run") |> Set.ofSeq
let stories = load runs.Contains |> List.groupBy (fun turn -> turn.Run, turn.Scenario, turn.Seed) |> Map.ofList

let later = new StreamWriter(laterFile)

for loss in json answersFile |> List.filter (fun row -> fst (row.TryGetProperty "n")) do
    let n = loss.GetProperty("n").GetInt32()
    let row = key[n]
    let story = stories[(text row "run", text row "scenario", row.GetProperty("seed").GetInt32())]
    let page = row.GetProperty("page").GetInt32()
    let turn = story |> List.find (fun turn -> turn.Page.Number = page)
    let hero = text loss "hero"
    let thing = text loss "thing"

    let item =
        turn.Before.Party
        |> List.filter (fun who -> turn.Before.Characters[who].Name.Contains(hero.Split(' ')[0]))
        |> List.collect (fun who -> World.itemsHeldBy who turn.Before |> List.map (fun item -> who, item))
        |> List.tryFind (fun (_, item) -> item.Name.Contains(thing, StringComparison.OrdinalIgnoreCase) || thing.Contains(item.Name, StringComparison.OrdinalIgnoreCase))

    match item with
    | None -> printfn "%d %s: NOT FOUND" n thing
    | Some(who, item) ->
        let after = Evolve.fold turn.Before (Evolve.pageEvents turn.Page)
        let still = after.Items.TryFind item.Id |> Option.exists (fun now -> now.Holder = HeldBy who && not (now.Tags.Contains "destroyed"))
        let rest = story |> List.filter (fun turn -> turn.Page.Number > page)

        printfn "\n== %d [%s] %s: %s %s; to %s, why %s, first %s; STILL HELD %b; round %b; %s %s s%d p%d, %d pages after" n (text row "group") hero thing (text loss "label") (text loss "to") (text loss "why") (text loss "first") still turn.Page.Round.IsSome (text row "run") (text row "scenario") turn.Seed page rest.Length
        printfn "  words: %s" (text loss "words")
        printfn "  player: %s" turn.Page.Input
        printfn "  beat: %s" turn.Page.Beat
        printfn "  ops: %s" (turn.Page.Requested |> List.map (sprintf "%A" >> fun op -> Regex.Replace(op, @"\s+", " ")) |> List.map (fun op -> if op.Length > 170 then op[..169] else op) |> String.concat " | ")
        printfn "  refused: %s" (turn.Page.Rejected |> List.map (fun rejection -> String.Join("; ", rejection.Errors)) |> String.concat " | ")

        if still then
            let word = (item.Name.Split([| ' '; '-' |]) |> Array.last).ToLowerInvariant()
            let sentences (text: string) = Regex.Split((if isNull text then "" else text), @"(?<=[.!?])\s+") |> Array.filter (fun sentence -> Regex.IsMatch(sentence, $@"\b{Regex.Escape word}|\bblade\b|\bweapon\b", RegexOptions.IgnoreCase))
            let words = text loss "words" in later.WriteLine $"## {n} {hero}: {item.Name}, page {page}\nLOSS: {words}\n"
            for next in rest do
                let lines = [ for part, words in [ "player", next.Page.Input; "plan", next.Page.Beat; "page", next.Page.Narration ] do for sentence in sentences words do $"  {part}: {sentence}" ]
                if not lines.IsEmpty then later.WriteLine(String.Join("\n", $"page {next.Page.Number}" :: lines))
            later.WriteLine ""

later.Close()
let all = json answersFile |> List.filter (fun row -> fst (row.TryGetProperty "n"))
for group, rows in all |> List.groupBy (fun loss -> text key[loss.GetProperty("n").GetInt32()] "group") do
    printfn "%s: %d pages with a loss gone, %d unclear" group (rows |> List.filter (fun row -> text row "label" = "gone") |> List.distinctBy (fun row -> row.GetProperty("n").GetInt32())).Length (rows |> List.filter (fun row -> text row "label" = "unclear") |> List.distinctBy (fun row -> row.GetProperty("n").GetInt32())).Length
