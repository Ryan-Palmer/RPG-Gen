// #333: how often the cast question would be asked on the pages of the saved story runs. No model.
//   dotnet fsi spikes/casts-333/asked.fsx <folder of runs>
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
let pagesOf (file: string) =
    File.ReadLines file |> Seq.choose (fun line ->
        try
            use doc = JsonDocument.Parse line
            let root = doc.RootElement
            let page = match root.TryGetProperty "Page" with | true, page -> page | _ -> root
            let text (name: string) = match root.TryGetProperty name with | true, value -> value.ToString() | _ -> ""
            match Json.deserialize<Page> (page.GetRawText()) with
            | Ok page -> Some((text "Scenario", text "Seed"), page)
            | Error _ -> None
        with _ -> None)
    |> Seq.toList |> List.groupBy fst |> List.map (snd >> List.map snd)
let asks (pages: Page list) =
    pages |> List.mapi (fun index page -> index, page) |> List.filter (fun (index, page) -> index > 0 && page.Input <> "")
    |> List.choose (fun (index, page) ->
        let world = Evolve.ofPages (List.truncate index pages)
        if world.Combat.IsSome then None
        else
            let actions = page.Interpreted |> Option.map _.Answer |> Option.defaultValue page.Actions
            let cast = actions |> List.choose (fun action -> match action.Kind with Cast(spell, _) -> Some(action.Actor, Id.spell spell) | _ -> None) |> Set.ofList
            let asked = actions |> List.collect (fun action -> Spellcasting.missedCasts world page.Input cast action |> List.map (fun spell -> spell.Key, action.Intent))
            let casters = world.Party |> List.exists (fun id -> world.Characters[id].Spells |> Option.exists (Set.isEmpty >> not))
            Some(casters, page.Input, asked))
let root = fsi.CommandLineArgs[1]
let results =
    Directory.GetFiles(root, "pages.jsonl", SearchOption.AllDirectories) |> Seq.toList
    |> List.collect (fun file -> try pagesOf file |> List.collect asks with error -> (eprintfn "%s: %s" file error.Message; []))
let withCaster = results |> List.filter (fun (casters, _, _) -> casters)
let asked = withCaster |> List.filter (fun (_, _, asked) -> not asked.IsEmpty)
printfn "exploration pages %d, with a caster in the party %d, asked on %d, questions %d" results.Length withCaster.Length asked.Length (asked |> List.sumBy (fun (_, _, spells) -> spells.Length))
for spell, count in asked |> List.collect (fun (_, _, spells) -> spells |> List.map fst) |> List.countBy id |> List.sortByDescending snd do printfn "  %s %d" spell count
for (input, spells), count in asked |> List.map (fun (_, input, spells) -> input, spells |> List.map fst) |> List.countBy id |> List.sortByDescending snd |> List.truncate 40 do printfn "%d %A %s" count spells input
