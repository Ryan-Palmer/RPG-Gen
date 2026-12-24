/// #284, offline: every distinct turn page where an accepted op took a hero's thing out of the party, with the page's words.
/// NOT NAMED: neither the player's words, the acts nor the beat name the thing, nor speak of gear or weapons in general.
///   dotnet fsi spikes/let-go-284/taken.fsx <since> [stories.txt | count]
#load "../condition-sources-281/pages.fsx"

open System
open System.Collections.Generic
open System.IO
open RPGGen.Core
open Pages

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let left = [ "395"; "-272-"; "-331-"; "-336-"; "-228-"; "exploit"; "-398-"; "-311" ]

let turns =
    match args |> List.tryItem 1 with
    | Some file when file <> "count" ->
        let wanted = File.ReadAllLines file |> Array.filter ((<>) "") |> Array.map (fun line -> let parts = line.Trim().Split ' ' in parts[0], parts[1], int parts[2]) |> Set.ofArray
        let runs = wanted |> Set.map (fun (run, _, _) -> run)
        load runs.Contains |> List.filter (fun turn -> wanted.Contains(turn.Run, turn.Scenario, turn.Seed))
    | _ -> load (fun name -> String.CompareOrdinal(name, args[0]) >= 0 && not (left |> List.exists name.Contains))
    |> List.sortBy (fun turn -> turn.Run, turn.Scenario, turn.Seed, turn.Page.Number)

let seen = HashSet<string>()
let fresh = turns |> List.filter (fun turn -> seen.Add(turn.Scenario + turn.Page.Narration + turn.Page.Beat))
printfn "%d distinct turn pages" fresh.Length
let quiet = args |> List.contains "count"

let named (item: Item) (text: string) =
    let name = Text.RegularExpressions.Regex.Replace(item.Name.ToLowerInvariant(), @"\(.*?\)| of .*$", "")
    let words = name.Split([| ' '; '-'; '\'' |], StringSplitOptions.RemoveEmptyEntries) |> Array.filter (fun word -> word.Length > 2 && word <> "the")
    let general =
        "gear|belongings|possessions|equipment|loot|spoils|everything"
        + (if item.Kind.IsWeapon then "|weapons?|blades?|swords?|steel|arms" else "")
        + (match item.Kind with Armor _ -> "|armou?r" | _ -> "")
    // Any word of the name counts: the rule must only drop what nobody can have meant.
    Text.RegularExpressions.Regex.IsMatch(text, $@"\b({general})\b", Text.RegularExpressions.RegexOptions.IgnoreCase)
    || words |> Array.exists (fun word -> text.Contains(word.TrimEnd 's', StringComparison.OrdinalIgnoreCase))

let mutable all, unnamed = 0, 0

for turn in fresh do
    let after = Evolve.fold turn.Before (Evolve.pageEvents turn.Page)
    for op in turn.Accepted do
        match op with
        | TransferItem(id, _) | DestroyItem(id, _) ->
            match turn.Before.Items.TryFind id with
            | Some({ Holder = HeldBy who } as item) when List.contains who turn.Before.Party && not (item.Tags.Contains "destroyed") ->
                let now = after.Items.TryFind id
                let gone = now |> Option.forall (fun now -> now.Tags.Contains "destroyed" || (match now.Holder with HeldBy other -> not (List.contains other after.Party) | _ -> true))
                let said = String.Join(" ", turn.Page.Input :: turn.Page.Beat :: (turn.Page.Actions |> List.map _.Intent))
                let hit = gone && not (named item said)
                if gone then all <- all + 1
                if hit then unnamed <- unnamed + 1
                if gone && quiet = false then
                    printf "%s" (if hit then "\nNOT NAMED" else "\nnamed")
                    let narration = turn.Page.Narration.Replace("\n", " ")
                    printfn "\n%s %s s%d p%d | %s: %s | %A\n PLAYER %s\n BEAT %s\n PAGE %s" turn.Run turn.Scenario turn.Seed turn.Page.Number turn.Before.Characters[who].Name item.Name (match op with TransferItem(_, to') -> $"to {to'}" | _ -> "destroyed") turn.Page.Input turn.Page.Beat narration
            | _ -> ()
        | _ -> ()
printfn "\ntaken by an op %d, the thing not named %d" all unnamed
