/// #399: how many foes are left for a new blind set, each once and none from the first two sets (no model; prints counts only).
///   dotnet fsi spikes/foe-aims-399/fresh.fsx
#load "items.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

/// The words of the page before the fight: one place in a story, whichever run replayed it or renamed its foes.
let startOf (page: Page) = page.Narration

let used =
    Items.load "tune" @ Items.load "foes"
    |> List.collect (fun item ->
        let _, foes, pages = Items.start item
        startOf (List.last pages) :: (foes |> List.map _.Name))
    |> Set.ofList

type Aim =
    | Money
    | Away
    | Food
    | Silent

let aimOf block =
    if Set.contains block (set [ "bandit"; "bandit-captain"; "pirate"; "goblin-warrior"; "goblin-boss" ]) then Money
    elif Srd.temperament (Some block) = Srd.Pack then Food
    elif Set.contains block (set [ "zombie"; "ghoul"; "shadow"; "specter"; "ghost"; "wight" ]) then Silent
    else Away

/// Every fight's start: the run, whether it is new to the sets, and each foe's name and aim by the proposal.
let fights =
    [ for folder in Directory.GetDirectories runs do
          let run = Path.GetFileName folder |> string
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              match (try Images.readSet file with _ -> Error "unreadable") with
              | Error _ -> ()
              | Ok stories ->
                  for _, _, pages in stories do
                      if not pages.IsEmpty && pages.Head.Number = 0 then
                          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

                          for (page, world), (next, _) in List.zip pages worlds |> List.pairwise do
                              if next.Round = Some 1 then
                                  let fight = world.Combat |> Option.orElse (next.Events |> List.tryPick (function FightBegan fight -> Some fight | _ -> None))

                                  let foes =
                                      fight
                                      |> Option.map _.Order
                                      |> Option.defaultValue []
                                      |> List.filter (fun one -> one.Side = FoeSide)
                                      |> List.choose (fun one -> world.Characters.TryFind one.Id)
                                      |> List.map (fun foe -> foe.Name, foe.StatBlock |> Option.map aimOf |> Option.defaultValue Away)

                                  if not foes.IsEmpty then run, startOf page, foes ]
    |> List.sortByDescending (fun (run, _, _) -> run)
    |> List.distinctBy (fun (_, start, _) -> start)

for from in [ "20261201"; "20261224" ] do
    let own = fights |> List.filter (fun (run, _, _) -> String.CompareOrdinal(run, from) >= 0)
    let having aim = own |> List.filter (fun (_, _, foes) -> foes |> List.exists (snd >> aim)) |> List.length
    printfn "runs from %s: %d different starts of a fight; some foe has an aim in %d, wants money in %d, food in %d, away in %d" from own.Length (having ((<>) Silent)) (having ((=) Money)) (having ((=) Food)) (having ((=) Away))

    // For a new set: starts the first two did not use, one foe of each start, no name twice.
    let left =
        own
        |> List.filter (fun (_, start, foes) -> not (used.Contains start) && not (foes |> List.exists (fst >> used.Contains)))
        |> List.collect (fun (_, start, foes) -> foes |> List.distinctBy snd |> List.map (fun (name, aim) -> start, name, aim))
        |> List.distinctBy (fun (_, name, _) -> name)

    printfn "  left for a new set, one a start and aim, no name twice: %A" (left |> List.countBy (fun (_, _, aim) -> aim))
