/// #329: which saved sales the list-price cap (`Sales.capped`) would bring down. Prints each once, to be read.
/// dotnet fsi spikes/gold-only-329/capped.fsx <runs folder>   (build tests/RPGGen.Engine.Tests first)
#r "../../tests/RPGGen.Engine.Tests/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../tests/RPGGen.Engine.Tests/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../tests/RPGGen.Engine.Tests/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../tests/RPGGen.Engine.Tests/bin/Debug/net11.0/RPGGen.Engine.dll"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let runs = fsi.CommandLineArgs[1]

let field (name: string) (element: JsonElement) =
    match element.TryGetProperty name with
    | true, value -> Some value
    | _ -> None

let stories (file: string) =
    File.ReadLines file
    |> Seq.choose (fun line ->
        try
            use document = JsonDocument.Parse line
            let root = document.RootElement
            let page = field "Page" root |> Option.defaultValue root
            let named = [ "Key"; "Scenario"; "Seed"; "Arm" ] |> List.choose (fun name -> field name root |> Option.map string)
            Some(String.Join("/", Path.GetRelativePath(runs, file) :: named), Json.deserialize<Page> (page.GetRawText()))
        with _ ->
            None)
    |> Seq.toList
    |> List.groupBy fst
    |> List.map (fun (story, pages) -> story, pages |> List.choose (snd >> Result.toOption))

let sales (story: string, pages: Page list) =
    if pages.IsEmpty || pages.Head.Number <> 0 then
        []
    else
        let worlds = pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty

        [ for world, page in List.zip (List.take pages.Length worlds) pages do
              if page.Number > 0 then
                  let handed = page.Requested |> List.choose (Sales.handedOver world page.Input)
                  let gains = page.Requested |> List.exists (function ChangeGold(who, gold) -> gold > 0 && List.contains who world.Party | _ -> false)
                  if not handed.IsEmpty && gains then
                      yield story, page, handed, Sales.capped world page.Input page.Requested ]

let read =
    Directory.GetFiles(runs, "pages.jsonl", SearchOption.AllDirectories)
    |> Array.Parallel.collect (stories >> List.toArray)

printfn "%d stories, %d pages read" read.Length (read |> Array.sumBy (snd >> List.length))
/// How many pages pass each test on the way to a sale, so that an empty list can be told from a broken filter.
let funnel (story: string, pages: Page list) =
    if pages.IsEmpty || pages.Head.Number <> 0 then
        [ "story without its opening" ]
    else
        let worlds = pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty

        [ for world, page in List.zip (List.take pages.Length worlds) pages do
              let moved = page.Requested |> List.filter _.IsTransferItem
              let gains = page.Requested |> List.exists (function ChangeGold(who, gold) -> gold > 0 && List.contains who world.Party | _ -> false)
              let from (op: Op) =
                  match op with
                  | TransferItem(id, _) -> Denials.holderOf world Set.empty (Id.item id) |> Option.exists (fun who -> List.contains who world.Party)
                  | _ -> false
              let out = moved |> List.filter (fun op -> from op && (match op with TransferItem(_, Destination target) -> Denials.holderOf world Set.empty target |> Option.exists (fun who -> not (List.contains who world.Party)) | _ -> false))
              if not moved.IsEmpty then "1 a thing changes hands"
              if not out.IsEmpty then "2 from the party to somebody outside it"
              if out |> List.exists (Sales.handedOver world page.Input >> Option.isSome) then "3 and the words name it"
              if not out.IsEmpty && gains then "4 (2) and the party gains coin"
              if gains then "0 the party gains coin" ]

read |> Array.Parallel.collect (funnel >> List.toArray) |> Array.countBy id |> Array.sort |> Array.iter (fun (step, count) -> printfn "%6d %s" count step)

let found = read |> Array.Parallel.collect (sales >> List.toArray)

printfn "%d pages hand over a named thing and gain coin; %d brought down" found.Length (found |> Array.filter (fun (_, _, _, cut) -> cut.IsSome) |> Array.length)

for (input, coin, told), group in
    found
    |> Array.groupBy (fun (_, page, _, cut) ->
        page.Input, page.Requested |> List.filter _.IsChangeGold |> List.map (sprintf "%A"), cut |> Option.map _.Told) do
    let story, page, handed, _ = group[0]
    let things = handed |> List.map (fun sale -> $"{sale.Item.Name} x{sale.Item.Quantity}") |> String.concat ", "
    printfn "%dx %s p%d\n   %s\n   %s | %s\n   %s" group.Length story page.Number input things (String.concat "; " coin) (told |> Option.defaultValue "left as written")
