// #315 offline, for "I don't like the idea of a forced clock" (Ryan, 23 Dec): what moved each step of the filled clocks
// that both #286 readers called a foe, and a sheet for readers of what the party did meanwhile.
// Usage: dotnet fsi spikes/clock-foes-315/causes.fsx <out folder>
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let labels =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "..", "dangers-286", "labels.tsv")) |> Array.skip 1 |> Array.map _.Split('\t')
    |> Array.filter (fun row -> row[3] = "FOE" && row[4] = "FOE") |> Array.toList

let rested (page: Page) = page.Actions |> List.exists (fun action -> match action.Kind with TakeRest LongRest -> true | _ -> false)

let out = fsi.CommandLineArgs[1]
Directory.CreateDirectory out |> ignore

let rows =
    [ for index, row in List.indexed labels do
          let cut = row[0].LastIndexOf '/'
          let run, story = row[0].Substring(0, cut), row[0].Substring(cut + 1)
          let pages =
              match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with
              | Ok set -> set |> List.pick (fun (name, seed, pages) -> if $"{name}-s{seed}" = story then Some pages else None)
              | Error error -> failwith error
          let worlds = Pacing.worldsOf pages
          let held (world: World) = world.Notebook.Clocks |> List.tryFind (fun clock -> clock.Name = row[2])
          let steps = List.zip pages worlds
          let filled = int row[1]
          let wrote = steps |> List.find (fun (_, world) -> (held world).IsSome) |> fun (page, _) -> page.Number
          let now = worlds[filled]
          let clock = (held now).Value
          let front = now.Arc |> Option.exists (fun arc -> arc.Acts |> List.exists (fun act -> act.Front.Name = clock.Name))
          let causes =
              [ for (_, before), (page, after) in List.pairwise steps do
                    match held before, held after with
                    | Some old, Some next when next.Filled > old.Filled && page.Number <= filled ->
                        let nudged = after.Notebook.Pending |> List.contains (Complication(Some old.Steps[old.Filled]))
                        page.Number, (if nudged then "stuck" elif rested page then "rest" else "pages")
                    | _ -> () ]
          let holds =
              List.pairwise steps
              |> List.filter (fun ((_, before), (page, after)) ->
                  page.Number <= filled && page.Round.IsNone
                  && (match held before, held after with
                      | Some old, Some next -> next.Filled = old.Filled && next.Waited = 0 && old.Waited > 0
                      | _ -> false))
              |> List.length
          let id = $"s{index + 1:D2}"
          File.WriteAllLines(
              Path.Combine(out, id + ".md"),
              [ yield $"# {id}: {clock.Name}"
                yield $"The plan was written after page {wrote}; its last step came after page {filled}. Its steps:"
                yield! clock.Steps |> List.mapi (fun step text -> $"{step + 1}. {text}")
                yield ""
                for page in pages do
                    if page.Number >= max 0 (wrote - 4) && page.Number <= filled then
                        yield $"## Page {page.Number}"
                        if page.Input <> "" then yield $"The player wrote: {page.Input}"
                        yield $"What happened: {page.Beat}"
                        yield "" ])
          id, front, wrote, filled, causes, holds, row[0], clock.Name ]

for id, front, wrote, filled, causes, holds, story, name in rows do
    let told = causes |> List.map (fun (page, cause) -> $"p{page} {cause}") |> String.concat ", "
    printfn "%s front=%b p%d-%d  [%s] set back %d  %s: %s" id front wrote filled told holds story name
let all = rows |> List.collect (fun (_, _, _, _, causes, _, _, _) -> causes |> List.map snd)
printfn "%d clocks; steps moved by: %A; last step by: %A" rows.Length (List.countBy id all) (rows |> List.countBy (fun (_, _, _, _, causes, _, _, _) -> causes |> List.last |> snd))
printfn "every step by pages alone: %d" (rows |> List.filter (fun (_, _, _, _, causes, _, _, _) -> causes |> List.forall (snd >> (=) "pages")) |> List.length)
