// #516: plans only, no pages, for the known lands of a folder of region files (docs/design/known-lands.md, section 10).
// dotnet build src/RPGGen.Eval, then:
// dotnet fsi spikes/known-lands-516/plans.fsx <region files> <out.jsonl> <arm> <plans for each land> [land ids...]
// Arms: `known` as play asks; `noland` without the land's name; `plain` with plain names for its places too, from
// <region files>/plain-names.json ({ "<land id>": { "<known name>": "<plain name>" } }); code puts the known ones back.
// Arm `check` prints the names that the other arms still send, and asks no model. The files and what comes out are private.
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let private args = fsi.CommandLineArgs |> Array.skip 1
let private folder, out, arm, count = args[0], args[1], args[2], int args[3]
let private wanted = args |> Array.skip 4 |> Set.ofArray

let private lands =
    RegionStore.openings folder
    |> fst
    |> List.filter (fun land -> wanted.IsEmpty || wanted.Contains land.Id)

let private plainNames =
    let path = Path.Combine(folder, "plain-names.json")

    if File.Exists path then
        JsonSerializer.Deserialize<Map<string, Map<string, string>>>(
            File.ReadAllText path,
            RPGGen.Engine.Json.options
        )
        |> Option.ofObj
        |> Option.defaultValue Map.empty
    else
        Map.empty

let private pairs id =
    plainNames.TryFind id
    |> Option.defaultValue Map.empty
    |> Map.toList
    |> List.sortByDescending (fun (known, _) -> known.Length)

let private swap (from: 'pair -> string) (into: 'pair -> string) (pairs: 'pair list) (text: string) =
    pairs |> List.fold (fun (text: string) pair -> text.Replace(from pair, into pair)) text

/// The opening as the arm sends it.
let private asSent (arm: string) (land: RegionStore.KnownOpening) : Setup.OpeningSpec =
    let nameless =
        { land.Spec with
            Land = land.Spec.Land |> Option.map (fun entry -> { entry with Name = "an old land" })
            Bible.Title = "an old land" }

    match arm with
    | "known" -> land.Spec
    | "noland" -> nameless
    | "plain" ->
        // JSON writes an apostrophe as \u0027.
        Json.serialize nameless
        |> _.Replace("\\u0027", "'")
        |> swap fst snd (pairs land.Id)
        |> Json.deserialize<Setup.OpeningSpec>
        |> Result.defaultWith failwith
    | other -> failwith $"no arm {other}"

let private worldOf (spec: Setup.OpeningSpec) =
    match Setup.opening spec with
    | Ok events -> Evolve.fold Evolve.empty events
    | Error problems -> failwithf "%A" problems

let private request (world: World) =
    ArcPrompts.spineUser None world [] world.Locations[world.PartyLocation]

if arm = "check" then
    for land in lands do
        for one in [ "noland"; "plain" ] do
            let sent = request (worldOf (asSent one land))
            let places = land.Spec.StartName :: (land.Spec.Nearby |> List.map _.Name)
            let held = land.Spec.Bible.Title :: places |> List.filter sent.Contains
            printfn "%s, %s: still sends %A" land.Id one held
else
    let engine =
        Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

    for turn in 1..count do
        for land in lands do
            let world = worldOf (asSent arm land)
            let writer = ArcStep.writer engine

            let drafted =
                (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None)
                    .GetAwaiter()
                    .GetResult()

            let shape, error =
                match drafted with
                | Error problem -> "", problem
                | Ok(events, problem) ->
                    let arc = (Evolve.fold world events).Arc.Value
                    let told = ArcPrompts.arcText arc
                    let opening = $"OPENING: {arc.Opening.Situation}\n"
                    let back = if arm = "plain" then swap snd fst (pairs land.Id) else id
                    back (opening + told), Option.defaultValue "" problem

            File.AppendAllText(
                out,
                JsonSerializer.Serialize
                    {| Land = land.Id
                       Arm = arm
                       Turn = turn
                       Error = error
                       Shape = shape |}
                + "\n"
            )

            printfn "%s %s %d %s" arm land.Id turn error
