// #382: turn pages where a member's look or search failed and no roll of the party's was won. No model.
// dotnet fsi spikes/refused-acts/looks.fsx <runs folder> <out.tsv> [first run]
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs, out, first =
    fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], (fsi.CommandLineArgs |> Array.tryItem 3 |> Option.defaultValue "")

let isLook = function SkillCheck(Perception | Investigation) -> true | _ -> false

let pages =
    [ for story in Saved.stories runs do
          if String.CompareOrdinal(fst story, first) >= 0 then
              for turn in Saved.turns story do
                  if turn.Page.Round.IsNone then
                      let looks = turn.Page.Rolls |> List.filter (function Checked(_, check, _, _, false) -> isLook check | _ -> false)
                      if not looks.IsEmpty && not (Denials.partyWon turn.Before turn.Page.Rolls) then yield turn ]
    |> List.distinctBy (fun turn -> turn.Story, turn.Page.Number, turn.Page.Input)

let made (turn: Saved.Turn) = turn.Page.Events |> List.exists (function ItemCreated _ | LoreAdded _ | FactSet _ | ExitAdded _ -> true | _ -> false)
let offered (turn: Saved.Turn) = not (Notebook.cluesOnOffer turn.Before turn.Page.Number).IsEmpty
let recorded (turn: Saved.Turn) =
    let known (world: World) = world.Notebook.Secrets |> List.collect _.Clues |> List.filter _.FoundOn.IsSome |> List.length
    known turn.After > known turn.Before
printfn $"failed looks, nothing won: {pages.Length} pages; a clue was on offer {pages |> List.filter offered |> List.length}; a clue came to be known {pages |> List.filter recorded |> List.length}; a thing, lore, fact or way made {pages |> List.filter made |> List.length}"
let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()
File.WriteAllLines(out, [ for turn in pages -> String.Join("\t", turn.Run, turn.Story, turn.Page.Number, offered turn, recorded turn, clean turn.Page.Input, clean turn.Page.Beat, clean turn.Page.Narration) ])
