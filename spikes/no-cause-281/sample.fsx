/// #281, offline: every new Frightened or Poisoned a hero got outside a fight in eval runs since 11 Dec, and a fixed
/// random sample of them to read by hand (docs/design/no-cause-conditions.md §1).
///   dotnet fsi spikes/no-cause-281/sample.fsx <out folder>
/// Writes sheet.md (what a reader sees) and key.tsv (where each item is from).
#load "../refs.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = @"I:\Repos\RPGGen\evals\runs"
let out = fsi.CommandLineArgs[1]
let each = 30

type Give =
    { Key: string
      Condition: Condition
      Hero: string
      Minutes: int option
      Previous: string
      Page: Page
      Names: Map<CharacterId, string> }

let gives (run: string) (lines: Scorecard.SavedPage list) =
    let pages = lines |> List.map _.Page |> List.sortBy _.Number
    let first = List.head lines

    ((Evolve.empty, "", []), pages)
    ||> List.fold (fun (world, previous, found) page ->
        let after = Evolve.fold world (Evolve.pageEvents page)
        let rejected = page.Rejected |> List.map _.Op

        let fresh =
            if page.Number = 0 || page.Round.IsSome || world.Combat.IsSome || after.Combat.IsSome then
                []
            else
                page.Requested
                |> List.filter (fun op -> not (List.contains op rejected))
                |> List.choose (function
                    | AddCondition(who, _, (Condition.Frightened | Condition.Poisoned as condition), minutes) when
                        List.contains who world.Party
                        && not (world.Characters[who].Conditions.ContainsKey condition)
                        ->
                        Some
                            { Key = $"{run}/{first.Scenario}/{first.Seed}/{page.Number}/{Id.character who}/{condition}"
                              Condition = condition
                              Hero = world.Characters[who].Name
                              Minutes = minutes
                              Previous = previous
                              Page = page
                              Names = after.Characters |> Map.map (fun _ character -> character.Name) }
                    | _ -> None)
                |> List.distinctBy _.Key

        after, page.Narration, found @ fresh)
    |> fun (_, _, found) -> found

let all =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> Path.GetFileName folder >= "20261211" && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Array.toList
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.collect (snd >> gives (Path.GetFileName folder))
        |> List.toArray)
    |> Array.toList

let hash (text: string) = SHA256.HashData(Encoding.UTF8.GetBytes text) |> Convert.ToHexString

let sample =
    [ Condition.Frightened; Condition.Poisoned ]
    |> List.collect (fun condition ->
        all |> List.filter (fun give -> give.Condition = condition) |> List.sortBy (_.Key >> hash) |> List.truncate each)
    // Mixed, so a reader does not see one condition and then the other.
    |> List.sortBy (fun give -> hash ("order " + give.Key))

let rolls (give: Give) =
    let name who = give.Names.TryFind who |> Option.defaultValue "?"

    give.Page.Rolls
    |> List.map (function
        | Checked(who, check, dc, _, success) -> $"""{name who}: {check} against {dc}: {if success then "success" else "failure"}"""
        | Contested(who, _, against, _, won) -> $"""{name who} against {name against}: {if won then "won" else "lost"}"""
        | roll -> (string roll).Replace("\n", " "))
    |> function
        | [] -> "none"
        | lines -> String.concat "; " lines

let sheet =
    [ for index, give in List.indexed sample do
          $"## {index + 1}. {give.Hero}: {give.Condition}\n"
          $"Before: {give.Previous}\n"
          $"Player: {give.Page.Input}\n"
          $"Dice: {rolls give}\n"
          $"Beat: {give.Page.Beat}\n"
          $"Page: {give.Page.Narration}\n" ]

File.WriteAllLines(Path.Combine(out, "sheet.md"), sheet)
File.WriteAllLines(Path.Combine(out, "key.tsv"), sample |> List.mapi (fun index give -> $"{index + 1}\t{give.Key}"))
printfn "%A" (all |> List.countBy _.Condition)
