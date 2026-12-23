// #337 offline: every saved story folded, one line each (a hash of the world after every page and of the storyteller's note),
// to compare this build with the one before the belief. Prints no words of a story.
//   bash spikes/belief-337/fold.sh <build folder> <out.txt>
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = "I:/Repos/RPGGen"

// The fields a world has gained; empty in a story from before them.
let plain (text: string) =
    text.Replace(",\"Beliefs\":[]", "").Replace(",\"BeliefPlans\":[]", "")

let line (name: string) (pages: Page list) =
    let hash =
        (0UL, [ 1 .. pages.Length ])
        ||> List.fold (fun hash count ->
            let pages = List.truncate count pages
            let world = Evolve.ofPages pages
            let note = NotebookPrompts.notebookNote world pages false
            Rng.hashText $"{hash}{plain (Json.serialize world)}{note}")

    $"{name} {pages.Length} {hash}"

let lines =
    [ for run in Directory.GetDirectories $"{root}/evals/runs" |> Array.sort do
          let file = Path.Combine(run, "pages.jsonl")

          if File.Exists file then
              match Images.readSet file with
              | Error _ -> $"{Path.GetFileName run} unreadable"
              | Ok stories ->
                  for name, seed, pages in stories do
                      line $"{Path.GetFileName run}/{name}/{seed}" (List.ofSeq pages)
      let stories = $"{root}/stories"

      for story in (if Directory.Exists stories then Directory.GetDirectories stories |> Array.sort else [||]) do
          let id = Path.GetFileName story

          match Store.load (Store.StoriesRoot stories) id with
          | Ok loaded -> line $"stories/{Rng.hashText id}" loaded.Pages
          | Error _ -> $"stories/{Rng.hashText id} unreadable" ]

File.WriteAllLines(fsi.CommandLineArgs[1], lines)
printfn "%d stories, %d unreadable" lines.Length (lines |> List.filter _.EndsWith("unreadable") |> List.length)
