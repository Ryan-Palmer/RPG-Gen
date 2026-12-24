// #429: who counts as what, for the draw and the score. The same code for both builds, so it does not use `Arms`.
// The DLLs come from the command line (`-r:<build folder>/...`, see play.sh), so that a build can be named.
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// The plain words a page uses for a stat block's weapon.
let words (weapon: string) =
    match weapon with
    | "Club" -> "clubs?|cudgels?"
    | "Greatclub" -> "greatclubs?|clubs?|cudgels?"
    | "Scimitar"
    | "Shortsword"
    | "Longsword"
    | "Rapier" -> $"{weapon}s?|swords?|blades?"
    | "Sickle" -> "sickles?|blades?"
    | "Dagger" -> "daggers?|knife|knives|blades?"
    | "Light Crossbow" -> "crossbows?|bolts?"
    | "Shortbow"
    | "Longbow" -> $"{weapon}s?|bows?|arrows?"
    | "Spear" -> "spears?|polearms?|halberds?|pikes?"
    | "Pistol" -> "pistols?"
    | other -> Regex.Escape other + "s?"

let names (weapon: string) (text: string) =
    Regex.IsMatch(text, $@"\b({words weapon})\b", RegexOptions.IgnoreCase)

let private weapons (world: World) (person: Character) =
    World.itemsHeldBy person.Id world
    |> List.filter (fun item -> item.Kind.IsWeapon && not (item.Tags.Contains "destroyed"))

let private others (world: World) =
    World.present world
    |> List.filter (fun person ->
        person.Kind = NonPlayer
        && person.Life = Alive
        && not (person.Tags.Contains "hidden")
        && not (List.contains person.Id world.Party))

let private fighting (world: World) (person: Character) =
    world.Combat
    |> Option.exists (fun fight -> fight.Order |> List.exists (fun combatant -> combatant.Id = person.Id))

/// The commoners here who mean the party no harm, with only the club they were made with, and no weapon in their look.
let harmless (world: World) =
    others world
    |> List.filter (fun person ->
        person.StatBlock = Some "commoner"
        && person.Attitude <> Hostile
        && not (fighting world person)
        && (match weapons world person with
            | [ item ] -> item.Name = "Club" && item.Description = "" && person.Equipped.Contains item.Id
            | _ -> false)
        && not (names "Club" $"{person.Visual} {person.Description}"))

/// Foes, and people made with another block (guards, bandits, scouts), each with a weapon.
let armed (world: World) =
    others world
    |> List.filter (fun person -> person.StatBlock <> Some "commoner" || person.Attitude = Hostile || fighting world person)
    |> List.map (fun person -> person, weapons world person |> List.map _.Name)
    |> List.filter (snd >> List.isEmpty >> not)

let tellsArmed (world: World) (text: string) =
    armed world |> List.collect snd |> List.exists (fun weapon -> names weapon text)

let readRun (runs: string) (run: string) =
    match StoryJudge.readStories (Path.Combine(runs, run)) with
    | Ok stories -> stories
    | Error _ -> []
