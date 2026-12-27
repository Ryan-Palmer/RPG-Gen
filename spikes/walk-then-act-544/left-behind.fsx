// #544: acts refused because their target is not here, by what the party can know of them. No model.
//   dotnet fsi spikes/walk-then-act-544/left-behind.fsx <out.txt>     the pages where the target still stands where they left them
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let rows =
    [ for dir in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          if File.Exists $"{dir}/pages.jsonl" then
              for story in (try StoryJudge.readStories dir |> Result.defaultValue [] with _ -> []) do
                  for page in story.Pages do
                      let refused =
                          page.Rolls
                          |> List.choose (function Refused(who, reason) when reason.Contains "here" -> Some who | _ -> None)

                      match page.Interpreted with
                      | Some trace when not refused.IsEmpty ->
                          let pages = story.Pages |> List.filter (fun earlier -> earlier.Number < page.Number)
                          let world = Evolve.ofPages pages
                          let met = PlayersView.lastMet pages

                          for action in trace.Answer do
                              match Targets.aimedAt action.Kind |> Option.bind world.Characters.TryFind with
                              | Some person when
                                  List.contains action.Actor refused
                                  && person.Location <> world.PartyLocation
                                  && not (List.contains person.Id world.Party)
                                  ->
                                  let knows = met.TryFind person.Id = Some person.Location && person.Life <> Dead
                                  knows, $"{Path.GetFileName dir}/{story.Scenario}/{story.Seed} p{page.Number}", page.Input, person.Name, world.Locations[person.Location].Name, page.Beat, (page.Rolls |> List.forall _.IsRefused)
                              | _ -> ()
                      | _ -> () ]

let known = rows |> List.filter (fun (knows, _, _, _, _, _, _) -> knows)
printfn $"{rows.Length} refused acts at somebody elsewhere; {known.Length} at somebody who stands where the party left them, {(known |> List.distinctBy (fun (_, _, input, _, _, _, _) -> input)).Length} lines"
File.WriteAllLines(fsi.CommandLineArgs[1], known |> List.map (fun (_, at, input, who, place, beat, _) -> $"{at} | {input} | {who} at {place}\n    {beat}\n"))
let whole = known |> List.filter (fun (_, _, _, _, _, _, all) -> all) |> List.distinctBy (fun (_, at, _, _, _, _, _) -> at)
printfn $"on {whole.Length} pages nothing but refused acts was done:"
for _, at, input, who, _, _, _ in whole do printfn $"  {at} | {who} | {input}"
