// #383: on the pages of the hung dangers, the plan's waiting events that sit where the party stands, and why each does not
// come. Also why a Hostile foe there is no danger to #286. No model. Build first. dotnet fsi held.fsx [part of a thread's name]
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs = "I:/Repos/RPGGen/evals/runs"
let part = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue ""

let threads =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "threads.tsv"))
    |> Array.filter (fun line -> line <> "" && not (line.StartsWith "#"))
    |> Array.map (_.Split('\t'))
    |> Array.filter (fun thread -> thread[6].Contains part)

for thread in threads do
    let run, scenario, seed, first, last = thread[1], thread[2], int thread[3], int thread[4], int thread[5]
    printfn "\n## %s (%s s%d p%d-%d)" thread[6] scenario seed first last

    let story =
        match RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, run)) with
        | Ok found -> found |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed)
        | Error error -> failwith $"{error}"

    for turn in Saved.turns (run, story) do
        let page, world = turn.Page, turn.After

        if page.Number >= first && page.Number <= last then
            let pages = turn.Earlier @ [ page ]
            let allowed = StoryArc.atParty world |> List.map _.Key

            let events =
                match world.Arc with
                | None -> []
                | Some arc ->
                    let act = StoryArc.current arc |> Option.map _.Number |> Option.defaultValue 0

                    [ for beat in arc.Beats do
                          if beat.Reached.IsNone && beat.Lost.IsNone && StoryArc.placeOf arc beat = Some world.PartyLocation then
                              let why =
                                  if beat.Act <> act then $"act {beat.Act}, now {act}"
                                  elif not (List.contains beat.Key allowed) then "the act's turn, not yet"
                                  elif not (StoryArc.awaited world pages beat).IsEmpty then
                                      let who = StoryArc.awaited world pages beat |> List.map _.Name |> String.concat ", "
                                      $"waits for {who}"
                                  else "FREE"
                              $"[{why}] {beat.What.Substring(0, min 90 beat.What.Length)}" ]

            let foes = Encounter.foesAt world world.PartyLocation |> List.map (fun foe -> $"{foe.Name} {Encounter.xp foe} may={Dangers.mayThreaten foe} cast={Dangers.isCast world foe.Id}")
            let due = page.Events |> List.exists _.IsBeatDue
            let given = page.Events |> List.exists _.IsBeatGiven
            printfn "p%d %s%s%s safe=%b foes=%A limit=%d" page.Number (World.placeName world world.PartyLocation) (if due then " DUE" else "") (if given then " GIVEN" else "") (StoryArc.isSafe world) foes (Dangers.limit world)
            for event in events do printfn "     %s" event
