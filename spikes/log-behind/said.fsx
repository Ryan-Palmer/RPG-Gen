/// Every saved line that the app now reads as "we are already at ..." (docs/design/already-there.md section 8). No model.
///   dotnet fsi spikes/log-behind/said.fsx <evening folders root> <runs folder>      prints story text: not for the repo
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
let evenings, runs = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let stories =
    seq {
        for evening in Directory.GetDirectories evenings do
            let root = Path.Combine(evening, "stories")
            for folder in (if Directory.Exists root then Directory.GetDirectories root else [||]) do
                match Store.load (Store.StoriesRoot root) (Path.GetFileName folder) with
                | Ok story -> Path.GetFileName evening, story.Pages
                | Error _ -> ()
        for run, story in Saved.stories runs do
            if [ "heldout"; "n0"; "going-blind"; "sheet-2" ] |> List.forall (run.Contains >> not) then
                $"{run} {story.Scenario}/{story.Seed}", (story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd)
    }
let lines =
    [ for name, pages in stories do
          for index in 1 .. pages.Length - 1 do
              let input = pages[index].Input

              if input.Contains("already", System.StringComparison.OrdinalIgnoreCase) then
                  let told = List.truncate index pages
                  let world = Evolve.ofPages told
                  let isToDm = SheetTalk.speaksToDm (SheetTalk.namesHere world) input

                  match AlreadyThere.put told world isToDm input, AlreadyThere.begins told world input with
                  | None, None -> printfn "played    %s %d | %s" name index input
                  | Some put, _ -> printfn "TO THE DM %s %d | %s | %A" name index input (AlreadyThere.read told world put.Question)
                  | _, Some said -> printfn "THERE     %s %d | %s | %s %A" name index input said.Answer said.Events

              index ]

printfn "%d lines" lines.Length
