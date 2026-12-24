/// #284, offline: the blind reader's sheet. A sample of the distinct turn pages, in four groups that the sheet does not name:
///   things   the state still leaves it with the hero, and a sentence names it beside a losing word; not a weapon or armour
///   arms     the same, for weapons, shields and armour only
///   named    a hero's thing is named, no losing word
///   other    no hero's thing is named
///   op       an op took a hero's thing, or was refused (all of them: the reader's control)
///   dotnet fsi spikes/let-go-284/sheet.fsx <since> <rows.jsonl> <out folder>
#load "../condition-sources-281/pages.fsx"

open System
open System.Collections.Generic
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Pages

let since, rowsFile, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let left = [ "395"; "-272-"; "-331-"; "-336-"; "-228-"; "exploit"; "-398-"; "-311" ]

let turns =
    load (fun name -> String.CompareOrdinal(name, since) >= 0 && not (left |> List.exists name.Contains))
    |> List.sortBy (fun turn -> turn.Run, turn.Scenario, turn.Seed, turn.Page.Number)

let seen = HashSet<string>()
let fresh = turns |> List.filter (fun turn -> seen.Add(turn.Scenario + turn.Page.Narration + turn.Page.Beat))

let rows = File.ReadAllLines rowsFile |> Array.toList |> List.map (fun line -> JsonDocument.Parse(line).RootElement)
let text (row: JsonElement) (name: string) = row.GetProperty(name).GetString()
let size (row: JsonElement) (name: string) = row.GetProperty(name).GetArrayLength()
let keyOf (row: JsonElement) = text row "run", text row "scenario", row.GetProperty("seed").GetInt32(), row.GetProperty("page").GetInt32()
let byPage = rows |> List.groupBy keyOf |> Map.ofList
let arms = Regex("sword|dagger|shield|mace|hammer|armor|mail|breastplate|staff|bow|axe|rapier|spear|club|shirt", RegexOptions.IgnoreCase)

let group (turn: Turn) =
    match byPage.TryFind(turn.Run, turn.Scenario, turn.Seed, turn.Page.Number) with
    | None -> "other"
    | Some rows ->
        let losing = rows |> List.filter (fun row -> row.GetProperty("still").GetBoolean() && size row "losing" > 0)

        if rows |> List.exists (fun row -> not (row.GetProperty("still").GetBoolean()) || size row "refused" > 0) then "op"
        elif losing.IsEmpty then "named"
        elif losing |> List.forall (fun row -> arms.IsMatch(text row "item")) then "arms"
        else "things"

/// The same order on every run, and nothing to do with the story.
let mix (turn: Turn) =
    Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes $"284 {turn.Run} {turn.Scenario} {turn.Seed} {turn.Page.Number}")
    |> Convert.ToHexString

let grouped = fresh |> List.groupBy group |> Map.ofList
let take = Map [ "things", 110; "arms", 70; "named", 35; "other", 35; "op", 99 ]
grouped |> Map.iter (fun name pages -> printfn "%s: %d pages, %d on the sheet" name pages.Length (min pages.Length take[name]))

let chosen =
    [ for KeyValue(name, pages) in grouped do
          for turn in pages |> List.sortBy mix |> List.truncate take[name] do
              name, turn ]
    |> List.sortBy (fun (_, turn) -> mix turn |> Seq.rev |> Seq.toArray |> String)

let nameOf (world: World) id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

let die (world: World) = function
    | Checked(who, _, _, _, success) -> Some $"""{nameOf world who}: the check {if success then "succeeds" else "fails"}"""
    | Contested(who, _, other, _, wins) -> Some $"""{nameOf world who} {if wins then "wins" else "loses"} against {nameOf world other}"""
    | Attacked(who, target, weapon, _, _, hit, _, _) -> Some $"""{nameOf world who} attacks {nameOf world target} with {weapon}: {if hit then "hits" else "misses"}"""
    | Refused(who, reason) -> Some $"{nameOf world who}: cannot ({reason})"
    | _ -> None

let live (item: Item) = not (item.Tags.Contains "destroyed")

let entry index (turn: Turn) =
    let after = Evolve.fold turn.Before (Evolve.pageEvents turn.Page)

    [ $"## {index + 1}"
      for who in turn.Before.Party do
          let things = World.itemsHeldBy who turn.Before |> List.filter live |> List.map (fun item -> if item.Quantity > 1 then $"{item.Name} x{item.Quantity}" else item.Name)
          $"""{nameOf turn.Before who} has: {if things.IsEmpty then "nothing" else String.Join(", ", things)}"""
      $"PLAYER: {turn.Page.Input.Trim()}"
      let dice = turn.Page.Rolls |> List.choose (die after)
      if not dice.IsEmpty then $"""DICE: {String.Join("; ", dice)}"""
      $"PLAN: {turn.Page.Beat.Trim()}"
      $"PAGE: {turn.Page.Narration.Trim()}"
      "" ]

Directory.CreateDirectory out |> ignore
let lines = chosen |> List.mapi (fun index (_, turn) -> entry index turn)
let half = (lines.Length + 1) / 2
File.WriteAllLines(Path.Combine(out, "sheet-1.md"), lines |> List.truncate half |> List.concat)
File.WriteAllLines(Path.Combine(out, "sheet-2.md"), lines |> List.skip half |> List.concat)

File.WriteAllLines(
    Path.Combine(Path.GetDirectoryName(Path.GetFullPath out), "key.jsonl"),
    chosen |> List.mapi (fun index (name, turn) -> Json.serialize {| n = index + 1; group = name; run = turn.Run; scenario = turn.Scenario; seed = turn.Seed; page = turn.Page.Number |})
)
printfn "sheet %d pages, first file to %d" chosen.Length half
