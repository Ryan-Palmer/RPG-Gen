// docs/design/log-behind-2.md: why today's walk rules leave a line that names its place, and the marks that an answer put on another place. No model.
//   dotnet fsi spikes/log-behind/why.fsx <folder in .run>      after signs.fsx
#load "drawn.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open Drawn

let folder = fsi.CommandLineArgs |> Array.last
let rows = File.ReadAllLines(Path.Combine(folder, "behind.tsv")) |> Array.map (fun line -> let cells = line.Split '\t' in (cells[0], int cells[1]), cells) |> Map.ofArray
let flat (text: string) = text.ReplaceLineEndings " "

for index, (_, pages) in List.indexed whole do
    let story = $"S{index + 1:D2}"
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    for number, page in List.indexed pages |> List.skip 1 do
        let before, after, earlier = worlds[number], worlds[number + 1], List.truncate number pages
        let cells = rows[story, number]
        let truth = if cells[2] = "agree" then "agree" elif cells[2] = "BEHIND" then cells[4] else cells[2]

        for event in page.Events do
            match event with
            | TagSet(Location spot, tag) when spot <> after.PartyLocation ->
                let name = World.placeName after spot
                let inWords = page.Input.Contains(StoryArc.bareName name, StringComparison.OrdinalIgnoreCase)
                printfn $"MARK\t{truth = name}\t{story} {number}\t{name} [{tag}]\ttruth {truth}\twords name it {inWords}\t{flat page.Input}"
            | _ -> ()

        if List.contains (story, number) [ "S18", 4; "S18", 20; "S18", 31; "S18", 39; "S20", 15; "S10", 8; "S14", 20; "S16", 44; "S18", 29 ] then
            let place = before.Locations.Values |> Seq.find (fun place -> place.Name = cells[4])
            let people = World.present before |> List.filter (fun person -> not (List.contains person.Id before.Party)) |> List.map (fun person -> $"{person.Name} {person.Life}")
            let things = before.Items.Values |> Seq.filter (fun item -> item.Holder = InLocation before.PartyLocation) |> Seq.map _.Name |> String.concat ", "
            let path = Road.walkTo earlier before place.Id |> Option.map (List.map (World.placeName before))
            printfn $"WHY\t{story} {number}\t{cells[4]}\tnear {Road.isNear earlier before place.Id}\tpath {path}\tpeople {people}\tthings {things}\tbarred {Road.barred false earlier before}\tcaptors {(Road.captors earlier).Length}\trejected {page.Rejected.Length}\t{flat page.Input}\n   BEAT {flat page.Beat}"
