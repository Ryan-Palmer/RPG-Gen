// The saved acts where the question of Core/ThereToFind.fs is asked, as lines for ask.fsx (they hold story text: keep the file in .run). No model.
//   dotnet fsi spikes/there-to-find/acts.fsx <evals/runs> <first run> <file with paths of other pages.jsonl> <lines.json>
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Saved

let args = fsi.CommandLineArgs
let runs, first, hand, report = args[1], args[2], args[3], args[4]

let worlds run (pages: Page list) =
    let states = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for index, page in List.indexed pages do
          if index > 0 then
              { Run = "hand"
                Story = run
                Page = page
                Earlier = List.take index pages
                Before = states[index]
                After = states[index + 1] } ]

let byHand =
    File.ReadAllLines hand
    |> Seq.collect (fun path ->
        let folder = DirectoryInfo(Path.GetDirectoryName path)

        match (try Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with error -> Error error.Message) with
        | Ok story -> (try worlds folder.Name story.Pages with _ -> [])
        | Error _ -> [])

let pages =
    Seq.append
        byHand
        (stories runs
         |> Seq.filter (fun (run, _) -> run >= first && not (run.Contains "sheet-2"))
         |> Seq.collect (fun story -> try turns story with _ -> []))
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat, turn.Page.Requested)
    |> List.ofSeq


type Line =
    { id: string
      place: string
      thing: string
      about: string
      last: string
      said: string
      actor: string
      act: string }

/// Each act with the rolls of its actor that fit it, as the page saved them.
let played (page: Page) =
    page.Actions
    |> List.map (fun action ->
        action,
        page.Rolls
        |> List.filter (function
            | Checked(who, check, _, _, _) ->
                who = action.Actor
                && (match action.Kind with
                    | Check(_, wanted, _, _, _) -> wanted = check
                    | _ -> false)
            | _ -> false))

let lines =
    [ for turn in pages do
          if turn.Page.Round.IsNone then
              match ThereToFind.asked turn.Earlier turn.Before (played turn.Page) with
              | None -> ()
              | Some(item, acts) ->
                  for index, action in List.indexed acts do
                      { id = $"{turn.Run} {turn.Story} p{turn.Page.Number}.{index}"
                        place = turn.Before.Locations[turn.Before.PartyLocation].Name
                        thing = item.Name
                        about = item.Description
                        last = (List.last turn.Earlier).Narration
                        said = turn.Page.Input
                        actor = turn.Before.Characters[action.Actor].Name
                        act = action.Intent } ]
    |> List.distinctBy (fun line -> line.thing, line.said, line.act)

File.WriteAllText(report, Json.serialize lines)
let pageOf (line: Line) = line.id.Substring(0, line.id.LastIndexOf (char 46))
printfn "pages %d, acts %d, on %d pages" pages.Length lines.Length (lines |> List.distinctBy pageOf |> List.length)
