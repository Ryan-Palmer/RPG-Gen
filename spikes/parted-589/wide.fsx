/// #589: what `PartyMove.saysGoingTo` says of every typed turn for any place that the button would take the party to, not
/// only one a way was told to: agreed with the answer's own move, or a walk that the log did not make. No model.
/// dotnet fsi spikes/parted-589/wide.fsx <out.tsv> <run folder> ...
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let private out = fsi.CommandLineArgs[1]

let private oneLine (text: string) = text.Replace('\n', ' ').Replace('\t', ' ')

let private read (label: string) (story: StoryJudge.Story) =
    let pages = Array.ofList story.Pages

    [ for number in 1 .. pages.Length - 1 do
          let history = List.ofArray pages[0 .. number - 1]
          let before = Evolve.ofPages history
          let page = pages[number]
          let words = page.Input

          if
              before.Combat.IsNone
              && page.Round.IsNone
              && words <> ""
              && not (words.StartsWith "We go to " || words.StartsWith "We go back to ")
          then
              let visited = history |> Seq.collect _.Events |> Evolve.visited
              let seen = PlayersView.seenOnMap history before

              let pressed =
                  before.Locations.Keys
                  |> Seq.tryFind (fun place ->
                      PartyMove.saysGoingTo history before words place
                      && Result.isOk (Travel.maySetOut seen visited place))

              match pressed with
              | Some place ->
                  let after = Evolve.ofPages (history @ [ page ])

                  let fate =
                      if after.PartyLocation = place then "agreed"
                      elif after.PartyLocation = before.PartyLocation then "stayed"
                      else "elsewhere"

                  let told = (PartyMove.goingFor history before words) = Some place

                  yield
                      $"{label}\t{story.Scenario}:{story.Seed}:{number}\t{fate}\t{told}\t{World.placeName before place}\t{oneLine words}\t{oneLine page.Beat}"
              | None -> () ]

let private rows =
    [ for folder in Array.skip 2 fsi.CommandLineArgs do
          for story in StoryJudge.readStories folder |> Result.defaultValue [] do
              yield! read (Path.GetFileName folder) story ]
    |> List.distinctBy (fun row ->
        let cells = row.Split '\t'
        cells[1], cells[5])

File.WriteAllLines(out, rows)

for key, count in
    rows
    |> List.countBy (fun row ->
        let cells = row.Split '\t'
        cells[2], cells[3]) do
    printfn $"fate, a way told: {key} {count}"
