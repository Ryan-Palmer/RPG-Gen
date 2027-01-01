// A job's thing made twice (docs/design/same-goal.md): every pair that the two rules act on in the saved stories, no model.
//   dotnet fsi spikes/same-thing/goals.fsx <evals/runs> <file with paths of other pages.jsonl> <report in .run>   (the report holds story text: never commit it)
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open Saved

let runs, others, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let byHand =
    File.ReadAllLines others
    |> Seq.choose (fun path ->
        try
            let folder = DirectoryInfo(Path.GetDirectoryName path)
            match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
            | Ok story -> Some(folder.Name, story.Pages)
            | Error _ -> None
        with _ -> None)

let ofRuns = stories runs |> Seq.map (fun (run, story) -> $"{run} {story.Scenario}/{story.Seed}", story.Pages)
let words = Objects.words

let finds =
    [ for name, pages in Seq.append byHand ofRuns do
          let whole = pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
          let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
          let jobs = worlds |> List.exists (fun world -> world.Hooks |> List.exists (fun hook -> hook.Place |> Option.exists _.Thing.IsSome))
          if jobs then
              "0 a story with a job's thing", name, whole.Head, "", ""
              for index, page in List.indexed whole do
                  if index > 0 then
                      let before, earlier = worlds[index], List.take index whole
                      let kept = JobEnd.unmade before page.Requested
                      for op in page.Requested |> List.except kept do
                          match op with
                          | CreateItem made -> "1 not made", name, page, $"{made.Name} | {made.Description}", ""
                          | _ -> ()
                      let known = JobEnd.withCopies earlier before
                      for hook, now in List.zip before.Hooks known.Hooks do
                          let thing (hook: Hook) = hook.Place |> Option.bind _.Thing |> Option.bind before.Items.TryFind
                          if thing hook <> thing now then
                              match thing hook, thing now with
                              | Some own, Some copy -> "2 counts", name, page, $"{copy.Name} | {copy.Description}", $"{own.Name} // {hook.Place.Value.Done}"
                              | _ -> ()
                      // The control: whatever else in the world has a main word of the thing's, whoever has it, and the rules leave it alone.
                      for hook in before.Hooks do
                          match hook.Place |> Option.bind _.Thing |> Option.bind before.Items.TryFind with
                          | Some own when hook.Taken.IsNone || World.isOpenJob before hook ->
                              for item in before.Items.Values do
                                  if item.Id <> own.Id
                                     && not (Set.isEmpty (Set.intersect (Objects.headWords item.Name) (words $"{own.Name} {hook.Place.Value.Done}")))
                                     && not (known.Hooks |> List.exists (fun now -> now.Key = hook.Key && now.Place |> Option.bind _.Thing = Some item.Id)) then
                                      let whose = if World.keeperOf before item |> Option.exists (fun who -> List.contains who before.Party) then "PARTY " else ""
                                      "3 left alone", name, page, $"{whose}{item.Name} | {item.Description}", $"{own.Name} // {hook.Place.Value.Done}"
                          | _ -> () ]

let text =
    finds
    |> List.groupBy (fun (rule, _, _, copy, own) -> rule, copy, own)
    |> List.sort
    |> List.map (fun ((rule, copy, own), all) ->
        let _, story, page, _, _ = all.Head
        $"{rule} x{all.Length} [{story} p{page.Number}] {copy}  <=  {own}\n      IN: {page.Input}")

File.WriteAllLines(report, text)
for rule, all in finds |> List.groupBy (fun (rule, _, _, _, _) -> rule) |> List.sortBy fst do
    let pairs = all |> List.distinctBy (fun (_, _, _, copy, own) -> copy, own)
    printfn "%s: %d pages, %d pairs, %d stories" rule all.Length pairs.Length (all |> List.distinctBy (fun (_, story, _, _, _) -> story) |> List.length)
