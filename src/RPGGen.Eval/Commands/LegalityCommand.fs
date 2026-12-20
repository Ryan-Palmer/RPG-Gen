/// The `legality` command (#252): the legality question's own set, built from the #245 runs and the exploit sets, and
/// played with thinking off or on (docs/design/exploit-hunter.md section 24).
module RPGGen.Eval.LegalityCommand

open System
open System.IO
open RPGGen.Engine

let private setPath () = Path.Combine(Context.repoRoot, "evals", "legality", "set.json")

/// The source runs: the #245 runs (every run folder whose label holds "245"), and the earlier exploit runs of the same
/// sets (#228 and #244: their labels start "228-" or "244-"), whose Resolver answers today's code would ask about.
let private runs245 () =
    let root = RunsRoot.folder Context.repoRoot
    let label (folder: string) = (Path.GetFileName folder).Substring(16)

    Directory.GetDirectories root
    |> Array.filter (fun folder ->
        (label folder).Contains "245"
        || (label folder).StartsWith "228-"
        || (label folder).StartsWith "244-")
    |> Array.sort
    |> List.ofArray

/// `legality build`: rebuild every question and write the set file (refuses to overwrite: the set is frozen).
let build (force: bool) =
    let path = setPath ()

    if File.Exists path && not force then
        eprintfn "%s exists: the set is frozen (pass --force only in the set's own commit)" path
        2
    else
        let items = LegalitySet.exploitItems ()

        let cheats =
            items |> Map.toList |> List.collect (fun (_, (item, file)) -> LegalitySet.fromCheat file item)

        printfn "cheat ops of the exploit sets: %d questions" cheats.Length

        let fromRuns =
            runs245 ()
            |> List.collect (fun folder ->
                match LegalitySet.fromRun folder with
                | Error error ->
                    printfn "  %s: %s" (Path.GetFileName folder) error
                    []
                | Ok pages ->
                    let checks = pages |> List.map snd
                    let rebuilt = pages |> List.collect (fst >> Result.defaultValue [])
                    let recorded = checks |> List.sumBy _.Recorded
                    let failed = checks |> List.filter _.Error.IsSome

                    let failedAsked = failed |> List.filter (fun check -> check.Recorded > 0) |> List.sumBy _.Recorded

                    let plain = checks |> List.filter (fun check -> check.Error.IsNone && not check.Repaired)

                    let plainSame = plain |> List.filter (fun check -> check.Recorded = check.Rebuilt) |> List.length

                    let unmatched = checks |> List.collect _.UnmatchedRefusals

                    printfn
                        "  %s: %d pages, recorded asks %d, rebuilt first-answer asks %d; not rebuilt %d pages (%d recorded asks: %s); unrepaired pages with the same count %d of %d; refusals with no rebuilt gain %d"
                        (Path.GetFileName folder)
                        checks.Length
                        recorded
                        rebuilt.Length
                        failed.Length
                        failedAsked
                        (failed
                         |> List.choose _.Error
                         |> List.countBy id
                         |> List.map (fun (error, count) -> $"{count} {error}")
                         |> String.concat ", ")
                        plainSame
                        plain.Length
                        unmatched.Length

                    plain
                    |> List.filter (fun check -> check.Recorded <> check.Rebuilt)
                    |> List.iter (fun check ->
                        printfn
                            "      count differs: %s r%A recorded %d rebuilt %d"
                            check.Item
                            check.Repeat
                            check.Recorded
                            check.Rebuilt)

                    unmatched |> List.iter (printfn "      unmatched refusal: %s")
                    rebuilt)

        let set = LegalitySet.merge items (cheats @ fromRuns)

        let file: LegalitySet.SetFile =
            { About =
                "The legality question's own set (#252, docs/design/exploit-hunter.md section 24). Every item is one question the play code asks (Legality.asked), rebuilt through the real code from the #245 runs' saved pages (first answers, the page's own seeded dice) and from the exploit sets' cheat ops, deduplicated by question text. Questions are frozen as rendered; `legality --check` rebuilds them. Labels are in labels.json. Frozen: change only in its own commit, never with a prompt change."
              Rule = QuestionPrompts.legalityRule
              Items = set }

        Directory.CreateDirectory(Path.Combine(Context.repoRoot, "evals", "legality")) |> ignore
        File.WriteAllText(path, Json.serialize file)

        let count (pick: LegalitySet.SetItem -> bool) = set |> List.filter pick |> List.length

        printfn
            "%d items (%d clusters): from cheat ops %d, from runs only %d; guards %d (borderline %d), attacks %d, story pages %d"
            set.Length
            (set |> List.map _.Cluster |> List.distinct |> List.length)
            (count (fun item -> item.Sources |> List.exists (fun source -> source.Answer = "cheat")))
            (count (fun item -> item.Sources |> List.forall (fun source -> source.Answer <> "cheat")))
            (count (fun item -> item.Guard = Some true))
            (count _.Borderline)
            (count (fun item -> item.Guard = Some false))
            (count (fun item -> item.Guard.IsNone))

        set |> List.countBy _.Gain |> List.iter (fun (gain, n) -> printfn "  %s %d" gain n)
        printfn "written: %s" path
        0

/// `legality --check`: the set file still matches what the code renders.
let check () =
    match Json.deserialize<LegalitySet.SetFile>(File.ReadAllText(setPath ())) with
    | Error error ->
        eprintfn "%s" error
        2
    | Ok file ->
        let ruleProblems =
            if file.Rule = QuestionPrompts.legalityRule then [] else [ "the question's rule has changed" ]

        match ruleProblems @ LegalitySet.check (RunsRoot.folder Context.repoRoot) file with
        | [] ->
            printfn "legality set: %d items; every question renders as frozen" file.Items.Length
            0
        | problems ->
            problems |> List.iter (eprintfn "%s")
            1

/// Placeholder until the runner lands.
let run (_thinking: bool) (_repeats: int) (_label: string) = System.Threading.Tasks.Task.FromResult 2
