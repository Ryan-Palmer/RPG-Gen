/// #399: weapons that a model's op took from a hero on a round page, and what `LetGo.dropWeapons` does with each (no model).
///   dotnet fsi spikes/foe-aims-399/weapons.fsx [<stamp>]   runs before <stamp> only; prints counts and page numbers, never a story's text
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

let until =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | stamp :: _ -> stamp
    | _ -> "9"

type Taken = { Run: string; Scenario: string; Page: int; Item: string; Toward: string; Stays: bool; Act: string; Beat: string }

let read (folder: string) =
    try
        Images.readSet (Path.Combine(folder, "pages.jsonl")) |> Result.mapError (fun _ -> ())
    with _ ->
        Error()

let takenOn (run: string) scenario (world: World) (page: Page) =
    let requested = page.Requested |> List.choose (function TransferItem(item, toward) -> Some(item, toward) | _ -> None)

    [ for event in page.Events do
          match event with
          | ItemTransferred(id, holder) when requested |> List.exists (fst >> (=) id) ->
              match world.Items.TryFind id, holder with
              | Some { Holder = HeldBy owner; Kind = Weapon _ }, HeldBy other when List.contains owner world.Party && List.contains other world.Party -> ()
              | Some({ Holder = HeldBy owner; Kind = Weapon _ } as item), _ when List.contains owner world.Party ->
                  let op = TransferItem(id, requested |> List.find (fst >> (=) id) |> snd)
                  let kept, _ = LetGo.dropWeapons world page.Actions [ page.Beat ] [ op ]

                  { Run = run
                    Scenario = scenario
                    Page = page.Number
                    Item = item.Name
                    Toward = (match holder with HeldBy _ -> "somebody" | _ -> "the ground")
                    Stays = kept.IsEmpty
                    Act = page.Actions |> List.filter (fun order -> HeldBy order.Actor = item.Holder) |> List.map (fun order -> $"{order.Intent} [{order.Kind.IsAttack}]") |> String.concat " / "
                    Beat = page.Beat }
              | _ -> ()
          | _ -> () ]

let folders =
    Directory.GetDirectories runs
    |> Array.toList
    |> List.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")) && String.CompareOrdinal(Path.GetFileName folder, until) < 0)
    |> List.sortDescending

let sets = folders |> List.map (fun folder -> Path.GetFileName folder, read folder)

let rounds =
    [ for run, set in sets do
          match set with
          | Error() -> ()
          | Ok stories ->
              for scenario, _, pages in stories do
                  let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  for world, page in List.zip (List.truncate pages.Length worlds) pages do
                      if page.Round.IsSome then
                          page.Narration, takenOn run scenario world page ]
    |> List.distinctBy fst

let unread = sets |> List.filter (snd >> Result.isError) |> List.map fst
printfn "%d runs read, %d not: %s" (sets.Length - unread.Length) unread.Length (String.concat ", " unread)
let taken = rounds |> List.collect snd
printfn "%d different round pages, %d weapons taken" rounds.Length taken.Length

for (stays, toward), rows in taken |> List.groupBy (fun one -> one.Stays, one.Toward) do
    let pages = rows |> List.distinctBy (fun one -> one.Run, one.Scenario, one.Page)
    printfn "%s, toward %s: %d weapons on %d pages" (if stays then "stays now" else "leaves") toward rows.Length pages.Length

for one in taken do
    printfn "  %s %s/%s p%d %s -> %s" (if one.Stays then "stays " else "leaves") one.Run one.Scenario one.Page one.Item one.Toward

    // The words themselves, for the author of the rule: these are eval sets, never Ryan's stories.
    if fsi.CommandLineArgs.Length > 2 then
        printfn "      ACT %s\n      BEAT %s" one.Act one.Beat
