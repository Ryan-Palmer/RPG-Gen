// #288 offline (no model). How often saved stories take a long rest, where, and how far apart.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/player-paced/rests.fsx <fewest turn pages>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = int fsi.CommandLineArgs[1]
let turnPage (page: Page) = page.Number > 0 && page.Round.IsNone

let stories =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file && not (folder.Contains "-223-") then
              match Images.readSet file with
              | Error _ -> ()
              | Ok found ->
                  for name, _, pages in found do
                      let pages = List.ofSeq pages
                      let turns = pages |> List.filter turnPage |> List.length

                      if turns >= fewest && not (name.StartsWith "foe-") then
                          let worlds =
                              pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

                          let rests =
                              List.zip pages worlds
                              |> List.filter (fst >> turnPage)
                              |> List.indexed
                              |> List.choose (fun (index, (page, world)) ->
                                  if
                                      page.Actions
                                      |> List.exists (fun action ->
                                          match action.Kind with
                                          | TakeRest LongRest -> true
                                          | _ -> false)
                                  then
                                      Some(index, world.Judged.TryFind world.PartyLocation = Some true, name)
                                  else
                                      None)

                          turns, name, rests ]

let total = stories |> List.sumBy (fun (turns, _, _) -> turns)
let rests = stories |> List.collect (fun (_, _, rests) -> rests)
let gaps = stories |> List.collect (fun (_, _, rests) -> rests |> List.map (fun (index, _, _) -> index) |> List.pairwise |> List.map (fun (a, b) -> b - a)) |> List.sort
printfn "%d stories of %d+ turn pages, %d pages" stories.Length fewest total
printfn "long rests %d, one every %.1f pages; stories with none %d; rests in a safe place %d" rests.Length (float total / float (max 1 rests.Length)) (stories |> List.filter (fun (_, _, r) -> r.IsEmpty) |> List.length) (rests |> List.filter (fun (_, safe, _) -> safe) |> List.length)
if not gaps.IsEmpty then printfn "pages between two rests: median %d; %d of %d are the very next page" gaps[gaps.Length / 2] (gaps |> List.filter ((=) 1) |> List.length) gaps.Length
for kind, group in stories |> List.groupBy (fun (_, name, _) -> let parts = name.Split '-' in parts[parts.Length - 1]) |> List.sortByDescending (snd >> List.length) |> List.truncate 8 do
    let pages = group |> List.sumBy (fun (turns, _, _) -> turns)
    let rests = group |> List.sumBy (fun (_, _, r) -> r.Length)
    printfn "  %-14s %3d stories, %5d pages, %3d rests" kind group.Length pages rests
