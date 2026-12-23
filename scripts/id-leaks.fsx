// Pages and beats that show the reader an id (#311, docs/design/pronouns.md section 11): anything in square brackets, or an id of
// the story's world written as an id ("dark-cave"). Build first, then:
//   dotnet fsi scripts/id-leaks.fsx <run folder>...
#r "../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

type Line = { Scenario: string; Seed: uint64; Page: Page }

let idsOf (world: World) =
    [ yield! world.Characters.Keys |> Seq.map Id.character
      yield! world.Locations.Keys |> Seq.map Id.location
      yield! world.Items.Keys |> Seq.map Id.item
      yield! world.Quests.Keys |> Seq.map Id.quest ]
    |> List.filter _.Contains('-') // "wren" and "boat" are words too; in brackets they count anyway

let leaks (ids: string list) (text: string) =
    let bracketed = Regex.Matches(text, @"\[[^\]\r\n]*\]") |> Seq.map _.Value |> List.ofSeq
    let bare = ids |> List.filter (fun id -> Regex.IsMatch(text, $@"(?<![\w-]){Regex.Escape id}(?![\w-])"))
    bracketed @ bare |> List.distinct

for run in fsi.CommandLineArgs |> Array.skip 1 do
    let read =
        File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
        |> Array.filter (String.IsNullOrWhiteSpace >> not)
        |> Array.map Json.deserialize<Line>

    let unread = read |> Array.filter _.IsError |> Array.length

    let found =
        read
        |> Array.choose Result.toOption
        |> List.ofArray
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.collect (fun ((scenario, seed), lines) ->
            let ids = lines |> List.map _.Page |> Evolve.ofPages |> idsOf

            lines
            |> List.map (fun line ->
                $"{scenario} s{seed} p{line.Page.Number}", leaks ids line.Page.Narration, leaks ids line.Page.Beat))

    let pages = found |> List.filter (fun (_, page, _) -> not page.IsEmpty)
    let beats = found |> List.filter (fun (_, _, beat) -> not beat.IsEmpty)

    printfn "%s: %d pages; %d pages and %d beats show an id; %d lines not read" (Path.GetFileName run) found.Length pages.Length beats.Length unread

    for where, page, beat in found do
        if not (page.IsEmpty && beat.IsEmpty) then
            printfn "  %s page %A beat %A" where page beat
