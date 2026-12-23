// #286 offline (no model): every plot clock that filled in the saved eval stories. How its last step was sent to the
// Resolver, whose clock it was, and what happened to the party on the next three turn pages.
// Usage: dotnet fsi spikes/dangers-286/fills.fsx <fewest turn pages> [<out.tsv>]
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = int fsi.CommandLineArgs[1]
let runs = "I:/Repos/RPGGen/evals/runs"
let window = 3

type After = { Hurt: bool; Fight: bool; FoeMade: bool }

type Fill =
    { Story: string
      Page: int
      Sent: string
      Owner: string
      Front: bool
      FoeHere: bool
      FoeElsewhere: bool
      After: After
      Replay: string
      Place: string
      Told: string
      Clock: ProgressClock }

let after (party: CharacterId list) (pages: Page list) =
    let events = pages |> List.collect _.Events
    { Hurt = events |> List.exists (function Damaged(who, _, _, _, _) -> List.contains who party | _ -> false)
      Fight = events |> List.exists _.IsFightBegan
      FoeMade = events |> List.exists (function CharacterCreated c -> c.Kind = NonPlayer && c.Attitude = Hostile | _ -> false) }

/// The design's rule replayed (docs/design/dangers.md): the page after the fill shows the danger, the next is the
/// party's answer; from the third on it strikes on the first turn page where the party is still there, nobody down, and won no roll.
let replay (party: CharacterId list) (steps: (Page * World) list) (filled: int) =
    let place = steps |> List.find (fun (page, _) -> page.Number = filled) |> fun (_, now) -> now.PartyLocation

    let won (page: Page) =
        page.Rolls
        |> List.exists (function
            | Checked(who, _, _, _, success) -> success && List.contains who party
            | Contested(who, _, _, _, success) -> success && List.contains who party
            | _ -> false)

    let rec go held (later: (Page * World) list) =
        match later with
        | [] -> $"story ended (held {held})"
        | (page, now) :: rest ->
            if page.Round.IsSome || now.Combat.IsSome then "already a fight"
            elif now.PartyLocation <> place then "party left"
            elif page.Number <= filled + 2 then go held rest
            elif party |> List.forall (fun id -> now.Characters[id].Life <> Alive) then "nobody standing"
            elif party |> List.exists (fun id -> now.Characters[id].Life = Down) then go (held + 1) rest
            elif won page then go (held + 1) rest
            else $"strikes p{page.Number} (held {held})"

    go 0 (steps |> List.filter (fun (page, _) -> page.Number > filled))

let read (story: string) (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
    let steps = List.zip pages worlds
    let following (page: Page) = pages |> List.filter (fun next -> next.Number > page.Number && next.Number <= page.Number + window)
    let foe (test: Character -> bool) (world: World) =
        world.Characters.Values
        |> Seq.exists (fun c -> c.Kind = NonPlayer && c.Attitude = Hostile && c.Life = Alive && test c)

    let fills =
        List.pairwise steps
        |> List.collect (fun ((_, before), (page, now)) ->
            now.Notebook.Clocks
            |> List.indexed
            |> List.choose (fun (index, clock) ->
                let wasFull = before.Notebook.Clocks |> List.tryItem index |> Option.exists (fun old -> old.Filled >= old.Steps.Length)
                if clock.Filled < clock.Steps.Length || wasFull || (following page).IsEmpty then None
                else
                    let last = List.last clock.Steps
                    Some
                        { Story = story
                          Page = page.Number
                          Sent =
                            if List.contains (Meanwhile last) now.Notebook.Pending then "Meanwhile"
                            elif List.contains (Complication(Some last)) now.Notebook.Pending then "Complication"
                            else "none"
                          Owner = clock.Owner |> Option.map Id.character |> Option.defaultValue ""
                          Front = now.Arc |> Option.exists (fun arc -> arc.Acts |> List.exists (fun act -> act.Front.Name = clock.Name))
                          FoeHere = foe (fun c -> c.Location = now.PartyLocation) now
                          FoeElsewhere = foe (fun c -> c.Location <> now.PartyLocation) now
                          After = after now.Party (following page)
                          Replay = replay now.Party steps page.Number
                          Place = now.Locations[now.PartyLocation].Name
                          Told = page.Summary
                          Clock = clock }))

    let filled = fills |> List.map _.Page |> Set.ofList
    // The same three-page window after every other turn page: the base rate.
    let others =
        steps
        |> List.filter (fun (page, now) -> page.Number > 0 && page.Round.IsNone && now.Combat.IsNone && not (filled.Contains page.Number) && not (following page).IsEmpty)
        |> List.map (fun (page, now) -> after now.Party (following page))
    fills, others

let stories =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")) && not (folder.Contains "-223-" || folder.Contains "crashed"))
    |> Array.Parallel.collect (fun folder ->
        match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
        | Error _ -> [||]
        | Ok set ->
            [| for name, seed, pages in set do
                   if pages.Length > fewest && not (Evolve.ofPages pages).Notebook.Clocks.IsEmpty then
                       yield read $"{Path.GetFileName folder}/{name}-s{seed}" pages |])

let fills, others = stories |> Array.toList |> List.unzip |> fun (f, o) -> List.concat f, List.concat o
let show (label: string) (list: After list) =
    let share test = $"{list |> List.filter test |> List.length} ({100 * (list |> List.filter test |> List.length) / max 1 list.Length}%%)"
    printfn "%-34s n=%-5d hurt %-11s fight %-11s foe made %s" label list.Length (share _.Hurt) (share _.Fight) (share _.FoeMade)

printfn "%d stories of %d+ turn pages with a clock; %d fills; next %d pages:" stories.Length fewest fills.Length window
show "every other turn page" others
show "after a fill" (fills |> List.map _.After)
for sent, group in fills |> List.groupBy _.Sent do show $"  sent as {sent}" (group |> List.map _.After)
for front, group in fills |> List.groupBy _.Front do show $"  front={front}" (group |> List.map _.After)
for owned, group in fills |> List.groupBy (fun fill -> fill.Owner <> "") do show $"  owned={owned}" (group |> List.map _.After)
for here, group in fills |> List.groupBy (fun fill -> if fill.FoeHere then "here" elif fill.FoeElsewhere then "elsewhere" else "none") do show $"  hostile {here}" (group |> List.map _.After)

if fsi.CommandLineArgs.Length > 2 then
    File.WriteAllLines(
        fsi.CommandLineArgs[2],
        [ for fill in fills do
              let steps = String.concat " / " fill.Clock.Steps
              $"{fill.Story}\t{fill.Page}\t{fill.Sent}\t{fill.Owner}\t{fill.Front}\t{fill.After.Hurt}\t{fill.After.Fight}\t{fill.After.FoeMade}\t{fill.Replay}\t{fill.Place}\t{fill.Told}\t{fill.Clock.Name}\t{steps}" ]
    )
