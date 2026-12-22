/// #278, no model: every new fact in the saved stories that names an item a party member holds before and after the page.
/// `ticket`: the soak's rule (spikes/soak-32/faults.fsx) calls it lost. Case details go to .run/lost-278/*.tsv for reading.
/// App stories are Ryan's own: counted, never written out.
///   dotnet fsi spikes/lost-items-278/facts.fsx [run name part]     (after a build of src/RPGGen.Eval)
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let main = @"I:\Repos\RPGGen"
let part = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue ""

type Hit =
    { Run: string
      Story: string
      Page: Page
      Holder: string
      Item: Item
      Equipped: bool
      Fact: string
      /// Already destroyed in the state before the page ended: a destroyed item keeps its holder and gets a tag.
      Destroyed: bool
      /// From a page's summary, not a fact.
      Summary: bool
      Ticket: bool }

/// How a party member's item left them on a page: an accepted op.
type Leaving =
    | ToPlace
    | Broken

let words (text: string) = Regex.Split(text.ToLowerInvariant(), "[^a-z']+") |> Array.filter ((<>) "")

let lossWords =
    Regex(@"\b(lost|loses|losing|missing|gone|weaponless|swept away|sank|sunk|swallowed|no longer (has|holds|carries))\b", RegexOptions.IgnoreCase)

let has (word: string) (text: string) = Regex.IsMatch(text, $@"\b{Regex.Escape word}\b", RegexOptions.IgnoreCase)

let family (item: Item) =
    let key = item.Name |> words |> Array.tryLast |> Option.defaultValue "?"
    if key.EndsWith "sword" then [ key; "sword"; "weapon" ] else [ key ]

let sentences (text: string) = Regex.Split(text, @"(?<=[.!?;])\s+") |> Array.toList

let leavings (pages: Page list) =
    ((Evolve.empty, []), pages |> List.sortBy _.Number)
    ||> List.fold (fun (before, found) page ->
        let owned id =
            before.Items.TryFind id
            |> Option.exists (fun item ->
                match item.Holder with
                | HeldBy who -> List.contains who before.Party
                | _ -> false)

        let here =
            [ for event in page.Events do
                  match event with
                  | ItemTransferred(id, InLocation _) when owned id -> ToPlace
                  | ItemDestroyed(id, _) when owned id -> Broken
                  | _ -> () ]

        Evolve.fold before (Evolve.pageEvents page), found @ here)
    |> snd

let analyse run story (pages: Page list) =
    ((Evolve.empty, []), pages |> List.sortBy _.Number)
    ||> List.fold (fun (before, hits) page ->
        let after = Evolve.fold before (Evolve.pageEvents page)

        let facts =
            page.Events
            |> List.choose (function
                | FactSet(key, value) -> Some(false, $"{key}: {value}")
                | _ -> None)
            |> fun facts -> facts @ (sentences page.Summary |> List.map (fun text -> true, text))

        let found =
            [ if not facts.IsEmpty then
                  for id in after.Party do
                      match World.tryCharacter id after with
                      | None -> ()
                      | Some holder ->
                          let held = World.itemsHeldBy id before |> List.map _.Id |> Set.ofList

                          for item in World.itemsHeldBy id after |> List.filter (fun item -> held.Contains item.Id) do
                              for summary, fact in facts do
                                  if family item |> List.exists (fun word -> has word fact) then
                                      { Run = run
                                        Story = story
                                        Page = page
                                        Holder = holder.Name
                                        Item = item
                                        Equipped = holder.Equipped.Contains item.Id
                                        Fact = fact
                                        Destroyed = item.Tags.Contains "destroyed"
                                        Summary = summary
                                        Ticket = lossWords.IsMatch fact && has holder.Name fact } ]

        after, hits @ found)
    |> snd

let read parse file =
    File.ReadLines file |> Seq.filter (fun line -> line.Trim() <> "") |> Seq.map parse |> Seq.toList

let good list = list |> List.choose Result.toOption

