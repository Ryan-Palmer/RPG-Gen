// Offline (no model), found on the way to #223: what holds act 1 open in long first books. Every saved eval story with an
// arc and at least the given number of pages, replayed with the arc's own rules (StoryArc) page by page.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/sequel-books-223/acts.fsx <fewest pages>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = fsi.CommandLineArgs |> Array.item 1 |> int

type Row =
    { Story: string
      Turns: int
      Rounds: int
      Fallen: int option
      Safe: int
      /// Turn pages on which a beat could happen: its line was in the page's note, so the beat question was asked.
      Asked: int
      AskedTurning: int
      NodesReached: int list
      TurningOpened: int option
      Ended: int list
      /// Pages in act 1 before its end, by what they waited for.
      Waits: (string * int) list
      Lost: int
      Pushes: int
      Text: string list }

let row (story: string) (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    let steps = List.zip3 (List.truncate pages.Length worlds) pages (List.tail worlds)
    let turnPage (page: Page) = page.Number > 0 && page.Round.IsNone
    let turnsUpTo (number: int) = pages |> List.filter (fun page -> turnPage page && page.Number <= number) |> List.length
    let events = pages |> List.collect (fun page -> StoryArc.eventsOf page |> List.map (fun event -> page.Number, event))
    let final = List.last worlds
    let arc = Option.get final.Arc

    let isNode key = StoryArc.tryBeat key arc |> Option.exists (fun beat -> not beat.Turn && beat.Act = 1)
    let isTurn key = StoryArc.tryBeat key arc |> Option.exists (fun beat -> beat.Turn && beat.Act = 1)

    let firstEnd =
        events |> List.tryPick (fun (page, event) -> match event with ActEnded(1, _) -> Some page | _ -> None)

    let fallen =
        steps |> List.tryPick (fun (_, page, after) -> if World.partyDead after then Some page.Number else None)

    let live =
        steps
        |> List.filter (fun (before, page, _) ->
            turnPage page
            && before.Arc.IsSome
            && not (World.partyDead before)
            && firstEnd |> Option.forall (fun ended -> page.Number <= ended))

    let asked = live |> List.choose (fun (before, page, _) -> StoryArc.nextTurn before |> Option.map (fun beat -> page, beat))

    let waitsFor (before: World) =
        if StoryArc.isSafe before then "a safe place (nothing presses)"
        elif (World.sideRunning before).IsSome then "a side quest"
        else
            match StoryArc.aim before with
            | None -> "no aim (beats lost or not drafted)"
            | Some beat ->
                let kind = if beat.Turn then "turning point" else "node beat"

                if beat.Opened.IsNone then $"{kind}: its clue is not found"
                elif (StoryArc.nextTurn before).IsNone then $"{kind}: its cast is not here"
                else
                    let needs = beat.Needs |> List.choose (fun key -> before.Arc |> Option.bind (StoryArc.tryCast key))

                    let elsewhere =
                        needs |> List.exists (fun entry -> entry.Kind = CastPlace && not (StoryArc.present before entry))

                    let missing = needs |> List.exists (fun entry -> not (StoryArc.present before entry))

                    let down =
                        before.Party
                        |> List.forall (fun id -> before.Characters[id].Hp.Current <= 0)

                    if down then $"{kind}: ready, but the whole party is down"
                    elif elsewhere then $"{kind}: ready by the push or an unmade place, but it needs a place the party is not in"
                    elif missing then $"{kind}: ready, but someone or something it needs is not here"
                    else $"{kind}: ready, all of it here"

    { Story = story
      Turns = pages |> List.filter turnPage |> List.length
      Rounds = pages |> List.filter (fun page -> page.Round.IsSome) |> List.length
      Fallen = fallen |> Option.map turnsUpTo
      Safe = live |> List.filter (fun (before, _, _) -> StoryArc.isSafe before) |> List.length
      Asked = asked.Length
      AskedTurning = asked |> List.filter (fun (_, beat) -> beat.Turn) |> List.length
      NodesReached = events |> List.choose (fun (page, event) -> match event with BeatReached(key, _) when isNode key -> Some(turnsUpTo page) | _ -> None)
      TurningOpened = events |> List.tryPick (fun (page, event) -> match event with BeatOpened(key, _) when isTurn key -> Some(turnsUpTo page) | _ -> None)
      Ended = events |> List.choose (fun (page, event) -> match event with ActEnded _ -> Some(turnsUpTo page) | _ -> None)
      Waits = 
        live
        |> List.countBy (fun (before, page, _) ->
            let hit =
                events
                |> List.exists (fun (number, event) -> number = page.Number && event.IsBeatReached)

            if hit then "a beat happened" else waitsFor before)
      Lost = events |> List.filter (fun (_, event) -> event.IsBeatGone) |> List.length
      Pushes = events |> List.filter (fun (_, event) -> event.IsBeatPushed) |> List.length
      Text =
        asked
        |> List.filter (fun (page, beat) ->
            not (events |> List.exists (fun (number, event) -> match event with BeatReached(key, _) -> number = page.Number && key = beat.Key | _ -> false)))
        |> List.map (fun (page, beat) ->
            let kind = if beat.Turn then "TURN" else "node"
            $"p{page.Number} {kind} [{beat.What}] | wrote: {page.Input} | told: {page.Beat}") }

let rows =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file && not (folder.Contains "-223-") then
              match Images.readSet file with
              | Error _ -> ()
              | Ok stories ->
                  for name, seed, pages in stories do
                      if pages.Length >= fewest && (Evolve.ofPages pages).Arc.IsSome then
                          row $"{Path.GetFileName folder}/{name}/{seed}" pages ]

