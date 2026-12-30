/// #589: turns outside a fight where the player's words name another place that the party knows and could set out for, and
/// the answer asked for no move: how many, and what the beat says of the place. From saved pages; no model.
/// dotnet fsi spikes/parted-589/count.fsx <out.tsv> <run folder> ...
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
          let after = Evolve.ofPages (history @ [ page ])

          let asksMove =
              page.Requested
              |> List.exists (function
                  | MoveParty _ -> true
                  | CreateLocation place -> place.PartyEntersNow
                  | _ -> false)

          let isTurn = before.Combat.IsNone && page.Round.IsNone && page.Input <> ""
          let visited = history |> Seq.collect _.Events |> Evolve.visited
          let seen = PlayersView.seenOnMap history before

          let named (text: string) =
              before.Locations.Values
              |> Seq.filter (fun place ->
                  place.Id <> before.PartyLocation
                  && text.Contains(StoryArc.bareName place.Name, StringComparison.OrdinalIgnoreCase)
                  && Result.isOk (Travel.maySetOut seen visited place.Id))
              |> Seq.map _.Name
              |> List.ofSeq

          if isTurn && not asksMove && after.PartyLocation = before.PartyLocation then
              match named page.Input with
              | [] -> yield $"{label}\t{story.Scenario}:{story.Seed}:{number}\tnot-named\t\t\t\t"
              | places ->
                  let going = (PartyMove.goingFor history before page.Input).IsSome

                  let names = String.concat ", " places
                  let inBeat = not (named page.Beat).IsEmpty

                  yield
                      $"{label}\t{story.Scenario}:{story.Seed}:{number}\tnamed\t{names}\t{going}\t{inBeat}\t{oneLine page.Input}\t{oneLine page.Beat}"
          elif isTurn then
              yield $"{label}\t{story.Scenario}:{story.Seed}:{number}\tmoved\t\t\t\t" ]

let private rows =
    [ for folder in Array.skip 2 fsi.CommandLineArgs do
          for story in StoryJudge.readStories folder |> Result.defaultValue [] do
              yield! read (Path.GetFileName folder) story ]

File.WriteAllLines(out, rows)

for kind, group in rows |> List.countBy (fun row -> row.Split('\t')[2]) do
    printfn $"{kind} {group}"
