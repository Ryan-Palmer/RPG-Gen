// How often does the party come to a place, and how long has it been there (#388)? No model.
//   dotnet fsi spikes/same-images-381/places.fsx <runs> spikes/story-reading/key.json
#load "arms.fsx"

open RPGGen.Core
open Common
open Arms

let turns = load fsi.CommandLineArgs[1] fsi.CommandLineArgs[2] |> List.filter isTurn
let onPlace (turn: Turn) =
    let here = turn.After.Party |> List.tryHead |> Option.map (fun id -> turn.After.Characters[id].Location)
    here, turn.Page.Events |> List.filter (fun event -> event.IsTagSet || event.IsDescriptionUpdated || event.IsExitAdded || event.IsLocationCreated)

printfn "moved %d of %d" (turns |> List.filter moved |> List.length) turns.Length
for turn in turns |> List.filter (fun turn -> not (moved turn) && not (snd (onPlace turn)).IsEmpty) |> List.truncate 12 do printfn "%A" (onPlace turn)
for set in [ "tune"; "gate" ] do
    let pages = pagesOf set
    printfn "%s: %d of %d moved" set (pages |> List.filter moved |> List.length) pages.Length

let count name rule =
    let some = turns |> List.filter rule
    printfn "%s: %s; tune %d, gate %d" name (percent some.Length turns.Length) (pagesOf "tune" |> List.filter rule |> List.length) (pagesOf "gate" |> List.filter rule |> List.length)

let looks (turn: Turn) =
    turn.Page.Rolls |> List.exists (function
        | RollResult.Checked(_, SkillCheck(Perception | Investigation), _, _, _) -> true
        | _ -> false)

let looksWon (turn: Turn) =
    turn.Page.Rolls |> List.exists (function
        | RollResult.Checked(_, SkillCheck(Perception | Investigation), _, _, true) -> true
        | _ -> false)

let changed (turn: Turn) =
    let here = fst (onPlace turn)
    turn.Page.Events |> List.exists (function
        | TagSet(EntityRef.Location place, tag) -> Some place = here && not (turn.Before.Locations.TryFind place |> Option.exists (fun place -> Seq.contains tag place.Tags))
        | _ -> false)

count "moved" moved
count "looks" looks
count "looks, won" looksWon
count "changed" changed
count "moved, looks or changed" (fun turn -> moved turn || looks turn || changed turn)
count "moved or looks won" (fun turn -> moved turn || looksWon turn)
for key, some in turns |> List.collect (fun turn -> turn.Page.Actions |> List.map (fun action -> (sprintf "%A" action.Kind).Split([|' ';'\n';'('|])[0])) |> List.countBy id do printfn "  %s %d" key some
