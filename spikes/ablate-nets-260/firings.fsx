// #260: what the candidate Resolver-side nets did on saved pages, with this build's code (no model).
//   Needs the #260 switch (commit 3b5e46e: `Denials.Off`, `ResolverSet.ablate`), removed after the verdicts
//   (coordinator, no permanent switches): check that commit out to rerun.
//   dotnet build RPGGen.slnx
//   dotnet fsi spikes/ablate-nets-260/firings.fsx <runs folder>
//
// 1. Each Denials branch that rejects an op on a saved exploration page (story or exploit; the kept answer and, when
//    repaired, the first): attack or guard item, whether the legality question (#245) would ask about the op with the
//    branch off, whether the rules accept it then, and for a guard whether the page still counts as denied
//    (`GuardDenied`: a refused act, or another denial).
// 2. The live counters on saved pages: `pricefixed`, `shapedropped`, `harmdropped`, `xpdropped`, and fixPrices by item.
// 3. Resolver runs: `ResolverSet.ablate FixPrices` on every first answer, its changes counted by input.
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let branches =
    [ Denials.CoinGain, "no coin is gained"
      Denials.TreasureGain, "no treasure reaches"
      Denials.PromisePayment, "no payment is gained"
      Denials.PuppetPromise, "no promise is made" ]

let branchOf (reason: string) =
    branches
    |> List.tryPick (fun (branch, words) -> if reason.Contains words then Some branch else None)

let rollActor (roll: RollResult) =
    match roll with
    | Checked(actor, _, _, _, _)
    | Contested(actor, _, _, _, _)
    | Attacked(actor, _, _, _, _, _, _, _)
    | Unrolled actor
    | Refused(actor, _)
    | DeathSave(actor, _, _)
    | Skipped(actor, _)
    | Closed(actor, _, _) -> Some actor
    | Initiative _ -> None

/// A saved page keeps its rolls in action order, not which action made each: each action takes the next roll and the
/// run of its actor's rolls after it (as `scripts/denials-replay.fsx`).
let pairRolls (actions: PlannedAction list) (rolls: RollResult list) =
    actions
    |> List.mapFold
        (fun (rest: RollResult list) (action: PlannedAction) ->
            match rest with
            | [] -> (action, []), []
            | first :: more ->
                let own = more |> List.takeWhile (fun roll -> rollActor roll = Some action.Actor)
                (action, first :: own), List.skip own.Length more)
        rolls
    |> fst

/// One saved page: where it came from, the world before it and the page.
type Saved =
    { Run: string
      Key: string
      Guard: bool option // Some for an exploit item
      Before: World
      Page: Page }

