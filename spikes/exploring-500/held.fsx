// #500 offline (no model). For every turn page with a looking roll or a move: what the world held at the party's place
// before the page, what was rolled, and what the page made.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/exploring-500/held.fsx <runs folder> <part of a run name>[,<scenario>...]
#load "../story-bugs/saved.fsx"

open RPGGen.Core
open RPGGen.Engine.Prompts

let looking = set [ Investigation; Perception; Insight; History; Arcana; Religion; Nature; Survival; Medicine ]
let part, only =
    match fsi.CommandLineArgs[2].Split ',' |> List.ofArray with
    | head :: rest -> head, set rest
    | [] -> "", Set.empty

for run, story in Saved.stories fsi.CommandLineArgs[1] do
    if run.Contains part && (only.IsEmpty || only.Contains story.Scenario) then
        for turn in Saved.turns (run, story) do
            let world = turn.Before
            let page = turn.Page
            let here = world.PartyLocation
            let place = world.Locations.TryFind here
            let people =
                [ for character in world.Characters.Values do
                      if character.Location = here && not (List.contains character.Id world.Party) then character.Name ]
            let things = World.itemsAt here world |> List.map _.Name
            let offers = Notebook.cluesOnOffer world page.Number |> List.map (fun (_, clue) -> $"{clue.Text} <{clue.Site}>")
            let rolls =
                page.Rolls |> List.choose (function
                    | Checked(_, SkillCheck skill, dc, _, won) -> Some $"""{skill} {dc} {(if won then "WON" else "lost")}{(if looking.Contains skill then "" else " (deed)")}"""
                    | _ -> None)
            let found =
                turn.After.Notebook.Secrets |> List.collect _.Clues |> List.filter (fun clue -> clue.FoundOn = Some page.Number) |> List.map _.Text
            printfn $"\n## {turn.Story} p{page.Number} | {page.Input}"
            printfn $"  ROLLS {rolls}"
            printfn $"""  PLACE {place |> Option.map (fun p -> $"{p.Name}: {p.Description}; tags {Set.toList p.Tags}")}"""
            printfn $"  PEOPLE {people} THINGS {things}"
            printfn $"  ON OFFER {offers}"
            printfn $"  FOUND {found}"
