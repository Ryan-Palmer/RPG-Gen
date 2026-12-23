// #288 offline (no model). Saved pages where the party first arrives at the place of act 1's turning point (not the
// start), while the turning point still waits: the set for the first experiment, one a story.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/player-paced/turn-arrivals.fsx
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

let found =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let file = Path.Combine(folder, "pages.jsonl")
          if File.Exists file && not (folder.Contains "-223-") then
              match Images.readSet file with
              | Error _ -> ()
              | Ok stories ->
                  for name, _, pages in stories do
                      if not (name.StartsWith "foe-") && (Evolve.ofPages pages).Arc.IsSome then
                          let worlds = pages |> List.ofSeq |> List.scan (fun w p -> Evolve.fold w (Evolve.pageEvents p)) Evolve.empty
                          let start = worlds[1].PartyLocation
                          let arrival =
                              List.zip3 (List.truncate (worlds.Length - 1) worlds) (List.ofSeq pages) (List.tail worlds)
                              |> List.tryPick (fun (before, page, after) ->
                                  match before.Arc |> Option.bind (StoryArc.turnOf 1) with
                                  | Some turn when turn.Reached.IsNone && after.PartyLocation <> before.PartyLocation && after.PartyLocation <> start && after.Combat.IsNone ->
                                      let arc = before.Arc.Value
                                      let here = after.Locations[after.PartyLocation].Name.ToLowerInvariant()
                                      let atPlace =
                                          turn.Needs
                                          |> List.choose (fun key -> arc.Cast |> List.tryFind (fun c -> c.Key = key))
                                          |> List.exists (fun c -> c.Kind = CastPlace && c.Name.ToLowerInvariant() = here)
                                      if atPlace then Some(page.Number, turn.What) else None
                                  | _ -> None)
                          match arrival with
                          | Some(number, what) -> yield Path.GetFileName folder, name, number, what
                          | None -> () ]

printfn "%d saved arrivals, %d distinct turning points" found.Length (found |> List.distinctBy (fun (_, _, _, what) -> what) |> List.length)
