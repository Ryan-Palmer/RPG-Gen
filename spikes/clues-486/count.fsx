// #486 offline (no model): what became of the clues of the act in play, on the saved long stories with an arc.
// A story saved in several runs is counted once, at its longest. State is Core's, so a move Core missed is a miss here too.
// Prints counts only, no words of a story.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/clues-486/count.fsx [<fewest turn pages>]
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.map int |> Option.defaultValue 20
let isTurn (page: Page) = page.Number > 0 && page.Round.IsNone

let copies =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        let read =
            try
                Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.mapError string
            with error ->
                Error error.Message

        match read with
        | Error _ -> [||]
        | Ok stories ->
            [| for _, _, story in stories do
                   let story = List.ofSeq story

                   if story |> List.filter isTurn |> List.length >= fewest && (Evolve.ofPages story).Arc.IsSome then
                       story |> List.truncate 12 |> List.map _.Narration |> String.concat "\n", story |])

let stories =
    copies |> Array.groupBy fst |> Array.map (fun (_, same) -> same |> Array.map snd |> Array.maxBy List.length)

// ---------- What a clue's holder is worth ----------

/// The thing's holder outside every box.
let rec holderOf (world: World) (depth: int) (item: Item) =
    match item.Holder with
    | InContainer box when depth < 6 ->
        World.tryItem box world |> Option.map (holderOf world (depth + 1)) |> Option.defaultValue item.Holder
    | holder -> holder

let held = set [ "captive"; "prisoner"; "bound"; "jailed"; "imprisoned"; "restrained" ]

let holder (world: World) (arc: Arc) (route: Route) =
    match route.Via with
    | None -> "anywhere"
    | Some key ->
        match StoryArc.tryCast key arc with
        | None -> "never made"
        | Some entry ->
            match StoryArc.entityOf entry with
            | None -> "never made"
            | Some(Character id) ->
                match World.tryCharacter id world with
                | None -> "never made"
                | Some who when who.Life = Dead -> "dead"
                | Some who when who.Attitude = Hostile -> "hostile"
                | Some who when who.Tags.Contains "fled" -> "fled"
                | Some who when who.Tags |> Set.exists held.Contains -> "held captive"
                | Some who when who.Location = world.PartyLocation -> "person here"
                | Some _ -> "person elsewhere"
            | Some(Location id) -> if id = world.PartyLocation then "place here" else "place elsewhere"
            | Some(Item id) ->
                match World.tryItem id world with
                | None -> "destroyed or lost"
                | Some item when item.Tags.Contains "destroyed" -> "destroyed or lost"
                | Some item ->
                    match holderOf world 0 item with
                    | HeldBy who when List.contains who world.Party -> "thing with the party"
                    | HeldBy who ->
                        match World.tryCharacter who world with
                        | Some who when who.Life <> Dead && who.Attitude = Hostile -> "thing held by a hostile"
                        | _ -> "thing held by someone"
                    | InLocation place when place = world.PartyLocation -> "thing here"
                    | _ -> "thing elsewhere"
            | Some _ -> "never made"

let lostStates = set [ "dead"; "hostile"; "fled"; "held captive"; "never made"; "destroyed or lost"; "thing held by a hostile" ]

let found (world: World) (beat: Beat) (route: Route) =
    world.Notebook.Secrets
    |> List.exists (fun secret ->
        secret.Truth = beat.Lead
        && secret.Clues |> List.exists (fun clue -> clue.Text = route.Text && clue.FoundOn.IsSome))

let placeOf (arc: Arc) (beat: Beat) =
    beat.Needs @ (beat.Routes |> List.choose _.Via)
    |> List.tryPick (fun key -> StoryArc.tryCast key arc |> Option.filter _.Kind.IsCastPlace)

let names (entry: CastEntry) (text: string) =
    PlayersView.named entry.Name text
    || (entry.Name.StartsWith("The ", StringComparison.OrdinalIgnoreCase)
        && PlayersView.named (entry.Name.Substring 4) text)

type Row =
    { Story: int
      Act: int
      Page: int
      /// The turning point's routes: found, alive, by holder's state.
      States: string list
      Found: int
      Live: int
      /// Those whose words name the turning point's place, or sit at it; and any route of the act that does.
      Naming: int
      ActNaming: int
      HasPlace: bool
      LeadNames: bool
      Here: bool
      InNotebook: bool
      Offered: bool
      Opened: bool
      Lost: bool
      /// The same for the act's node beats that wait.
      NodeStates: string list
      NodesBare: int }