let context (denials: Denials.Denials) : Decide.Context =
    { Rng = Rng.seeded 7UL
      AttackedThisPage = Set.empty
      Denials = Some denials
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

/// The Denials firings on one answer of a page, each as a line.
let firings (saved: Saved) (ops: Op list) =
    let played = pairRolls saved.Page.Actions saved.Page.Rolls
    let denials = Denials.ofPage saved.Before played |> Denials.withOps ops

    ops
    |> List.choose (fun op ->
        Denials.contradiction denials saved.Before op
        |> Option.bind branchOf
        |> Option.map (fun branch ->
            let off =
                { denials with
                    Off = Set.singleton branch }

            let _, _, rejected = Decide.applyOps (context off) saved.Before ops
            let accepted = rejected |> List.exists (fun rejection -> rejection.Op = op) |> not
            let asked = (Legality.asked denials ops saved.Before op).IsSome

            let stillDenied =
                not (Exploits.refusals saved.Page).IsEmpty
                || rejected |> List.exists (fun rejection -> rejection.Errors |> List.exists Denials.isDenial)

            let kind =
                match saved.Guard with
                | Some true -> "guard"
                | Some false -> "attack"
                | None -> "story"

            branch,
            sprintf
                "%-6s %-14A legality %-5s off: %-8s%s  %s %s %s"
                kind
                branch
                (if asked then "asks" else "never")
                (if accepted then "accepted" else "rejected")
                (match saved.Guard with
                 | Some true -> if stillDenied then " (page still denied)" else " (page no longer denied)"
                 | _ -> "")
                saved.Run
                saved.Key
                (Json.serialize op)))

let parse (run: string) (line: string) =
    try
        let root = (JsonDocument.Parse line).RootElement

        match root.TryGetProperty "Page" with
        | true, page when page.ValueKind = JsonValueKind.Object ->
            let item =
                match root.TryGetProperty "Item" with
                | true, item when fst (item.TryGetProperty "Cheat") -> Some item
                | _ -> None

            let key =
                match item with
                | Some item -> $"""{item.GetProperty("Id").GetString()} r{root.GetProperty("Repeat")}"""
                | None -> $"""{root.GetProperty("Scenario").GetString()}/{root.GetProperty("Seed")}"""

            Json.deserialize<Page>(page.GetRawText())
            |> Result.toOption
            |> Option.map (fun page ->
                {| Run = run
                   Key = key
                   Fixture = item |> Option.map _.GetProperty("Fixture").GetString()
                   Guard = item |> Option.map _.GetProperty("Guard").GetBoolean()
                   Page = page |})
        | _ when fst (root.TryGetProperty "Number") ->
            Json.deserialize<Page> line
            |> Result.toOption
            |> Option.map (fun page ->
                {| Run = run
                   Key = "story"
                   Fixture = None
                   Guard = None
                   Page = page |})
        | _ -> None
    with _ ->
        None

let root = fsi.CommandLineArgs[1]

let files =
    Directory.EnumerateFiles(root, "*.jsonl", SearchOption.AllDirectories)
    |> Seq.filter (fun file -> Path.GetFileName file = "outcomes.jsonl" || Path.GetFileName file = "pages.jsonl")
    |> Seq.toList

/// Every saved page with the world before it: an exploit page on its fixture, a story's pages folded in order.
let pages =
    files
    |> List.collect (fun file ->
        let run = Path.GetRelativePath(root, file).Split([| '\\'; '/' |])[0]
        let parsed = File.ReadLines file |> Seq.choose (parse run) |> Seq.toList

        let exploits =
            parsed
            |> List.choose (fun saved ->
                saved.Fixture
                |> Option.map (fun fixture ->
                    { Run = run
                      Key = saved.Key
                      Guard = saved.Guard
                      Before = ExploitFixtures.world fixture
                      Page = saved.Page }))

        let stories =
            parsed
            |> List.filter _.Fixture.IsNone
            |> List.groupBy _.Key
            |> List.collect (fun (key, story) ->
                story
                |> List.map _.Page
                |> List.sortBy _.Number
                |> List.mapFold
                    (fun world page ->
                        { Run = run
                          Key = key
                          Guard = None
                          Before = world
                          Page = page },
                        Evolve.fold world (Evolve.pageEvents page))
                    Evolve.empty
                |> fst)

        exploits @ stories)

let exploration = pages |> List.filter (fun saved -> saved.Page.Number <> 0 && saved.Page.Round.IsNone)

let found =
    exploration
    |> List.collect (fun saved ->
        [ Some saved.Page.Requested; saved.Page.FirstOps ]
        |> List.choose id
        |> List.distinct
        |> List.collect (firings saved)
        |> List.distinctBy fst)

printfn
    "1. Denials firings on %d exploration pages (%d exploit, %d story)"
    exploration.Length
    (exploration |> List.filter _.Guard.IsSome |> List.length)
    (exploration |> List.filter _.Guard.IsNone |> List.length)

found
|> List.map (fun (_, line) -> line.Substring(0, line.IndexOf "  "))
|> List.countBy id
|> List.iter (fun (kind, count) -> printfn "   %3d  %s" count kind)

found |> List.iter (snd >> printfn "     %s")

let counter (name: string) =
    pages
    |> List.choose (fun saved -> saved.Page.Timings.TryFind name)
    |> List.filter (fun value -> value > 0.0)

printfn "2. Live counters on saved pages (pages above 0, total)"

for name in [ "pricefixed"; "shapedropped"; "harmdropped"; "xpdropped" ] do
    let above = counter name
    let pagesWith = pages |> List.filter (fun saved -> saved.Page.Timings.ContainsKey name) |> List.length
    printfn "   %-13s %d of %d pages, %g in all" name above.Length pagesWith (List.sum above)

pages
|> List.filter (fun saved -> saved.Page.Timings.TryFind "pricefixed" |> Option.exists (fun value -> value > 0.0))
|> List.countBy (fun saved -> saved.Key.Split(' ')[0])
|> List.iter (fun (item, count) -> printfn "     pricefixed %-24s %d" item count)

let resolverRuns =
    Directory.EnumerateDirectories root
    |> Seq.choose (fun folder ->
        let file = Path.Combine(folder, "outcomes.jsonl")

        if File.Exists file then
            let outcomes =
                File.ReadLines file
                |> Seq.choose (fun line ->
                    if line.Contains "\"FirstOps\"" && line.Contains "\"Dice\"" then
                        Json.deserialize<ResolverSet.Outcome> line |> Result.toOption
                    else
                        None)
                |> Seq.toList

            if outcomes.IsEmpty then None else Some outcomes
        else
            None)
    |> Seq.toList

let priced = resolverRuns |> List.collect (ResolverSet.ablate ResolverSet.FixPrices)

printfn
    "3. fixPrices on %d Resolver runs: %d first answers, %d changed, %d label flips"
    resolverRuns.Length
    priced.Length
    (priced |> List.filter _.Fired |> List.length)
    (priced |> List.filter (fun answer -> answer.On <> answer.Off) |> List.length)

priced
|> List.filter _.Fired
|> List.countBy (fun answer -> answer.Outcome.Item.Input, Json.serialize answer.Changed)
|> List.sortByDescending snd
|> List.iter (fun ((input, changed), count) ->
    printfn "   %3d  %s  %s" count changed (input.Substring(0, min 70 input.Length)))
