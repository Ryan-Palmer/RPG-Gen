/// #284, offline: every distinct turn page where a hero's thing is named in the page's words and the hero still holds it when the
/// page is over. Marks those with a losing word in the same sentence. Writes one JSON line for each page and thing.
///   dotnet fsi spikes/let-go-284/collect.fsx <since, e.g. 20261222-19> <out.jsonl>
#load "../condition-sources-281/pages.fsx"

open System
open System.Collections.Generic
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Pages

let since, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
// Not stories as play makes them: chronicles written again, NPC-agent and people trials, cheats, and the live-call trials.
let left = [ "395"; "-272-"; "-331-"; "-336-"; "-228-"; "exploit"; "-398-"; "-311" ]

let turns =
    load (fun name -> String.CompareOrdinal(name, since) >= 0 && not (left |> List.exists name.Contains))
    |> List.sortBy (fun turn -> turn.Run, turn.Scenario, turn.Seed, turn.Page.Number)

let seen = HashSet<string>()
let fresh = turns |> List.filter (fun turn -> seen.Add(turn.Scenario + (turn.Page.Narration) + turn.Page.Beat))

let live (item: Item) = not (item.Tags.Contains "destroyed")

/// Words the page may use for a thing: its last word, and for a weapon the words people say instead.
let words (item: Item) =
    let name = Regex.Replace(item.Name.ToLowerInvariant(), @"\(.*?\)| of .*$", "").Trim()
    let last = (name.Split([| ' '; '-' |], StringSplitOptions.RemoveEmptyEntries) |> Array.tryLast |> Option.defaultValue name).TrimEnd('s')

    let other =
        if Regex.IsMatch(name, "sword|rapier|dagger|scimitar|axe") then [ "blade"; "weapon"; "sword"; "steel" ]
        elif Regex.IsMatch(name, "mace|hammer|staff|bow|spear|club") then [ "weapon" ]
        elif Regex.IsMatch(name, "tools") then [ "pick"; "tool" ]
        elif Regex.IsMatch(name, "pack") then [ "pack"; "satchel" ]
        else []

    last :: other |> List.distinct |> List.filter (fun word -> word.Length > 2)

let losing =
    Regex(
        @"\b(drop|dropp|los[et]|lose|losing|slip|fall|fell|fling|flung|throw|threw|hurl|toss|cast aside|give|gave|given|hand(s|ed|ing)? (it|the|his|her|over)|offer|snap|shatter|break|broke|splinter|crack|burn|sink|sank|sunk|swallow|swept|sweep|wash|torn|tear|tore|rip|wrench|snatch|steal|stole|taken|takes|took|seize|vanish|gone|leave|left|abandon|discard|surrender|tumbl|clatter|knock|disarm|plung|disappear|consum|spent|empt|spill|scatter|set (it )?down|lay|laid|place[sd]?|swallow|drift|carried away|out of reach|beyond reach|without (his|her|their)|useless|ruin|crumbl|dissolv|melt|shear)",
        RegexOptions.IgnoreCase
    )

let sentences (text: string) = Regex.Split((if isNull text then "" else text), @"(?<=[.!?;])\s+")

let names (text: string) (word: string) = Regex.IsMatch(text, $@"\b{Regex.Escape word}(s|es)?\b", RegexOptions.IgnoreCase)
let idOf (Destination target) = target

let rows =
    [ for turn in fresh do
          let after = Evolve.fold turn.Before (Evolve.pageEvents turn.Page)

          for who in turn.Before.Party do
              let hero = turn.Before.Characters[who].Name.Split(' ')[0]

              for item in World.itemsHeldBy who turn.Before |> List.filter live do
                  let still = after.Items.TryFind item.Id |> Option.exists (fun now -> now.Holder = HeldBy who && live now)
                  let quantity = after.Items.TryFind item.Id |> Option.map _.Quantity |> Option.defaultValue 0
                  let page = turn.Page
                  let texts = [ "input", page.Input; "beat", page.Beat; "narration", page.Narration; "summary", page.Summary ]
                  let about = words item

                  let hits =
                      [ for part, text in texts do
                            for sentence in sentences text do
                                if about |> List.exists (names sentence) then
                                    part, losing.IsMatch sentence, sentence.Contains(hero, StringComparison.OrdinalIgnoreCase) ]

                  let onIt = function
                      | TransferItem(id, target) when id = item.Id -> Some $"Transfer to {idOf target}"
                      | DestroyItem(id, _) when id = item.Id -> Some "Destroy"
                      | _ -> None

                  if not hits.IsEmpty then
                      {| run = turn.Run; scenario = turn.Scenario; seed = turn.Seed; page = page.Number; hero = turn.Before.Characters[who].Name; heroId = Id.character who
                         item = item.Name; itemId = Id.item item.Id; count = item.Quantity; countAfter = quantity; still = still
                         round = page.Round.IsSome
                         named = hits |> List.map (fun (part, _, _) -> part) |> List.distinct
                         losing = hits |> List.filter (fun (_, lost, _) -> lost) |> List.map (fun (part, _, _) -> part) |> List.distinct
                         heroNear = hits |> List.exists (fun (_, lost, near) -> lost && near)
                         ops = page.Requested |> List.choose onIt
                         refused = page.Rejected |> List.map _.Op |> List.choose onIt |} ]

printfn "%d turn pages, %d distinct, %d stories, %d runs" turns.Length fresh.Length (fresh |> List.distinctBy (fun turn -> turn.Run, turn.Scenario, turn.Seed)).Length (fresh |> List.distinctBy _.Run).Length
printfn "round pages %d" (fresh |> List.filter _.Page.Round.IsSome).Length
printfn "page-and-thing rows, the thing named: %d; still held: %d" rows.Length (rows |> List.filter _.still).Length
let candidates = rows |> List.filter (fun row -> row.still && not row.losing.IsEmpty)
printfn "still held, a losing word in a sentence that names it: %d rows on %d pages (hero in the sentence: %d)" candidates.Length (candidates |> List.distinctBy (fun row -> row.run, row.scenario, row.seed, row.page)).Length (candidates |> List.filter _.heroNear).Length
printfn "left the hero: %d; an op on it refused while still held: %d" (rows |> List.filter (fun row -> not row.still)).Length (rows |> List.filter (fun row -> row.still && not row.refused.IsEmpty)).Length
File.WriteAllLines(out, rows |> List.map Json.serialize)