let rows =
    stories
    |> Array.Parallel.mapi (fun index story ->
        let worlds = Pacing.worldsOf story

        [ for number in 1 .. story.Length - 1 do
              if isTurn story[number] then
                  let world = worlds[number]

                  match world.Arc |> Option.bind (fun arc -> StoryArc.current arc |> Option.map (fun act -> arc, act)) with
                  | Some(arc, act) when act.Detailed ->
                      let turn =
                          StoryArc.beatsOf act.Number arc |> List.filter _.Turn |> List.tryLast

                      let place = turn |> Option.bind (placeOf arc)
                      let routes = turn |> Option.map _.Routes |> Option.defaultValue []
                      let open' = routes |> List.filter (fun route -> not (found world turn.Value route))
                      let states = open' |> List.map (holder world arc)
                      let naming (route: Route) = place |> Option.exists (fun place -> names place route.Text)

                      let nodes =
                          StoryArc.beatsOf act.Number arc |> List.filter (fun beat -> not beat.Turn && StoryArc.waiting beat)

                      let live (beat: Beat) =
                          beat.Routes
                          |> List.filter (fun route -> not (lostStates.Contains(holder world arc route)))
                          |> List.length

                      { Story = index
                        Act = act.Number
                        Page = number
                        States = states
                        Found = routes.Length - open'.Length
                        Live = states |> List.filter (lostStates.Contains >> not) |> List.length
                        Naming = open' |> List.filter naming |> List.length
                        ActNaming =
                          nodes |> List.collect _.Routes |> List.filter naming |> List.length
                        HasPlace = place.IsSome
                        LeadNames = Option.map2 (fun place (turn: Beat) -> names place turn.Lead) place turn |> Option.defaultValue false
                        Here = place |> Option.bind StoryArc.entityOf |> Option.exists ((=) (Location world.PartyLocation))
                        InNotebook = turn |> Option.bind (StoryArc.secretOf world.Notebook) |> Option.isSome
                        Offered =
                          turn
                          |> Option.exists (fun turn ->
                              Notebook.cluesOnOffer world (number + 1)
                              |> List.exists (fun (_, clue) -> turn.Routes |> List.exists (fun route -> route.Text = clue.Text)))
                        Opened = turn |> Option.exists _.Opened.IsSome
                        Lost = turn |> Option.forall _.Lost.IsSome
                        NodeStates =
                          nodes
                          |> List.collect (fun beat ->
                              beat.Routes |> List.filter (found world beat >> not) |> List.map (holder world arc))
                        NodesBare = nodes |> List.filter (fun beat -> live beat < Notebook.cluesToEarn) |> List.length }
                  | _ -> () ])

let all = rows |> List.concat
let share count = $"%d{count} (%.1f{100.0 * float count / float all.Length}%%)"
let pages test = all |> List.filter test |> List.length |> share
let inStories test = rows |> Array.filter (List.exists test) |> Array.length

printfn "%d stories, %d turn pages with an act in play" stories.Length all.Length
printfn "acts ended: %d" (stories |> Array.sumBy (fun story -> (Evolve.ofPages story).Arc.Value.Acts |> List.filter _.Ended.IsSome |> List.length))

let act1 = rows |> Array.choose List.tryHead
printfn "\nThe first act's turning point: has a place %d, its lead names the place %d" (act1 |> Array.filter _.HasPlace |> Array.length) (act1 |> Array.filter _.LeadNames |> Array.length)
printfn "  its own routes naming the place: %A" (act1 |> Array.countBy _.Naming |> Array.sort)
printfn "  other beats' routes naming it: %A" (act1 |> Array.countBy _.ActNaming |> Array.sort)

printfn "\nThe turning point's clues, each page:"
printfn "  in the notebook (can be found at all): %s, %d stories" (pages _.InNotebook) (inStories _.InNotebook)
printfn "  one on offer on the next page: %s, %d stories" (pages _.Offered) (inStories _.Offered)
printfn "  opened: %s; the party at its place: %s, %d stories" (pages _.Opened) (pages _.Here) (inStories _.Here)
printfn "  one found: %d stories; two: %d" (inStories (fun row -> row.Found >= 1)) (inStories (fun row -> row.Found >= 2))
printfn "  turning point lost: %s, %d stories" (pages _.Lost) (inStories _.Lost)

