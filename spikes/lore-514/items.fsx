/// #516: every sentence that arms B and C may ask about, for the readers' labels and the question. No model.
///   dotnet fsi items.fsx <store folder> <regions folder> <lines.tsv: line, title> <now> <items.jsonl>
#load "cards.fsx"

open System.IO
open System.Text.Json
open Cards

match fsi.CommandLineArgs |> List.ofArray |> List.tail with
| [ folder; regions; file; now; out ] ->
    let all = store folder |> index
    let people = peopleOf regions
    let somebody = somebodies all
    let items =
        [ for row in File.ReadAllLines file do
              let cells = row.Split '\t'

              match all.Entries.TryFind cells[1] with
              | Some entry ->
                  for arm, said in [ "B", allItems (int now) entry; "C", openItems (int now) people somebody entry ] do
                      for item in withBefore said do
                          fun number -> JsonSerializer.Serialize {| Number = number; Title = entry.Title; Kind = entry.Kind; Arm = arm; Said = item.Said; Before = item.Before |}
              | None -> () ]

    File.WriteAllLines(out, items |> List.mapi (fun index item -> item (index + 1)))
    printfn "%d items" items.Length
| _ -> printfn "<store folder> <regions folder> <lines.tsv> <now> <items.jsonl>"
