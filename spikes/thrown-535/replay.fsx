/// #535: what `Throws.letGo` makes of every hero's order on the saved round pages. No model.
///   dotnet fsi spikes/thrown-535/replay.fsx   prints each different order that lets go of a weapon, and those that have a
///   verb for it and a weapon's name but are left alone (eval runs only)
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let read (folder: string) =
    try
        Images.readSet (Path.Combine(folder, "pages.jsonl")) |> Result.toOption
    with _ ->
        None

let maybe (text: string) =
    Regex.IsMatch(text, @"\b(?:throw\w*|threw|hurl\w*|toss\w*|fling\w*|flung|lob\w*|chuck\w*|launch\w*|drop\w*|let\w*|lay\w*|laid|puts?|discard\w*|abandon\w*|cast\w*|set\w*|plac\w*)\b", RegexOptions.IgnoreCase)

let rows =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          if File.Exists(Path.Combine(folder, "pages.jsonl")) then
              for _, _, pages in read folder |> Option.defaultValue [] do
                  let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  for world, page in List.zip (List.truncate pages.Length worlds) pages do
                      if page.Round.IsSome then
                          for order in page.Actions do
                              match world.Characters.TryFind order.Actor with
                              | Some actor when List.contains actor.Id world.Party ->
                                  let ofActor =
                                      page.Rolls
                                      |> List.filter (function
                                          | Attacked(who, _, _, _, _, _, _, _)
                                          | Closed(who, _, _)
                                          | Refused(who, _)
                                          | Skipped(who, _)
                                          | Unrolled who
                                          | Checked(who, _, _, _, _)
                                          | Contested(who, _, _, _, _) -> who = actor.Id
                                          | _ -> false)

                                  let thrown, dropped = Throws.letsGo world actor order
                                  let moved = Throws.letGo world order ofActor |> List.filter _.IsItemTransferred

                                  let isNear =
                                      maybe order.Intent
                                      && world.Items.Values |> Seq.exists (fun item -> item.Kind.IsWeapon && item.Holder = HeldBy actor.Id && Cues.namesThing order.Intent item)

                                  {| Text = page.Narration; Intent = order.Intent; Thrown = thrown |> List.map _.Name; Dropped = dropped |> List.map _.Name; Moved = moved.Length; Near = isNear |}
                              | _ -> () ]
    |> List.distinctBy (fun row -> row.Text, row.Intent)

let some = rows |> List.filter (fun row -> not (row.Thrown.IsEmpty && row.Dropped.IsEmpty))
printfn "%d orders of heroes (%d different); %d let go of a weapon by their words, %d of them moved one" rows.Length (rows |> List.distinctBy _.Intent).Length some.Length (some |> List.filter (fun row -> row.Moved > 0)).Length

for intent, own in some |> List.groupBy _.Intent |> List.sortBy fst do
    printfn "%3d moved %3d | %s | thrown %A dropped %A" own.Length (own |> List.sumBy _.Moved) intent own.Head.Thrown own.Head.Dropped

printfn "\nleft alone:"

for intent, own in rows |> List.filter (fun row -> row.Near && row.Thrown.IsEmpty && row.Dropped.IsEmpty) |> List.groupBy _.Intent do
    printfn "%3d | %s" own.Length intent
