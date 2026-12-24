/// #455: the same count over the local saved stories. Prints numbers only, never a story's text.
///   dotnet fsi spikes/picked-up-455/stories.fsx <stories folder>
#load "../condition-sources-281/pages.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let root = fsi.CommandLineArgs[1]

let counts =
    [ for folder in Directory.GetDirectories root do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              let pages =
                  File.ReadAllLines file
                  |> Array.choose (Json.deserialize<Page> >> Result.toOption)
                  |> List.ofArray
                  |> List.sortBy _.Number

              let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
              let story = List.zip pages worlds

              for page, world in story do
                  if page.Number > 0 && page.Round.IsNone then
                      let items =
                          page.Events
                          |> List.choose (function
                              | ItemCreated item when world.Items[item.Id].Holder = InLocation world.PartyLocation -> Some item
                              | _ -> None)

                      let later = story |> List.filter (fun (other, _) -> other.Number >= page.Number) |> List.pairwise

                      let named =
                          [ for item in items do
                                for (_, before), (other, after) in later do
                                    if Cues.namesThing other.Input item then
                                        match before.Items.TryFind item.Id |> Option.map _.Holder with
                                        | Some(InLocation place) when place <> after.PartyLocation -> "left behind"
                                        | Some(InLocation _) -> "still here"
                                        | _ -> "held" ]

                      items.Length, named ]

printfn "pages %d, with a new thing on the ground %d, things %d" counts.Length (counts |> List.filter (fun (n, _) -> n > 0) |> List.length) (counts |> List.sumBy fst)
printfn "later player lines that name one: %A" (counts |> List.collect snd |> List.countBy id)
