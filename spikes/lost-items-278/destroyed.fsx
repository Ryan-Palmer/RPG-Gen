/// #278 follow-up, no model: DestroyItem ops on a party member's item whose reason names another of the party's items and
/// not the one destroyed ("hilde-warhammer: the shield was lost").
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let last (item: Item) = (item.Name.Split ' ' |> Array.last).ToLowerInvariant()
let says (text: string) (word: string) = Regex.IsMatch(text, $@"\b{Regex.Escape word}\b", RegexOptions.IgnoreCase)

let hits =
    Directory.GetDirectories(@"I:\Repos\RPGGen\evals\runs")
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.collect (fun folder ->
        File.ReadLines(Path.Combine(folder, "pages.jsonl"))
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.collect (fun ((scenario, seed), lines) ->
            ((Evolve.empty, []), lines |> List.map _.Page |> List.sortBy _.Number)
            ||> List.fold (fun (world, found) (page: Page) ->
                let here =
                    [ for event in page.Events do
                          match event with
                          | ItemDestroyed(id, reason) ->
                              match world.Items.TryFind id with
                              | Some({ Holder = HeldBy who } as item) when List.contains who world.Party ->
                                  // Any party member's, destroyed ones too: the thing named may already be gone or handed over.
                                  let others =
                                      world.Items.Values
                                      |> Seq.filter (fun other ->
                                          match other.Holder with
                                          | HeldBy holder -> List.contains holder world.Party && last other <> last item
                                          | _ -> false)
                                      |> Seq.filter (last >> says reason)
                                      |> Seq.toList

                                  let wrong = not (says reason (last item)) && not others.IsEmpty
                                  yield wrong, $"{Path.GetFileName folder}/{scenario}-s{seed} p{page.Number} {Id.item id}: {reason}"
                              | _ -> ()
                          | _ -> () ]

                Evolve.fold world (Evolve.pageEvents page), found @ here)
            |> snd)
        |> List.toArray)

printfn $"{hits.Length} of a member's items destroyed; the reason names another of the party's items: {hits |> Array.filter fst |> Array.length}"
for _, text in hits |> Array.filter fst do printfn $"  {text}"
