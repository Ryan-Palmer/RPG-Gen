// #502 step 1, offline (no model): the moves on saved pages that the check would ask about. One page for each different line, from generated
// runs only, never a played story; none of the lines in missing-place-484/lines*.json, nor any line saved since 23 December (read while designing).
// dotnet fsi spikes/swapped-place-502/cases.fsx <runs folder> <out.json>
#load "../refs.fsx"
#load "gate.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open Gate

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let saved (line: string) =
    try
        let root = (JsonDocument.Parse line).RootElement
        match root.TryGetProperty "Page" with
        | true, page when page.ValueKind = JsonValueKind.Object ->
            let text (name: string) = match root.TryGetProperty name with | true, value -> string value | _ -> ""
            Json.deserialize<Page>(page.GetRawText()) |> Result.toOption |> Option.map (fun page -> $"""{text "Scenario"}/{text "Seed"}""", page)
        | _ -> None
    with _ -> None

let normal (line: string) = line.Trim().ToLowerInvariant()

let used =
    [ "lines.json"; "lines-2.json" ]
    |> List.collect (fun file ->
        (JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "../missing-place-484", file)))).RootElement.GetProperty("lines").EnumerateArray()
        |> Seq.map (fun row -> normal (row.GetProperty("line").GetString()))
        |> Seq.toList)

let casesOf run (story: string, pages: Page list) =
    try
        pages
        |> List.mapFold (fun world page -> (page, world), Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> fst
        |> List.choose (fun (page, world) ->
            if page.Number = 0 || page.Input = "" || page.Round.IsSome || world.Combat.IsSome || World.partyDead world then
                None
            else
                let after = Evolve.fold world (Evolve.pageEvents page)
                let here, there = world.Locations[world.PartyLocation], after.Locations[after.PartyLocation]
                if here.Id = there.Id || Gate.shares page.Input there.Name then None
                else
                    Some
                        { Id = ""
                          Run = run
                          Story = story
                          Page = page.Number
                          Input = page.Input
                          Here = here.Name
                          HereIs = here.Description
                          There = there.Name
                          ThereIs = there.Description
                          Known = world.Locations.ContainsKey there.Id
                          Narration = page.Narration })
    with _ -> []

let all =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.toList
        |> List.choose saved
        |> List.groupBy fst
        |> List.map (fun (story, pages) -> story, pages |> List.map snd |> List.sortBy _.Number)
        |> List.filter (fun (_, pages) -> (pages |> List.distinctBy _.Number).Length = pages.Length && pages.Head.Number = 0)
        |> List.collect (casesOf (Path.GetFileName folder))
        |> List.toArray)
    |> Array.toList

let hash (case: Gate.Case) =
    Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes $"502 {case.Run} {case.Story} {case.Page}")).ToLowerInvariant()

let late = all |> List.filter (fun case -> String.CompareOrdinal(case.Run.Substring(0, 8), "20261223") >= 0) |> List.map (_.Input >> normal)
let barred = Set.ofList (used @ late)

let chosen =
    all
    |> List.filter (fun case -> not (barred.Contains(normal case.Input)))
    |> List.sortBy hash
    |> List.distinctBy (_.Input >> normal)
    |> List.truncate 150
    |> List.map (fun case -> { case with Id = (hash case).Substring(0, 6) })

File.WriteAllText(out, Json.serialize chosen)
printfn "moves the check would ask about %d, different lines %d, barred lines %d, chosen %d (known place %d)" all.Length (all |> List.distinctBy (_.Input >> normal)).Length barred.Count chosen.Length (chosen |> List.filter _.Known).Length