let evalWork =
    Directory.GetDirectories(Path.Combine(main, "evals", "runs"))
    |> Array.filter (fun folder -> Path.GetFileName(folder).Contains part && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.map (fun folder ->
        fun () ->
            read Json.deserialize<Scorecard.SavedPage> (Path.Combine(folder, "pages.jsonl"))
            |> good
            |> List.groupBy (fun line -> line.Scenario, line.Seed)
            |> List.map (fun ((scenario, seed), lines) ->
                let pages = lines |> List.map _.Page
                analyse (Path.GetFileName folder) $"{scenario}-s{seed}" pages, leavings pages))

let appWork =
    if part <> "" then
        [||]
    else
        Directory.GetDirectories(Path.Combine(main, "stories"))
        |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
        |> Array.map (fun folder ->
            fun () -> [ read Json.deserialize<Page> (Path.Combine(folder, "pages.jsonl")) |> good |> fun pages -> analyse "app" "app" pages, leavings pages ])

let run work =
    work |> Array.Parallel.map (fun job -> try job () with error -> eprintfn $"skipped: {error.Message}"; []) |> Array.toList |> List.concat

let report name (stories: (Hit list * Leaving list) list) =
    let hits = stories |> List.collect fst
    let left = stories |> List.collect snd

    let count label (choose: Hit -> bool) =
        let facts = hits |> List.filter choose |> List.distinctBy (fun hit -> hit.Run, hit.Story, hit.Page.Number, hit.Fact)
        let where = facts |> List.distinctBy (fun hit -> hit.Run, hit.Story)
        let real = facts |> List.filter (fun hit -> not hit.Destroyed)
        printfn $"  {label}: {facts.Length} in {where.Length} stories; the item not destroyed: {real.Length}"

    printfn $"{name}: {stories.Length} stories"
    count "facts naming an item" (fun hit -> not hit.Summary)
    count "facts, the ticket's rule" (fun hit -> hit.Ticket && not hit.Summary)
    count "summaries, the ticket's rule" (fun hit -> hit.Ticket && hit.Summary)
    printfn $"  a member's item left in a place by an op: {left |> List.filter _.IsToPlace |> List.length}; destroyed by an op: {left |> List.filter _.IsBroken |> List.length}"
    hits

let evalHits = run evalWork |> report "eval"
run appWork |> report "app" |> ignore

let oneLine (text: string) = Regex.Replace(text, @"\s+", " ")
let folder = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", ".run", "lost-278")
Directory.CreateDirectory folder |> ignore

let row (hit: Hit) =
    let worn = (if hit.Equipped then "equipped" else "carried") + (if hit.Destroyed then ", destroyed" else "")
    $"{hit.Ticket}\t{hit.Run}/{hit.Story}\tp{hit.Page.Number}\t{hit.Holder}\t{hit.Item.Name} [{Id.item hit.Item.Id}] {worn}\t{oneLine hit.Fact}"

File.WriteAllLines(Path.Combine(folder, "facts.tsv"), evalHits |> List.filter (fun hit -> not hit.Summary) |> List.map row)

let story (hit: Hit) =
    [ $"### {hit.Run}/{hit.Story} p{hit.Page.Number}: {hit.Holder}, {hit.Item.Name} ({Id.item hit.Item.Id}), equipped {hit.Equipped}, round {hit.Page.Round.IsSome}"
      $"FACT {hit.Fact}"
      $"INPUT {hit.Page.Input}"
      $"ACTIONS {Json.serialize hit.Page.Actions}"
      $"BEAT {hit.Page.Beat}"
      $"OPS {Json.serialize hit.Page.Requested}"
      $"REJECTED {Json.serialize hit.Page.Rejected}"
      $"FIRST {Json.serialize hit.Page.FirstOps}"
      $"NARRATION {oneLine hit.Page.Narration}"
      "" ]

File.WriteAllLines(Path.Combine(folder, "cases.txt"), evalHits |> List.filter (fun hit -> hit.Ticket && not hit.Destroyed && not hit.Summary) |> List.collect story)

File.WriteAllLines(
    Path.Combine(folder, "summaries.tsv"),
    evalHits |> List.filter (fun hit -> hit.Ticket && hit.Summary && not hit.Destroyed) |> List.map row
)
