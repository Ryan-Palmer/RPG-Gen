/// New looks of living people who are not with the party when the page ends, and whom the players have met. No model.
#load "../told-dead-563/count-read.fsx"
open System.IO
open RPGGen.Core
open ``Count-read``
let arguments = fsi.CommandLineArgs |> List.ofArray |> List.tail
let files = [| for folder in arguments.Tail do yield! Directory.GetFiles(folder, "pages.jsonl", SearchOption.AllDirectories) |]
let rowsOf file =
    try
        [ for _, pages in read file do
              let folded = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
              for page, before in List.zip pages (List.truncate pages.Length folded) do
                  if page.Number > 0 then
                      let after = Evolve.fold before page.Events
                      let made = page.Events |> List.choose (function CharacterCreated who -> Some who.Name | _ -> None)
                      for event in page.Events do
                          match event with
                          | DescriptionUpdated(EntityRef.Character id, text) when not (List.contains id after.Party) ->
                              match after.Characters.TryFind id, before.Characters.TryFind id with
                              | Some who, Some was ->
                                  let place = if who.Life = Dead then (if was.Life = Dead then "DEAD BEFORE" else "died here") elif who.Location = after.PartyLocation then "here" else "elsewhere"
                                  yield [ place; string who.Kind; who.Name; was.Description; text; (String.concat ", " made); page.Beat ]
                              | _ -> ()
                          | _ -> () ]
    with error -> []
let all = files |> Array.Parallel.map rowsOf
let rows = all |> Seq.collect id |> Seq.distinctBy (fun row -> row[2], row[4]) |> Seq.toList
printfn "%A" (rows |> List.countBy (fun row -> row[0]))
File.WriteAllLines(arguments.Head, rows |> List.map (List.map (fun text -> text.Replace("\n", " ").Replace("\t", " ")) >> String.concat "\t"))
