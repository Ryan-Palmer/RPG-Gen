// #336: the short call's fresh set: as the first experiment's arrivals, without any event it used (one a turning point; input lines may repeat: there are only 12 distinct ones left), and only where today's code
// finds the arrival due.
// #288 offline (no model). Saved pages where the party first arrives at the place of act 1's turning point (not the
// start), while the turning point still waits: the set for the first experiment, one a story. A start must have a saved
// page after it (its input is the first one played), no fight, a standing party and no complication already pending.
// With an argument, writes 24 of them, in an order fixed by the seed, as the frozen set.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/events-336/fresh-arrivals.fsx [set.json]
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let found =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let file = Path.Combine(folder, "pages.jsonl")
          if File.Exists file && not (folder.Contains "-223-") then
              match Images.readSet file with
              | Error _ -> ()
              | Ok stories ->
                  for name, seed, pages in stories do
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
                                      let next = pages |> Seq.tryFind (fun later -> later.Number = page.Number + 1)

                                      if
                                          atPlace
                                          && (let upto = pages |> Seq.filter (fun earlier -> earlier.Number <= page.Number) |> List.ofSeq
                                              let next = { page with Number = page.Number + 1; Events = []; Arced = None }
                                              StoryArc.arrival (upto @ [ next ]) (Evolve.ofPages (upto @ [ next ])) |> Option.isSome)
                                          && page.Number > 0
                                          && page.Round.IsNone
                                          && not (World.partyDead after)
                                          && not (after.Notebook.Pending |> List.exists _.IsComplication)
                                          && next |> Option.exists (fun later -> later.Round.IsNone && later.Input <> "")
                                      then
                                          Some(page.Number, turn.What, next.Value.Input)
                                      else
                                          None
                                  | _ -> None)
                          match arrival with
                          | Some(number, what, input) ->
                              yield
                                  {| Run = Path.GetFileName folder
                                     Scenario = name
                                     Seed = seed
                                     Page = number
                                     Event = what
                                     Input = input |}
                          | None -> () ]

printfn "%d saved arrivals, %d distinct turning points" found.Length (found |> List.distinctBy _.Event |> List.length)

let private earlier =
    JsonSerializer.Deserialize<{| Scenario: string; Event: string; Input: string |} list>(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "..", "player-paced", "set.json")))

let used = earlier |> List.map _.Event |> Set.ofList

match fsi.CommandLineArgs |> Array.tryItem 1 with
| None -> ()
| Some out ->
    let random = Random 336

    let chosen =
        found
        // Old runs' words still hold arc keys, which the build of today replaces by names; and one scripted line in
        // one scenario is one situation, however many runs played it.
        |> List.filter (fun one -> not (one.Event.Contains "[") && not (used.Contains one.Event))
        |> List.sortBy (fun _ -> random.Next())
        |> List.distinctBy _.Event
        |> List.truncate 24

    File.WriteAllText(out, JsonSerializer.Serialize(chosen, JsonSerializerOptions(WriteIndented = true)))
    chosen |> List.iteri (fun index one -> printfn "%d. %s | %s" (index + 1) one.Event one.Input)
