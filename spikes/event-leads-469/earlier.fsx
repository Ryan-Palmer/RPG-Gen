// Part 2 of the way on (#469, docs/design/event-place.md): for each later event of act 1 at a place, did the party stand
// at an earlier place while it waited, and was it the story's aim then (only the aim's clues are offered today)? No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/event-leads-469/earlier.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let found =
    [ for run in Directory.GetDirectories fsi.CommandLineArgs[1] do
          let file = Path.Combine(run, "pages.jsonl")

          if File.Exists file && (File.ReadLines file |> Seq.truncate 21 |> Seq.length) = 21 then
              match (try Images.readSet file |> Result.toOption with _ -> None) with
              | Some stories ->
                  for _, _, pages in stories do
                      if Seq.length pages >= 21 then
                          yield List.ofSeq pages
              | None -> () ]

let rows =
    found
    |> List.collect (fun pages ->
        let worlds =
            pages
            |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
            |> List.tail

        match (List.last worlds).Arc with
        | None -> []
        | Some arc ->
            let start = worlds.Head.PartyLocation
            let beats = StoryArc.beatsOf 1 arc |> List.sortBy _.Turn

            [ for index, beat in List.indexed beats do
                  if index > 0 && (StoryArc.placeOf arc beat) <> Some start then
                      let earlier =
                          start :: (beats |> List.truncate index |> List.choose (StoryArc.placeOf arc))
                          |> List.filter (fun place -> Some place <> StoryArc.placeOf arc beat)

                      let there =
                          worlds
                          |> List.filter (fun world ->
                              List.contains world.PartyLocation earlier
                              && world.Arc
                                 |> Option.bind (fun arc -> StoryArc.tryBeat beat.Key arc)
                                 |> Option.exists StoryArc.waiting)

                      yield
                          not there.IsEmpty,
                          there |> List.exists (fun world -> StoryArc.aim world |> Option.exists (fun aim -> aim.Key = beat.Key)) ])

let count test = rows |> List.filter test |> List.length
printfn $"stories {found.Length}; later events of act 1 not at the start: {rows.Length}"
printfn $"the party stood at an earlier place while it waited: {count fst}; and it was the aim then: {count snd}"