let shown (numbers: int list) = if numbers.IsEmpty then "-" else numbers |> List.map string |> String.concat ","
let one (number: int option) = number |> Option.map string |> Option.defaultValue "-"

for row in rows do
    printfn "%s | turns %d rounds %d | party dead at %s | safe %d | node beats reached at %s | turning opened %s | acts ended at %s | asked %d (turning %d) | pushes %d lost %d" row.Story row.Turns row.Rounds (one row.Fallen) row.Safe (shown row.NodesReached) (one row.TurningOpened) (shown row.Ended) row.Asked row.AskedTurning row.Pushes row.Lost

let total = rows |> List.collect _.Waits |> List.sumBy snd
printfn "\n%d stories; %d with act 1 ended; %d with 2 node beats reached; %d with the turning point opened" rows.Length (rows |> List.filter (fun row -> not row.Ended.IsEmpty) |> List.length) (rows |> List.filter (fun row -> row.NodesReached.Length >= 2) |> List.length) (rows |> List.filter (fun row -> row.TurningOpened.IsSome) |> List.length)

for reason, found in rows |> List.collect _.Waits |> List.groupBy fst |> List.sortByDescending (snd >> List.sumBy snd) do
    printfn "%4d of %d act 1 pages (%d%%): %s" (List.sumBy snd found) total (100 * List.sumBy snd found / total) reason

/// The kind of player of a story ("long" for the long set's, else the soak set's).
let player (row: Row) =
    let scenario = row.Story.Split '/' |> Array.item 1
    scenario.Split '-' |> Array.item 1

for bots, found in rows |> List.groupBy player do
    let all = found |> List.collect _.Waits
    let pages = all |> List.sumBy snd
    let ended = found |> List.filter (fun row -> not row.Ended.IsEmpty) |> List.length
    printfn "\n%s: %d stories, %d ended act 1, %d act 1 pages" bots found.Length ended pages

    for reason, counts in all |> List.groupBy fst |> List.sortByDescending (snd >> List.sumBy snd) |> List.truncate 7 do
        printfn "  %3d%% %s" (100 * List.sumBy snd counts / pages) reason

let texts = rows |> List.collect (fun row -> row.Text |> List.map (fun text -> $"{row.Story}\n  {text}"))
File.WriteAllLines(".run/acts-not-reached.txt", texts)
