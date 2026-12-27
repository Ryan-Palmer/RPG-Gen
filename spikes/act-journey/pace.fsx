// How many pages the steps of a way to a turning point take in saved stories (#469). No model.
// dotnet build RPGGen.slnx, then: dotnet fsi spikes/act-journey/pace.fsx
#load "../refs.fsx"

open System.IO
open RPGGen.Core

let private stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> not (folder.Contains "-335-" || folder.Contains "-336-" || folder.Contains "foe-"))
    |> Seq.map (fun folder -> Path.Combine(folder, "pages.jsonl"))
    |> Seq.filter File.Exists
    |> Seq.collect (fun path ->
        match RPGGen.Eval.Images.readSet path with
        | Ok read -> read
        | Error _ -> [])
    |> Seq.map (fun (_, _, pages) -> pages)
    |> Seq.filter (fun pages -> pages.Length > 8)
    |> Seq.distinctBy (fun pages -> pages |> List.map _.Narration |> String.concat "")
    |> Seq.toList

let private events (page: Page) = Evolve.pageEvents page

let private spread (title: string) (values: int list) =
    match List.sort values with
    | [] -> printfn "%s: none" title
    | sorted ->
        let at (share: float) = sorted[int (share * float (sorted.Length - 1))]
        printfn "%s: %d cases, median %d, quarter %d, three quarters %d" title sorted.Length (at 0.5) (at 0.25) (at 0.75)

let private measured =
    [ for pages in stories do
          let marks =
              [ for page in pages do
                    for event in events page -> page.Number, event ]

          let firstClue =
              pages
              |> List.tryPick (fun page ->
                  let world = Evolve.ofPages (List.truncate (page.Number + 1) pages)

                  if world.Notebook.Secrets |> List.exists (fun secret -> secret.Clues |> List.exists _.FoundOn.IsSome) then
                      Some page.Number
                  else
                      None)

          let opened =
              marks
              |> List.choose (fun (number, event) ->
                  match event with
                  | BeatOpened(key, _) -> Some(key, number)
                  | _ -> None)
              |> List.distinctBy fst
              |> Map.ofList

          let told =
              marks
              |> List.choose (fun (number, event) ->
                  match event with
                  | BeatReached(key, _) -> opened.TryFind key |> Option.map (fun from -> number - from)
                  | _ -> None)

          yield firstClue, told ]

printfn "stories: %d" stories.Length
spread "page of the first clue found" (measured |> List.choose fst)
spread "pages from an event opened to it happening" (measured |> List.collect snd)
