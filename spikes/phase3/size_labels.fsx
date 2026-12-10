// #114: what the size-word rule (Checklist rule 9) does to Ryan's labelled questions: a labelled attribute the new
// checklist no longer produces for that character cannot be asked. Scores the saved judged run on the rest, and lists
// the controls whose attribute changed. Build first; `dotnet fsi spikes/phase3/size_labels.fsx [run folder]` (no model).
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let worktree = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
let run = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue (Path.Combine(worktree, "evals", "runs", "20261209-161932-img-base-a"))

let characters =
    match Images.readSet (Path.Combine(worktree, "evals", "images", "dev.jsonl")) with
    | Error error -> failwith error
    | Ok stories ->
        stories
        |> List.collect (fun (_, _, pages) -> (Evolve.ofPages pages).Characters.Values |> List.ofSeq)
        |> List.groupBy _.Name
        |> List.map (fun (name, found) -> name, found |> List.map (Illustrate.looks >> Checklist.attributes) |> List.distinct)
        |> Map.ofList

let source = Images.source run |> Result.defaultWith failwith
let judged = Images.readJudged source.Folder None |> Result.defaultWith failwith
let answers = Vision.majorities judged
let items = Images.readCalibration worktree |> Result.defaultWith failwith |> List.filter (fun item -> item.Run = source.RunId)

let stillAsked (item: Vision.CalibrationItem) =
    characters |> Map.tryFind item.Name |> Option.exists (List.exists (List.exists (fun attribute -> attribute.ToLowerInvariant() = item.Attribute.ToLowerInvariant())))

let scored = items |> List.filter (fun item -> item.Answer = "yes" || item.Answer = "no")
let lost = items |> List.filter (stillAsked >> not)
let lostScored = lost |> List.filter (fun item -> item.Answer = "yes" || item.Answer = "no")
printfn "items %d, yes/no %d; no longer asked: %d (yes/no %d)" items.Length scored.Length lost.Length lostScored.Length
for (key, group) in lost |> List.groupBy (fun item -> item.Name, item.Attribute, item.Image.Contains "portrait") do
    printfn "  lost x%d %A" group.Length key
let kept = items |> List.filter stillAsked
let pct (ratio: Stats.Ratio) = sprintf "%.0f%% (%d/%d)" (100.0 * ratio.Rate) ratio.Hits ratio.Of
for label, set in [ "all (saved run, as before)", items; "still asked under new checklist", kept ] do
    for threshold in [ 0.5; 0.05 ] do
        let row = Vision.thresholdRow threshold set answers
        printfn "%-34s t %.2f agreement %s  false no %s  false yes %s  control false yes %s  always-yes %s" label threshold (pct row.Agreement) (pct row.FalseNo) (pct row.FalseYes) (pct row.ControlFalseYes) (pct (Vision.alwaysYes set answers))

// Controls: another character's attributes asked on a portrait. Which saved controls change under the new checklist?
let controls =
    answers |> List.map fst |> List.filter (fun question -> question.Control && question.Kind = Vision.Shown)
printfn "\ncontrol Shown questions in the run: %d" controls.Length
let changed =
    controls
    |> List.filter (fun question ->
        match question.Name, question.Attribute with
        | Some name, Some attribute ->
            characters |> Map.tryFind name |> Option.forall (List.forall (List.exists (fun now -> now.ToLowerInvariant() = attribute.ToLowerInvariant()) >> not))
        | _ -> false)
for question in changed |> List.distinctBy (fun question -> question.Name, question.Attribute, question.Image) do
    let now = question.Name |> Option.bind (fun name -> Map.tryFind name characters) |> Option.map List.concat |> Option.defaultValue []
    printfn "  control on %s: %A %A -> now %A" question.Image question.Name question.Attribute (now |> List.filter (fun a -> a.ToLowerInvariant().Contains(question.Attribute.Value.ToLowerInvariant().Split(' ') |> Array.last)))