for live in 0..3 do
    printfn "  %d live and not found: %s, %d stories" live (pages (fun row -> row.Live = live)) (inStories (fun row -> row.Live = live))

let last = rows |> Array.choose List.tryLast

let table (title: string) (states: Row -> string list) =
    printfn "\n%s (first page of the story | last page | stories where one ever was)" title

    [ for row in all do
          yield! states row ]
    |> List.distinct
    |> List.sort
    |> List.iter (fun state ->
        let count (rows: Row array) =
            rows |> Array.sumBy (states >> List.filter ((=) state) >> List.length)

        printfn "  %-24s %4d | %4d | %3d" state (count act1) (count last) (inStories (states >> List.contains state)))

table "Holders of the turning point's clues" _.States
table "Holders of the waiting node beats' clues" _.NodeStates

printfn "\nNode beats with fewer than two live clues, a page: %.2f; pages with one or more: %s" (all |> List.averageBy (_.NodesBare >> float)) (pages (fun row -> row.NodesBare > 0))

// ---------- Losses: a holder that was good and then was not ----------

let losses =
    [ for story in rows do
          for before, after in List.pairwise story do
              if before.Act = after.Act && before.States.Length = after.States.Length then
                  for was, is in List.zip before.States after.States do
                      if not (lostStates.Contains was) && lostStates.Contains is then
                          before.Story, is, after.Live ]

printfn "\nA good holder of a turning point's clue lost in play: %d, in %d stories" losses.Length (losses |> List.distinctBy (fun (story, _, _) -> story) |> List.length)
losses |> List.countBy (fun (_, state, _) -> state) |> List.iter (fun (state, count) -> printfn "  %s %d" state count)
printfn "  live clues left after it: %A" (losses |> List.countBy (fun (_, _, live) -> live) |> List.sort)

// ---------- How long a reachable clue takes ----------

let first test =
    rows |> Array.choose (List.tryFind test >> Option.map _.Page) |> Array.sort

printfn "\nFirst page the turning point's clues are in the notebook: %A" (first _.InNotebook)

// ---------- Can the player know of the place at all? ----------

let known =
    stories
    |> Array.choose (fun story ->
        let worlds = Pacing.worldsOf story
        let arc: Arc option = (List.head worlds).Arc |> Option.orElse (List.last worlds).Arc

        arc
        |> Option.bind (fun arc -> StoryArc.beatsOf 1 arc |> List.tryFind _.Turn |> Option.bind (placeOf arc))
        |> Option.map (fun (place: CastEntry) ->
            let entry (world: World) = world.Arc |> Option.bind (StoryArc.tryCast place.Key)

            let told = story |> List.tryFind (fun page -> names place page.Narration) |> Option.map _.Number

            let made =
                List.zip story worlds
                |> List.tryFind (fun (_, world) -> entry world |> Option.bind StoryArc.entityOf |> Option.isSome)
                |> Option.map (fst >> _.Number)

            let atStart = arc |> Option.exists (fun arc -> place.Key = arc.Opening.Place)

            let came =
                List.zip story worlds
                |> List.tryFind (fun (_, world) ->
                    entry world |> Option.bind StoryArc.entityOf |> Option.exists ((=) (Location world.PartyLocation)))
                |> Option.map (fst >> _.Number)

            {| Told = told; Made = made; Came = came; AtStart = atStart |}))

let away = known |> Array.filter (_.AtStart >> not)

printfn "\nAct 1's turning point's place: %d, where the story starts %d. Of the other %d:" known.Length (known.Length - away.Length) away.Length
printfn "  in the world on page 0: %d; later: %d; never: %d" (away |> Array.filter (_.Made >> (=) (Some 0)) |> Array.length) (away |> Array.filter (_.Made >> Option.exists (fun page -> page > 0)) |> Array.length) (away |> Array.filter _.Made.IsNone |> Array.length)
printfn "  named on a page: %d; by page 5: %d; never: %d" (away |> Array.filter _.Told.IsSome |> Array.length) (away |> Array.filter (_.Told >> Option.exists (fun page -> page <= 5)) |> Array.length) (away |> Array.filter _.Told.IsNone |> Array.length)
printfn "  the party came: %d, of which named on an earlier page: %d" (away |> Array.filter _.Came.IsSome |> Array.length) (away |> Array.filter (fun one -> match one.Came, one.Told with | Some came, Some told -> told < came | _ -> false) |> Array.length)

