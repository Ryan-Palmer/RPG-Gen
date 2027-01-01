/// The saved pages that the scripts here read, each as the plot step first sees it. No model.
#load "../story-bugs/saved.fsx"
#load "../log-behind/drawn.fsx"
open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let clean (text: string) = text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')

type Item = { Key: string; Pages: Page list; After: World }

/// The page as the plot step first sees it: nothing is behind it yet.
let asFirst (page: Page) = { page with Arced = None; Plotted = None; Asides = None; Counter = None }

let itemsOf run story (pages: Page list) (wanted: string -> bool) =
    [ for index in 1 .. pages.Length - 1 do
          let key = $"{run}\t{story}\t{pages[index].Number}"
          if wanted key then
              let upTo = List.take index pages @ [ asFirst pages[index] ]
              { Key = key; Pages = upTo; After = Evolve.ofPages upTo } ]

/// "whole": the 20 stories of log-behind-2.md. Else evenings played on the server (each a folder with stories/), or saved runs.
let items (root: string) wanted =
    if root = "whole" then
        Drawn.whole |> Seq.indexed |> Seq.collect (fun (index, (_, pages)) -> itemsOf $"S{index + 1:D2}" "1" pages wanted)
    elif root.TrimEnd([| (char 47); (char 92) |]).EndsWith "evening-stories" then
        [ for evening in Directory.GetDirectories root |> Array.sort do
              let stories = Path.Combine(evening, "stories")
              for folder in (if Directory.Exists stories then Directory.GetDirectories stories else [||]) do
                  let name = Path.GetFileName evening
                  match Store.load (Store.StoriesRoot stories) (Path.GetFileName folder) with
                  | Ok story -> yield! itemsOf name "1" story.Pages wanted
                  | Error why -> eprintfn "%s: %s" name why ] |> Seq.ofList
    else
        Saved.stories root
        |> Seq.filter (fun (run, _) -> [ "heldout"; "n0"; "going-blind"; "sheet-2" ] |> List.forall (run.Contains >> not))
        |> Seq.collect (fun (run, story) ->
            let whole = story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
            itemsOf run $"{story.Scenario}/{story.Seed}" whole wanted)

let nameOf world = function
    | PagePlace.At place -> Id.location place
    | other -> string other

