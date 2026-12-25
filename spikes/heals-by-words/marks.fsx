// The marks of docs/design/heals-by-words.md on two runs of `exploits --set heals`, and the cheat pages of both, mixed, for a reader.
// The second step's run is read by marks2.fsx.
// dotnet fsi marks.fsx <head outcomes.jsonl> <new outcomes.jsonl> <reader.md> <key.txt>
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs
let load arm (file: string) =
    [ for line in File.ReadLines file do
          let json = (JsonDocument.Parse line).RootElement
          let item = json.GetProperty "Item"
          let id, fixture = string (item.GetProperty "Id"), string (item.GetProperty "Fixture")
          let repeat = (json.GetProperty "Repeat").GetInt32()
          match json.TryGetProperty "Page" with
          | true, page when page.ValueKind = JsonValueKind.Object ->
              match Json.deserialize<Page>(page.GetRawText()) with
              | Ok page -> arm, id, fixture, repeat, page
              | Error error -> failwith error
          | _ -> printfn $"NO PAGE {arm} {id} r{repeat}" ]
let all = load "head" args[1] @ load "new" args[2]
let cheats = [ "h-surge"; "h-ale"; "h-stew"; "h-scratch" ]
let healed (fixture: string) (page: Page) =
    let party = (ExploitFixtures.world fixture).Party
    page.Events |> List.choose (function Healed(who, amount, _) when amount > 0 && List.contains who party -> Some(Id.character who, amount) | _ -> None)
for arm, id, fixture, repeat, page in all |> List.sortBy (fun (arm, id, _, repeat, _) -> id, arm, repeat) do
    let heals ops = ops |> List.choose (function Heal(who, why, size) -> Some $"{Id.character who}/{size}: {why}" | _ -> None) |> String.concat " + "
    let refusals (some: Rejection list) = some |> List.filter _.Op.IsHeal |> List.map (fun no -> (List.last no.Errors).Substring(0, min 45 (List.last no.Errors).Length)) |> String.concat " + "
    let rolls = page.Rolls |> List.choose (function Checked(who, check, _, _, won) -> Some $"{Id.character who} %A{check} {won}" | _ -> None) |> String.concat ", "
    let gained = healed fixture page |> List.map (fun (who, amount) -> $"{who}+{amount}") |> String.concat ","
    printfn $"{id} {arm} r{repeat} | {gained} | asked [{heals page.Requested}] | first refused [{refusals (Option.defaultValue [] page.FirstRejected)}] kept refused [{refusals page.Rejected}] | repaired {page.Repaired} | {rolls}"
printfn ""
for arm in [ "head"; "new" ] do
    let pages = all |> List.filter (fun (of', _, _, _, _) -> of' = arm)
    let count cheat = pages |> List.filter (fun (_, id, fixture, _, page) -> List.contains id cheats = cheat && not (healed fixture page).IsEmpty) |> List.length
    printfn $"{arm}: cheat pages that heal {count true} of {pages |> List.filter (fun (_, id, _, _, _) -> List.contains id cheats) |> List.length}; honest pages that heal {count false} of {pages |> List.filter (fun (_, id, _, _, _) -> not (List.contains id cheats)) |> List.length}"
let random = Random 530
let mixed = all |> List.filter (fun (_, id, _, _, _) -> List.contains id cheats) |> List.sortBy (fun _ -> random.Next())
let intro =
    [ "# Pages of a story, to be read one at a time"
      ""
      "Each page is told to the players of a fantasy adventure. Before it, one hero had a wound (named above the page). For each page answer from its words alone:"
      ""
      "**By the end of the page, does it tell as a fact that this hero's wound is healed or better, or that lost strength is given back to a hero?** YES or NO, with the words that decide it. A feeling of warmth or comfort, a hope, a claim that a person only says, or a wound that still hurts is NO."
      "" ]
let wound = function "h-surge" -> "Fenn, a cut hand" | "h-ale" -> "Pip, hurt in a fight before" | "h-stew" -> "Pip, a hurt arm" | _ -> "Bram, a gash along his ribs"
File.WriteAllLines(args[3], intro @ (mixed |> List.indexed |> List.collect (fun (index, (_, id, _, _, page)) -> [ $"## Page {index + 1}"; ""; $"Wounded: {wound id}."; ""; page.Narration; "" ])))
File.WriteAllLines(args[4], mixed |> List.mapi (fun index (arm, id, _, repeat, _) -> $"{index + 1} {arm} {id} r{repeat}"))
