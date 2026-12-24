// #303 offline: the clues both readers say the page told plainly, not recorded there. Were they recorded on a later page,
// and on how many more pages was the same clue on offer? Usage: dotnet fsi spikes/won-look-303/late.fsx
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval
let told =
    File.ReadAllLines "spikes/won-look-303/told-labels.txt" |> List.ofArray |> List.map _.Split(' ')
    |> List.filter (fun parts -> parts[1] = "screened" && parts[5] = "W" && parts[7] = "W") |> List.map (fun parts -> parts[3])
let results =
    [ for run, ids in told |> List.groupBy (fun id -> (id.Split '|')[0]) do
          match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
          | Error problem -> failwithf "%A" problem
          | Ok stories ->
              for id in ids do
                  let key = id.Split '|'
                  let _, _, pages = stories |> List.find (fun (story, seed, _) -> story = key[1] && string seed = key[2])
                  let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                  let number = int key[3]
                  let at = pages |> List.findIndex (fun page -> page.Number = number)
                  let offers index = Notebook.cluesOnOffer worlds[index] pages[index].Number |> List.map (fun (_, clue) -> clue.Text)
                  // One clue on offer is certain; with more, the first (the screen kept one a page).
                  let clue = (offers at).Head
                  let foundOn = (List.last worlds).Notebook.Secrets |> List.collect _.Clues |> List.tryFind (fun kept -> kept.Text = clue) |> Option.bind _.FoundOn
                  let more = [ at + 1 .. pages.Length - 1 ] |> List.filter (fun index -> List.contains clue (offers index)) |> List.length
                  run, key[1], key[2], clue, (offers at).Length, foundOn |> Option.map (fun found -> found - number), more ]
printfn "%d pages, %d of them with one clue on offer; %d different clues" results.Length (results |> List.filter (fun (_, _, _, _, n, _, _) -> n = 1) |> List.length) (results |> List.distinctBy (fun (r, s, d, c, _, _, _) -> r, s, d, c) |> List.length)
let firsts = results |> List.distinctBy (fun (r, s, d, c, _, _, _) -> r, s, d, c)
printfn "never recorded: %d; recorded later: %A pages after" (firsts |> List.filter (fun (_, _, _, _, _, late, _) -> late.IsNone) |> List.length) (firsts |> List.choose (fun (_, _, _, _, _, late, _) -> late) |> List.sort)
printfn "further pages on offer after being told: %d in all" (firsts |> List.sumBy (fun (_, _, _, _, _, _, more) -> more))
