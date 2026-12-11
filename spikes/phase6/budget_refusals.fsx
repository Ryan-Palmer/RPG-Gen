// #169, offline: the encounter budget's refusals in saved story runs, and how the repair answered them. For each
// turn page whose first Resolver answer had an op refused by the budget (#134), prints the refused op, the repair's
// creature ops, whether the final answer was refused again for the same stat block (a repeat), and whether the beat
// names a refused creature that was never created. Then replays the first answer through this build's Decide (the
// budget as the pipeline sets it: OneOver unless the chapter's allowance is used, at the default tier) and prints the
// refusal text this build would send, beside the stored one. The model's repair cannot be replayed offline: the runs
// keep the first ops and the final answer, not the repair request. Approximate like encounter_budget.fsx: the replay
// applies the ops to the world before the page, without the page's mechanics events, time or dice. Usage, after
// `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/phase6/budget_refusals.fsx [--text] <run folder> [<run folder> ...]
// The counts (refusals, repeats, uncreated figures named) are the #169 GPU check's measure; --text adds the replay.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let isBudget (rejection: Rejection) =
    rejection.Errors |> List.exists _.StartsWith("over the encounter budget")

/// The refused creature's name and stat block (or, for a turn to Hostile, its id).
let refusedOf (op: Op) =
    match op with
    | CreateCharacter spec -> spec.Name, defaultArg spec.StatBlock "commoner"
    | SetAttitude(who, _) -> Id.character who, "(turn)"
    | other -> string other, "?"

let creatureOps (ops: Op list) =
    ops
    |> List.choose (fun op ->
        match op with
        | CreateCharacter spec ->
            Some $"""Create {spec.Name} {defaultArg spec.StatBlock "commoner"} {spec.Attitude}"""
        | SetAttitude(who, attitude) -> Some $"SetAttitude {Id.character who} {attitude}"
        | _ -> None)

type Outcome =
    { Story: string
      Page: int
      Name: string
      Block: string
      Repeated: bool
      UncreatedNamed: bool }

let measure (showText: bool) (folder: string) =
    let stories =
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.toList
        |> List.map (fun line ->
            match Json.deserialize<Runner.SavedPage> line with
            | Ok saved -> saved
            | Error error -> failwith error)
        |> List.groupBy (fun saved -> $"{saved.Scenario} s{saved.Seed}")
        |> List.map (fun (story, saved) -> story, saved |> List.map _.Page |> List.sortBy _.Number)

    let perStory (story: string, pages: Page list) =
        let befores =
            pages
            |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
            |> List.take pages.Length

        List.zip pages befores
        |> List.filter (fun (page, _) -> page.Number > 0)
        |> List.collect (fun (page, before) ->
            let first = page.FirstRejected |> Option.defaultValue [] |> List.filter isBudget

            if first.IsEmpty then
                []
            else
                let after = Evolve.fold before (Evolve.pageEvents page)

                let created =
                    after.Characters.Values |> Seq.map _.Name.ToLowerInvariant() |> Set.ofSeq

                let finalBlocks =
                    page.Rejected |> List.filter isBudget |> List.map (_.Op >> refusedOf >> snd) |> Set.ofList

                printfn "  %s p%d" story page.Number

                let outcomes =
                    first
                    |> List.map (fun rejection ->
                        let name, block = refusedOf rejection.Op

                        let outcome =
                            { Story = story
                              Page = page.Number
                              Name = name
                              Block = block
                              Repeated = finalBlocks.Contains block
                              UncreatedNamed =
                                not (created.Contains(name.ToLowerInvariant()))
                                && page.Beat.Contains(name, StringComparison.OrdinalIgnoreCase) }

                        printfn
                            "    refused %s as %s; repeated %b; beat names it uncreated %b"
                            name
                            block
                            outcome.Repeated
                            outcome.UncreatedNamed

                        if showText then
                            printfn "      stored: %s" (String.Join(" | ", rejection.Errors |> List.tail))

                        outcome)

                printfn "    repair creature ops: %s" (String.Join("; ", creatureOps page.Requested))

                if showText then
                    // The budget as the pipeline sets it for this page (Pipeline.resolveWith), over the pages before it.
                    let earlier = pages |> List.filter (fun earlier -> earlier.Number < page.Number)

                    let budget =
                        if Encounter.allowanceUsed Encounter.defaultTier earlier then
                            Decide.Budget.Strict Encounter.defaultTier
                        else
                            Decide.Budget.OneOver Encounter.defaultTier

                    let context: Decide.Ctx =
                        { Rng = Rng.fixedRolls [ 10 ]
                          AttackedThisPage = Set.empty
                          MayStopFighting = Set.empty
                          Budget = budget }

                    let ops = page.FirstOps |> Option.defaultValue page.Requested
                    let _, _, replayed = Decide.applyOps context before ops

                    for rejection in replayed |> List.filter isBudget do
                        let stored = first |> List.tryFind (fun stored -> stored.Op = rejection.Op)

                        let sameFirst =
                            stored |> Option.exists (fun stored -> stored.Errors.Head = rejection.Errors.Head)

                        printfn "      new (first line as stored: %b):" sameFirst

                        for line in rejection.Errors |> List.tail do
                            printfn "        %s" line

                outcomes)

    printfn "%s" (Path.GetFileName(Path.TrimEndingDirectorySeparator folder))
    let outcomes = stories |> List.collect perStory

    printfn
        "  budget refusals on first answers %d; repeated in the final answer %d; beats naming a refused, uncreated creature %d"
        outcomes.Length
        (outcomes |> List.filter _.Repeated |> List.length)
        (outcomes |> List.filter _.UncreatedNamed |> List.length)

let args = fsi.CommandLineArgs |> Array.tail |> Array.toList
let showText = args |> List.contains "--text"

for folder in args |> List.filter ((<>) "--text") do
    measure showText folder