// ---------- Anyone of the act's cast dead, hostile or gone ----------

let casts =
    stories
    |> Array.map (fun story ->
        let world = Evolve.ofPages story

        world.Arc.Value.Cast
        |> List.choose (fun entry ->
            match StoryArc.entityOf entry with
            | Some(Character id) -> World.tryCharacter id world
            | _ -> None))

let having test = casts |> Array.filter (List.exists test) |> Array.length

printfn "\nThe arc's own people at the end: %d in the world; stories with one dead %d, one hostile %d" (casts |> Array.sumBy List.length) (having (fun who -> who.Life = Dead)) (having (fun who -> who.Attitude = Hostile && who.Life <> Dead))

// ---------- Every change of a holder's state, by the clue's own words (any beat of the act in play not reached) ----------

let changes =
    stories
    |> Array.Parallel.collect (fun story ->
        Pacing.worldsOf story
        |> List.map (fun world ->
            match world.Arc |> Option.bind (fun arc -> StoryArc.current arc |> Option.map (fun act -> arc, act)) with
            | Some(arc, act) ->
                Map
                    [ for beat in StoryArc.beatsOf act.Number arc do
                          // A beat lost on the page its person died still counts: that is a clue lost.
                          if beat.Reached.IsNone then
                              for route in beat.Routes do
                                  if not (found world beat route) then
                                      (beat.Key, route.Text), (beat.Turn, holder world arc route) ]
            | None -> Map.empty)
        |> List.pairwise
        |> List.collect (fun (before, after) ->
            [ for KeyValue(key, (turn, was)) in before do
                  match after.TryFind key with
                  | Some(_, is) when is <> was -> turn, was, is
                  | _ -> () ])
        |> List.toArray)

let harmed =
    changes |> Array.filter (fun (_, was, is) -> not (lostStates.Contains was) && lostStates.Contains is)

printfn "\nHolder changes, all kinds: %d; a good holder lost: %d (turning point's?, was, is)" changes.Length harmed.Length
changes |> Array.countBy id |> Array.sortByDescending snd |> Array.iter (printfn "  %A")

let deaths =
    stories
    |> Array.sumBy (fun story ->
        (Evolve.ofPages story).Characters.Values |> Seq.filter (fun who -> who.Kind = NonPlayer && who.Life = Dead) |> Seq.length)

printfn "Anyone dead at the end who is no player: %d" deaths

// ---------- The rule as it would be checked ----------

let turns =
    stories
    |> Array.choose (fun story ->
        let first = Pacing.worldsOf story |> List.tryFind (fun world -> world.Arc |> Option.exists (fun arc -> arc.Acts.Head.Detailed))

        first
        |> Option.bind (fun world ->
            let arc = world.Arc.Value

            StoryArc.beatsOf 1 arc
            |> List.tryFind _.Turn
            |> Option.bind (fun turn -> placeOf arc turn |> Option.map (fun place -> world, arc, turn, place))))

let count test = turns |> Array.filter test |> Array.length

let atPlace (_, _, turn: Beat, place: CastEntry) =
    turn.Routes |> List.filter (fun route -> route.Via = Some place.Key) |> List.length

let pointing (world, arc, turn: Beat, place: CastEntry) =
    turn.Routes
    |> List.filter (fun route ->
        route.Via <> Some place.Key
        && not (lostStates.Contains(holder world arc route))
        && names place route.Text)
    |> List.length

printfn "\nAct 1 as first detailed, %d turning points with a place:" turns.Length
printfn "  clues that lie at the turning point's own place: %A" (turns |> Array.countBy atPlace |> Array.sort)
printfn "  live clues elsewhere that name the place: %A" (turns |> Array.countBy pointing |> Array.sort)
printfn "  clues, all: %d; at its own place %d; holder never made %d; naming the place %d" (turns |> Array.sumBy (fun (_, _, turn, _) -> turn.Routes.Length)) (turns |> Array.sumBy atPlace) (turns |> Array.sumBy (fun (world, arc, turn, _) -> turn.Routes |> List.filter (fun route -> holder world arc route = "never made") |> List.length)) (turns |> Array.sumBy (fun (_, _, turn, place) -> turn.Routes |> List.filter (fun route -> names place route.Text) |> List.length))

