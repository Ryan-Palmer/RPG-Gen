/// #278, no model: turn actions ruled Impossible for lack of something the actor holds, and what the page then says.
/// Reasons are counted for all saved eval stories; pages where the actor holds a live weapon (or the named thing) while the
/// reason says they lack it go to .run/lost-278/impossible.txt.
///   dotnet fsi spikes/lost-items-278/impossible.fsx
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let lacks = Regex(@"\b(has no|have no|has not|no longer has|without|does not have|doesn't have|lacks|not carrying|isn't carrying|nobody has)\b", RegexOptions.IgnoreCase)
let loses = Regex(@"\b(empty|gone|missing|lost|loses|nothing but|no weapon|weaponless|unarmed|isn't there|not there)\b", RegexOptions.IgnoreCase)

type Row =
    { Run: string
      Story: string
      Page: Page
      Actor: Character
      Intent: string
      Reason: string
      Weapons: string list
      Named: string list }

let has (word: string) (text: string) = Regex.IsMatch(text, $@"\b{Regex.Escape word}\b", RegexOptions.IgnoreCase)
let lastWord (name: string) = name.Split(' ') |> Array.last

let analyse run story (pages: Page list) =
    ((Evolve.empty, []), pages |> List.sortBy _.Number)
    ||> List.fold (fun (world, rows) (page: Page) ->
        let found =
            [ if page.Round.IsNone then
                  for action in page.Actions do
                      match action.Kind, World.tryCharacter action.Actor world with
                      | Impossible reason, Some actor ->
                          let held = World.itemsHeldBy actor.Id world |> List.filter (fun item -> not (item.Tags.Contains "destroyed"))

                          { Run = run
                            Story = story
                            Page = page
                            Actor = actor
                            Intent = action.Intent
                            Reason = reason
                            Weapons = held |> List.filter _.Kind.IsWeapon |> List.map _.Name
                            Named = held |> List.map _.Name |> List.filter (fun name -> has (lastWord name) reason) }
                      | _ -> () ]

        Evolve.fold world (Evolve.pageEvents page), rows @ found)
    |> snd

let stories =
    Directory.GetDirectories(@"I:\Repos\RPGGen\evals\runs")
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.map (fun folder ->
        try
            File.ReadLines(Path.Combine(folder, "pages.jsonl"))
            |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
            |> Seq.toList
            |> List.groupBy (fun line -> line.Scenario, line.Seed)
            |> List.map (fun ((scenario, seed), lines) -> analyse (Path.GetFileName folder) $"{scenario}-s{seed}" (lines |> List.map _.Page))
        with error ->
            eprintfn $"skipped: {error.Message}"
            [])
    |> Array.toList
    |> List.concat

let rows = List.concat stories
printfn $"{stories.Length} stories, {rows.Length} actions ruled Impossible"

let plain (row: Row) = Regex.Replace(row.Reason, @"\b(Bram|Mira|Ysolde|Fenn|Pip|Hilde)('s)?\b", "X").ToLowerInvariant().TrimEnd '.'
for reason, group in rows |> List.groupBy plain |> List.sortByDescending (snd >> List.length) |> List.truncate 25 do
    let armed = group |> List.filter (fun row -> not row.Weapons.IsEmpty) |> List.length
    printfn $"  {group.Length,4}  {reason}   (actor holds a weapon: {armed})"

let wrong =
    rows
    |> List.filter (fun row ->
        lacks.IsMatch row.Reason
        && (not row.Named.IsEmpty || (has "weapon" row.Reason || has "weapons" row.Reason) && not row.Weapons.IsEmpty))

let told (row: Row) = loses.IsMatch row.Page.Beat
let where list = list |> List.distinctBy (fun row -> row.Run, row.Story) |> List.length
printfn $"says they lack what they hold: {wrong.Length} in {where wrong} stories; the beat then speaks of a loss: {wrong |> List.filter told |> List.length}"

for day, group in wrong |> List.groupBy (fun row -> row.Run[..7]) |> List.sortBy fst do
    let all = rows |> List.filter (fun row -> row.Run.StartsWith day) |> List.length
    printfn $"  {day}: {group.Length} of {all} Impossible"

let lines =
    [ for row in wrong do
          let weapons, named = String.concat ", " row.Weapons, String.concat ", " row.Named
          yield $"### {row.Run}/{row.Story} p{row.Page.Number} {row.Actor.Name}: {row.Reason}  [weapons: {weapons}; named: {named}]"
          yield $"  INPUT {row.Page.Input}"
          yield $"  INTENT {row.Intent}"
          yield $"  BEAT {row.Page.Beat}" ]

File.WriteAllLines(Path.Combine(__SOURCE_DIRECTORY__, "..", "..", ".run", "lost-278", "impossible.txt"), lines)
