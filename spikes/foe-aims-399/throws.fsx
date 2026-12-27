/// #399: on saved round pages, a hero's own order that throws, drops or gives a weapon they hold: did the Resolver ask an op for it, and
/// would the guard (`LetGo.dropWeapons`) refuse one? No model.
///   dotnet fsi spikes/foe-aims-399/throws.fsx   prints counts by run, never a story's text
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let read (folder: string) =
    try
        Images.readSet (Path.Combine(folder, "pages.jsonl")) |> Result.toOption
    with _ ->
        None

let rows =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sortDescending do
          if File.Exists(Path.Combine(folder, "pages.jsonl")) then
              for scenario, _, pages in read folder |> Option.defaultValue [] do
                  let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  for world, page in List.zip (List.truncate pages.Length worlds) pages do
                      if page.Round.IsSome then
                          for item in world.Items.Values do
                              match item.Kind, item.Holder with
                              | Weapon _, HeldBy owner when List.contains owner world.Party && not (item.Tags.Contains "destroyed") ->
                                  let own = page.Actions |> List.filter (fun order -> order.Actor = owner)

                                  let letsGo =
                                      own
                                      |> List.exists (fun order ->
                                          Text.RegularExpressions.Regex.IsMatch(order.Intent, @"\b(?:throws?|hurls?|lobs?|toss(?:es)?|drops?|hands?|lays?)\b")
                                          && Cues.namesThing order.Intent item)

                                  let isRefused =
                                      [ "here"; "somebody" ]
                                      |> List.exists (fun toward ->
                                          LetGo.dropWeapons world page.Actions [ page.Beat ] [ TransferItem(item.Id, Destination toward) ] |> snd |> List.isEmpty |> not)

                                  if letsGo then
                                      let isAsked =
                                          page.Requested
                                          |> List.exists (function
                                              | TransferItem(id, _) | DestroyItem(id, _) -> id = item.Id
                                              | _ -> false)

                                      let isThrow =
                                          page.Actions |> List.exists (fun order -> order.Actor = owner && order.Kind.IsAttack && Text.RegularExpressions.Regex.IsMatch(order.Intent, @"\b(?:throw|hurl|lob)"))

                                      let act = page.Actions |> List.filter (fun order -> order.Actor = owner) |> List.map _.Intent |> String.concat " "
                                      {| Run = Path.GetFileName folder; Scenario = scenario; Text = page.Narration; Item = item.Id; Asked = isAsked; Refused = isRefused; Throw = isThrow; Act = act |}
                              | _ -> () ]
    |> List.distinctBy (fun row -> row.Text, row.Item)

printfn "the guard would refuse an op for %d of %d" (rows |> List.filter _.Refused).Length rows.Length

for isNew, some in rows |> List.groupBy (fun row -> row.Run.Contains "399-last") do
    for isThrow, own in some |> List.groupBy _.Throw do
        let asked = own |> List.filter _.Asked
        printfn "%s, %s: %d weapons let go of (%d different orders), an op asked for %d (%d different orders)" (if isNew then "the last run" else "before it") (if isThrow then "thrown at a foe" else "any other order") own.Length (own |> List.distinctBy _.Act).Length asked.Length (asked |> List.distinctBy _.Act).Length

for (run, scenario), own in rows |> List.groupBy (fun row -> row.Run, row.Scenario) do
    printfn "  %s/%s: %d, asked %d" run scenario own.Length (own |> List.filter _.Asked).Length