let added =
    stories
    |> Array.collect (fun story ->
        [| for page in story do
               for event in defaultArg page.Arced [] do
                   match event with
                   | ArcEdited(AddRoute(key, route), cause) ->
                       let world = Evolve.ofPages (List.truncate page.Number story)

                       match world.Arc with
                       | Some arc -> cause, holder world arc route
                       | None -> ()
                   | _ -> () |])

printfn "\nClues the reviser added (holder then): %d" added.Length
added |> Array.countBy (fun (cause, state) -> (match cause with Drift _ -> "drift" | BeatLost _ -> "beat lost" | ActBreak _ -> "act break" | _ -> "front"), state) |> Array.sort |> Array.iter (printfn "  %A")

let elsewhere = turns |> Array.filter (fun (_, arc, _, place) -> place.Key <> arc.Opening.Place)

let useful (world, arc, turn: Beat, place: CastEntry) =
    turn.Routes
    |> List.filter (fun route -> route.Via <> Some place.Key && not (lostStates.Contains(holder world arc route)))
    |> List.length

printfn "\nTurning points not where the story starts: %d. Live clues that lie elsewhere, whatever they say: %A" elsewhere.Length (elsewhere |> Array.countBy useful |> Array.sort)
printfn "  of them naming the place: %A" (elsewhere |> Array.countBy pointing |> Array.sort)

let lostBeats =
    stories
    |> Array.collect (fun story -> story |> List.collect (fun page -> defaultArg page.Arced []) |> List.filter _.IsBeatGone |> List.toArray)

printfn "\nBeats lost in play (their person dead, their thing destroyed): %d" lostBeats.Length

// ---------- What the counts above rest on ----------

// The turning point's place from what it needs, or (weaker) from a clue's own holder.
let byNeed, byClue =
    turns
    |> Array.partition (fun (_, arc, turn, _) ->
        turn.Needs |> List.exists (fun key -> StoryArc.tryCast key arc |> Option.exists _.Kind.IsCastPlace))

let ownShare rows =
    $"%d{Array.sumBy atPlace rows} of %d{rows |> Array.sumBy (fun (_, _, turn: Beat, _) -> turn.Routes.Length)} clues at its own place"

printfn "\nThe place comes from the beat's needs: %d (%s); from a clue's holder: %d (%s)" byNeed.Length (ownShare byNeed) byClue.Length (ownShare byClue)

let away' = elsewhere |> Array.filter (fun row -> Array.contains row byNeed)
printfn "Away from the start, place from the needs: %d; with a live clue elsewhere naming it: %d" away'.Length (away' |> Array.filter (pointing >> (<) 0) |> Array.length)

// Clues that ever had a holder that can be lost.
let losable = set [ "person here"; "person elsewhere"; "thing here"; "thing elsewhere"; "thing with the party"; "thing held by someone" ]

let everHeld =
    stories
    |> Array.Parallel.map (fun story ->
        Pacing.worldsOf story
        |> List.collect (fun world ->
            match world.Arc |> Option.bind (fun arc -> StoryArc.current arc |> Option.map (fun act -> arc, act)) with
            | Some(arc, act) ->
                [ for beat in StoryArc.beatsOf act.Number arc do
                      for route in beat.Routes do
                          if losable.Contains(holder world arc route) then
                              beat.Turn, beat.Key, route.Text ]
            | None -> [])
        |> List.distinct)

printfn "Clues that ever had a living person or a thing: %d, of them the turning point's %d" (everHeld |> Array.sumBy List.length) (everHeld |> Array.sumBy (List.filter (fun (turn, _, _) -> turn) >> List.length))

// With `--read`: live clues that lie elsewhere, for a hand read. Not for a commit.
if fsi.CommandLineArgs |> Array.contains "--read" then
    elsewhere
    |> Array.collect (fun (world, arc, turn, place) ->
        turn.Routes
        |> List.filter (fun route -> route.Via <> Some place.Key && not (lostStates.Contains(holder world arc route)))
        |> List.map (fun route -> place.Name, holder world arc route, route.Text)
        |> List.toArray)
    |> fun clues -> clues |> Array.indexed |> Array.filter (fun (index, _) -> index % (max 1 (clues.Length / 30)) = 0)
    |> Array.iter (fun (_, (place, state, text)) -> printfn "[%s] (%s) %s" place state text)
