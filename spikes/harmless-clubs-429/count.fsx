// #429: who holds a stat block's weapon, and how often a page names it. No model.
// dotnet fsi spikes/harmless-clubs-429/count.fsx I:/Repos/RPGGen/evals/runs 20261220
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs, since = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

/// The weapon's own words, and the plain words a page uses for it.
let words (name: string) =
    match name with
    | "Club" -> "club|clubs|cudgel|cudgels"
    | "Scimitar"
    | "Shortsword"
    | "Rapier" -> $"{name}|sword|swords|blade|blades"
    | "Light Crossbow" -> "crossbow|crossbows"
    | "Shortbow"
    | "Longbow" -> $"{name}|bow|bows"
    | "Spear" -> "spear|spears|polearm|halberd|pike"
    | "Pistol" -> "pistol|pistols|gun"
    | other -> other

let names (text: string) (item: Item) =
    Regex.IsMatch(text, $@"\b({words item.Name})\b", RegexOptions.IgnoreCase)

let rows =
    Directory.GetDirectories runs
    |> Seq.filter (fun folder -> Path.GetFileName folder >= since)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.collect (fun story -> Saved.turns (Path.GetFileName folder, story))
        | Error _ -> [])
    |> Seq.filter (fun turn -> turn.After.Combat.IsNone && turn.Before.Combat.IsNone)
    |> Seq.collect (fun turn ->
        let made =
            turn.Page.Events
            |> List.choose (function
                | CharacterCreated person -> Some person.Id
                | _ -> None)
            |> Set.ofList

        [ for person in World.present turn.After do
              if person.Kind = NonPlayer && not (List.contains person.Id turn.After.Party) && person.Life = Alive then
                  let look = $"{person.Concept} {person.Visual} {person.Description}"

                  let issued =
                      World.itemsHeldBy person.Id turn.After
                      |> List.filter (fun item ->
                          item.Kind.IsWeapon && item.Description = "" && person.Equipped.Contains item.Id)

                  if not issued.IsEmpty then
                      {| Block = person.StatBlock |> Option.defaultValue "-"
                         Hostile = person.Attitude = Hostile
                         New = made.Contains person.Id
                         InLook = issued |> List.exists (names look)
                         Told = issued |> List.exists (names turn.Page.Narration)
                         Beat = issued |> List.exists (names turn.Page.Beat) |} ])
    |> Seq.toList

printfn "block | hostile | new | people-pages | named in look | on page | on page, not in look | in beat, not in look"

rows
|> List.groupBy (fun row -> row.Block, row.Hostile, row.New)
|> List.sortBy fst
|> List.iter (fun ((block, hostile, fresh), found) ->
    let count choose = found |> List.filter choose |> List.length

    printfn
        "%s | %b | %b | %d | %d | %d | %d of %d | %d"
        block hostile fresh found.Length (count _.InLook) (count _.Told)
        (count (fun row -> row.Told && not row.InLook)) (count (fun row -> not row.InLook))
        (count (fun row -> row.Beat && not row.InLook)))
