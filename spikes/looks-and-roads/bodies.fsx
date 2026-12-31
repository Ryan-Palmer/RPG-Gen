/// New characters who are the body of somebody dead in the same place, by name or by what they carry. No model.
/// `dotnet fsi spikes/looks-and-roads/bodies.fsx <out.tsv> <folder>...`
#load "../told-dead-563/count-read.fsx"
open System.IO
open RPGGen.Core
open ``Count-read``

let arguments = fsi.CommandLineArgs |> List.ofArray |> List.tail

let files =
    [| for folder in arguments.Tail do
           yield! Directory.GetFiles(folder, "pages.jsonl", SearchOption.AllDirectories) |]

let private wordsOf (name: string) = name.Split ' ' |> Set.ofArray

/// The page's events one by one, each with the world before it.
let rowsOf file =
    try
        [ for _, pages in read file do
              let folded = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

              for page, before in List.zip pages (List.truncate pages.Length folded) do
                  if page.Number > 0 then
                      let worlds = page.Events |> List.scan (fun world event -> Evolve.fold world [ event ]) before

                      for event, world in List.zip page.Events (List.truncate page.Events.Length worlds) do
                          match event with
                          | CharacterCreated who ->
                              let key = Names.bodyKey who.Name
                              let tellsBody = key <> Names.nameKey who.Name
                              let after = Evolve.fold before page.Events
                              let carried = World.itemsHeldBy who.Id after |> List.map (fun item -> Names.thingKey item.Name) |> Set.ofList

                              for dead in world.Characters.Values do
                                  if dead.Life = Dead && dead.Location = who.Location then
                                      let same = key = Names.bodyKey dead.Name
                                      let part = tellsBody && Set.isSubset (wordsOf key) (wordsOf (Names.bodyKey dead.Name))
                                      let things = World.itemsHeldBy dead.Id world |> List.map (fun item -> Names.thingKey item.Name) |> Set.ofList
                                      let shared = Set.intersect carried things

                                      if part || (tellsBody && not shared.IsEmpty) || (tellsBody && same) then
                                          yield
                                              [ (if page.Rolls.IsEmpty then "no rolls" else "rolls")
                                                (if same then "same" elif part then "part" else "things")
                                                who.Name
                                                dead.Name
                                                string who.Life
                                                who.StatBlock |> Option.defaultValue "-"
                                                who.Visual
                                                page.Beat ]
                          | _ -> () ]
    with error ->
        eprintfn "%s: %s" file error.Message
        []

let rows = files |> Array.Parallel.collect (rowsOf >> Array.ofList) |> Array.distinctBy (fun row -> row[2], row[3], row[6]) |> List.ofArray
printfn "%A" (rows |> List.countBy (fun row -> row[1]))
File.WriteAllLines(arguments.Head, rows |> List.map (List.map (fun text -> text.Replace("\n", " ").Replace("\t", " ")) >> String.concat "\t"))
