// docs/design/bought-unpaid.md: what `CoinKept.oneSided` makes of every saved page (kept and first answers), no model. Run with two builds and compare.
#load "../../.run/loadall.fsx"
open Loadall
open RPGGen.Core
open RPGGen.Engine

let evenings =
    [ for evening in [ "evening8"; "evening9"; "evening10" ] do
          let root = $"I:/Repos/RPGGen/.run/night/evening-stories/{evening}/stories"

          if System.IO.Directory.Exists root then
              for folder in System.IO.Directory.GetDirectories root do
                  match Store.load (Store.StoriesRoot root) (System.IO.Path.GetFileName folder) with
                  | Ok story -> evening, story.Pages
                  | _ -> () ]

let mutable count = 0

for story, pages in Seq.concat [ Seq.ofList evenings; ofApp (); ofRuns () ] do
    try
        let mutable world = Evolve.ofPages [ pages.Head ]

        for index, page in List.indexed pages |> List.tail do
            let before = world
            world <- Evolve.fold world (Evolve.pageEvents page)
            count <- count + 1

            for which, ops in [ "kept", page.Requested; "first", defaultArg page.FirstOps [] ] do
                match CoinKept.oneSided before (List.take index pages) page.Actions page.Input ops with
                | Some _ as found ->
                    let paid = (sprintf "%A" found).Split "ChangeGold" |> Array.length
                    let text = System.Text.RegularExpressions.Regex.Matches(sprintf "%A" found, @"ChangeGold\s*\(CharacterId ""[^""]*"",\s*-?\d+\)") |> Seq.map (fun one -> RPGGen.Core.Text.oneLine one.Value) |> String.concat " "
                    printfn "HIT %s p%d %s %s | %s" story page.Number which text (Text.oneLine page.Input)
                | None -> ()
    with _ -> ()

printfn "pages %d" count
