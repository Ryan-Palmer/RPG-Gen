// Before the build (#469, coordinator 27 December): on how many saved pages would a clue to a further event of act 1 have
// been on offer with a won look or question, today and under the clue at an earlier place? No model.
// A further event: a waiting act-1 event after the first, at a place (by its cast) other than where the party stands.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/clue-ahead-469/replay.fsx <run folder>...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private finds =
    set
        [ Perception; Investigation; Insight; Persuasion; Intimidation; Deception; History; Survival; Nature; Arcana
          Religion ]

/// A party member found something out: a won look or question (as `claude/event-469-word`'s rule had it).
let private won (world: World) (rolls: RollResult list) =
    rolls
    |> List.exists (fun roll ->
        match roll with
        | Checked(actor, SkillCheck skill, _, _, true) -> List.contains actor world.Party && finds.Contains skill
        | _ -> false)

type private Count =
    { Story: string
      Later: int
      Placeless: int
      Won: int
      Today: int
      Held: int
      Start: int
      Any: int
      // What the build tells: finds, by its own function, each carried forward (`WayClue.tell`; no person asked).
      Built: int
      BuiltEvents: int
      // Events with at least one such page: a clue is found once.
      TodayEvents: int
      HeldEvents: int
      StartEvents: int
      AnyEvents: int }

let private count (name: string) (pages: Page list) =
    let worlds =
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> List.tail

    let last = List.last worlds

    match last.Arc with
    | None -> None
    | Some arc ->
        let start = worlds.Head.PartyLocation
        let beats = StoryArc.beatsOf 1 arc |> List.sortBy _.Turn
        let later = beats |> List.indexed |> List.filter (fun (index, _) -> index > 0)

        let hits =
            [ for number in 1 .. pages.Length - 1 do
                  let before = worlds[number - 1]

                  if won before pages[number].Rolls then
                      match before.Arc with
                      | None -> ()
                      | Some now ->
                          let offered =
                              Notebook.cluesOnOffer before number
                              |> List.map (fun (at, _) -> before.Notebook.Secrets[at.Secret].Truth)
                              |> Set.ofList

                          for index, first in later do
                              match StoryArc.tryBeat first.Key now with
                              | Some beat when StoryArc.waiting beat && beat.Opened.IsNone ->
                                  match StoryArc.placeOf now beat with
                                  | Some place when place <> before.PartyLocation ->
                                      let earlier =
                                          start
                                          :: (beats |> List.truncate index |> List.choose (StoryArc.placeOf now))

                                      let held =
                                          beat.Routes
                                          |> List.exists (fun route ->
                                              route.Via
                                              |> Option.bind (fun key -> StoryArc.tryCast key now)
                                              |> Option.bind _.Bound
                                              |> Option.exists (fun (entity, _) ->
                                                  entity = EntityRef.Location before.PartyLocation))

                                      let today = offered.Contains beat.Lead
                                      let atStart = before.PartyLocation = start
                                      let atAny = List.contains before.PartyLocation earlier

                                      yield
                                          number,
                                          beat.Key,
                                          (today, today || held, today || held || atStart, today || held || atAny)
                                  | _ -> ()
                              | _ -> () ]

        let built =
            (([], []), [ 1 .. pages.Length - 1 ])
            ||> List.fold (fun (found: Event list, finds) number ->
                let world = Evolve.fold worlds[number - 1] found

                match WayClue.tell world (List.truncate number pages) pages[number].Rolls None with
                | Some(events, words) -> found @ events, finds @ [ number, words ]
                | None -> found, finds)
            |> snd

        let pagesWith pick =
            hits |> List.filter (fun (_, _, flags) -> pick flags) |> List.map (fun (number, _, _) -> number) |> List.distinct |> List.length

        let eventsWith pick =
            hits |> List.filter (fun (_, _, flags) -> pick flags) |> List.map (fun (_, key, _) -> key) |> List.distinct |> List.length

        Some
            { Story = name
              Later = later.Length
              Placeless = later |> List.filter (fun (_, beat) -> (StoryArc.placeOf arc beat).IsNone) |> List.length
              Won =
                [ 1 .. pages.Length - 1 ]
                |> List.filter (fun number -> won worlds[number - 1] pages[number].Rolls)
                |> List.length
              Today = pagesWith (fun (a, _, _, _) -> a)
              Held = pagesWith (fun (_, b, _, _) -> b)
              Start = pagesWith (fun (_, _, c, _) -> c)
              Any = pagesWith (fun (_, _, _, d) -> d)
              Built = built.Length
              BuiltEvents = built |> List.map snd |> List.distinct |> List.length
              TodayEvents = eventsWith (fun (a, _, _, _) -> a)
              HeldEvents = eventsWith (fun (_, b, _, _) -> b)
              StartEvents = eventsWith (fun (_, _, c, _) -> c)
              AnyEvents = eventsWith (fun (_, _, _, d) -> d) }

let private rows =
    [ for run in fsi.CommandLineArgs[1..] do
          let file = Path.Combine(run, "pages.jsonl")

          if File.Exists file && (File.ReadLines file |> Seq.truncate 21 |> Seq.length) = 21 then
              match (try Images.readSet file |> Result.toOption with _ -> None) with
              | Some stories ->
                  for scenario, seed, pages in stories do
                      if Seq.length pages >= 21 then
                          match count $"{scenario} {seed} {Path.GetFileName run}" (List.ofSeq pages) with
                          | Some row -> yield row
                          | None -> ()
              | None -> () ]

if rows.Length <= 12 then
    for row in rows do
        printfn "%A" row

let private mean (pick: Count -> int) =
    float (rows |> List.sumBy pick) / float (max 1 rows.Length)

printfn "stories %d; per story: later events %.1f (no place %.1f), pages with a won look or question %.1f" rows.Length (mean _.Later) (mean _.Placeless) (mean _.Won)
printfn "pages with a further clue on offer and a won look, per story: today %.1f, clues as written %.1f, one at the start %.1f, one at any earlier place %.1f" (mean _.Today) (mean _.Held) (mean _.Start) (mean _.Any)
printfn "further events that get such a page, per story (a clue is found once): today %.1f, as written %.1f, at the start %.1f, any earlier place %.1f" (mean _.TodayEvents) (mean _.HeldEvents) (mean _.StartEvents) (mean _.AnyEvents)

printfn "the build as it is: ways told per story %.1f (stories with none: %d)" (mean _.Built) (rows |> List.filter (fun row -> row.Built = 0) |> List.length)
