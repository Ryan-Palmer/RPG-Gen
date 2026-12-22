// #288 offline (no model): how much of the waiting for clues comes from beats whose routes share one spot or have none
// anywhere, against the dice and the party looking elsewhere (docs/design/act-one.md).
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/act-one-288/spots.fsx <fewest pages> [<run name part>]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = fsi.CommandLineArgs[1] |> int
let part = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue ""

let private looking =
    [ "Investigation"; "Perception"; "Insight"; "History"; "Arcana"; "Religion"; "Nature"; "Survival"; "Medicine" ]

/// Why an act 1 page waited for a clue, and the shape of the aimed beat's routes.
let rows (pages: Page list) =
    // The rule as code would test it on the page where act 1 was detailed: a beat keeps a route the party could reach
    // there (anywhere, the party's place, or someone there) and its routes do not all share one spot.
    let refused =
        pages
        |> List.tryFindIndex (fun page ->
            StoryArc.eventsOf page
            |> List.exists (fun event ->
                match event with
                | ActDetailed(1, _, _) -> true
                | _ -> false))
        |> Option.map (fun index ->
            let world = Evolve.ofPages (List.truncate (index + 1) pages)
            let arc = world.Arc.Value
            let nameOf key = arc.Cast |> List.tryFind (fun cast -> cast.Key = key) |> Option.map _.Name

            let here =
                Set.ofList
                    [ world.Locations[world.PartyLocation].Name
                      for character in world.Characters.Values do
                          if character.Location = world.PartyLocation then
                              character.Name ]

            arc.Beats
            |> List.filter (fun beat -> beat.Act = 1)
            |> List.map (fun beat ->
                let inReach =
                    beat.Routes
                    |> List.exists (fun route ->
                        match route.Via with
                        | None -> true
                        | Some key -> nameOf key |> Option.exists here.Contains)

                beat.Key, (not inReach || (beat.Routes |> List.map _.Via |> List.distinct |> List.length) = 1))
            |> Map.ofList)
        |> Option.defaultValue Map.empty

    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    let firstEnd =
        pages
        |> List.tryPick (fun page ->
            StoryArc.eventsOf page
            |> List.tryPick (fun event ->
                match event with
                | ActEnded(1, _) -> Some page.Number
                | _ -> None))

    [ for before: World, page: Page, after: World in List.zip3 (List.truncate pages.Length worlds) pages (List.tail worlds) do
          if
              page.Number > 0
              && page.Round.IsNone
              && before.Arc.IsSome
              && not (World.partyDead before)
              && firstEnd |> Option.forall (fun ended -> page.Number <= ended)
              && not (StoryArc.waits before)
          then
              match StoryArc.aim before with
              | Some beat when beat.Opened.IsNone ->
                  let spots = beat.Routes |> List.map _.Via |> List.distinct |> List.length
                  let ruled = refused |> Map.tryFind beat.Key |> Option.defaultValue false

                  let secret = StoryArc.secretOf before.Notebook beat

                  let found =
                      StoryArc.secretOf after.Notebook beat
                      |> Option.exists (fun held -> held.Clues |> List.exists (fun clue -> clue.FoundOn = Some page.Number))

                  let held = secret |> Option.map (fun held -> held.Clues |> List.filter _.FoundOn.IsSome |> List.length)

                  let looks =
                      page.Rolls
                      |> List.choose (fun roll ->
                          match roll with
                          | Checked(_, check, _, _, ok) when looking |> List.exists ((sprintf "%A" check).Contains) -> Some ok
                          | _ -> None)

                  let why =
                      match secret with
                      | None -> "no secret yet"
                      | Some secret ->
                          let onOffer =
                              Notebook.cluesOnOffer before page.Number
                              |> List.exists (fun (_, clue) -> secret.Clues |> List.exists (fun held -> held.Text = clue.Text))

                          if onOffer then
                              if looks |> List.exists id then "on offer, a looking roll won"
                              elif not looks.IsEmpty then "on offer, looking rolls lost"
                              else "on offer, no looking roll"
                          elif
                              secret.Clues
                              |> List.exists (fun clue -> clue.FoundOn.IsNone && Notebook.reachable before clue.Site)
                          then
                              "resting after a find"
                          else
                              "nothing unfound within reach"

                  yield why, found, spots = 1, ruled, (held = Some 0)
              | _ -> () ]

let all =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file && folder.Contains part && not (folder.Contains "-223-") then
              match Images.readSet file with
              | Error _ -> ()
              | Ok stories ->
                  for _, _, pages in stories do
                      if pages.Length >= fewest && (Evolve.ofPages pages).Arc.IsSome then
                          yield! rows pages ]

printfn "%d pages waiting for a clue, %d of them found none" all.Length (all |> List.filter (fun (_, found, _, _, _) -> not found) |> List.length)
printfn "%-34s %6s %6s %9s %8s %22s" "why" "pages" "missed" "one-spot" "rule" "rule, no clue yet"

for why, group in all |> List.groupBy (fun (why, _, _, _, _) -> why) |> List.sortByDescending (snd >> List.length) do
    let missed = group |> List.filter (fun (_, found, _, _, _) -> not found)
    let count test = missed |> List.filter test |> List.length

    printfn
        "%-34s %6d %6d %9d %8d %22d"
        why
        group.Length
        missed.Length
        (count (fun (_, _, one, _, _) -> one))
        (count (fun (_, _, _, ruled, _) -> ruled))
        (count (fun (_, _, _, ruled, none) -> ruled && none))
