// Links in play, offline: how often a turn page could show a tie of the arc's cast. No model.
// For each story with an arc: the cast people drafted and bound, the turn pages with a bound living cast person beside
// the party (one, two or more), and the ties already in the arc writer's words (a cast person's role or aim names
// another cast person), with how many turn pages have the tie's first person present.
// Usage, after `dotnet build src/RPGGen.Eval`:
//   dotnet fsi spikes/links-in-play/reach.fsx [--ties] <run folder> [<run folder> ...]
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let arguments = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
let showTies = List.contains "--ties" arguments
let runs = arguments |> List.filter ((<>) "--ties")

/// The cast people beside the party in this world: bound, alive.
let here (world: World) =
    match world.Arc with
    | None -> []
    | Some arc ->
        arc.Cast
        |> List.filter (fun entry -> entry.Kind = CastPerson && StoryArc.present world entry)

type Row =
    { Drafted: int
      Bound: int
      Turns: int
      One: int
      Two: int
      Ties: int
      TieBothBound: int
      TiePages: int
      TieTogether: int }

let measure (pages: Page list) =
    let final = Evolve.ofPages pages

    final.Arc
    |> Option.map (fun arc ->
        let people = arc.Cast |> List.filter (fun entry -> entry.Kind = CastPerson)

        let ties =
            [ for first in people do
                  for other in people do
                      let words = first.Role + " " + (first.Wants |> Option.defaultValue "")

                      if first.Key <> other.Key && PlayersView.named other.Name words then
                          first, other ]

        // The people here as each turn page was written: the world before it.
        let present =
            pages
            |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
            |> List.zip (pages @ [ List.last pages ])
            |> List.filter (fun (page, _) -> page.Number > 0 && page.Round.IsNone)
            |> List.truncate (pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone) |> List.length)
            |> List.map (snd >> here >> List.map _.Key)

        let bound (entry: CastEntry) = entry.Bound.IsSome
        let count test = present |> List.filter test |> List.length

        { Drafted = people.Length
          Bound = people |> List.filter bound |> List.length
          Turns = present.Length
          One = count (fun keys -> not keys.IsEmpty)
          Two = count (fun keys -> keys.Length >= 2)
          Ties = ties.Length
          TieBothBound = ties |> List.filter (fun (first, other) -> bound first && bound other) |> List.length
          TiePages =
            count (fun keys -> ties |> List.exists (fun (first, _) -> List.contains first.Key keys))
          TieTogether =
            count (fun keys ->
                ties
                |> List.exists (fun (first, other) -> List.contains first.Key keys && List.contains other.Key keys)) },
        ties)

for run in runs do
    match Images.readSet (System.IO.Path.Combine(run, "pages.jsonl")) with
    | Error error -> printfn $"{run}: {error}"
    | Ok stories ->
        let rows = stories |> List.choose (fun (name, seed, pages) -> measure pages |> Option.map (fun row -> name, seed, row))
        let total field = rows |> List.sumBy (fun (_, _, (row, _)) -> field row)
        printfn $"{System.IO.Path.GetFileName run}: stories {rows.Length}; people drafted {total _.Drafted}, bound {total _.Bound}; turn pages {total _.Turns}, a cast person here {total _.One}, two {total _.Two}; ties in words {total _.Ties}, both bound {total _.TieBothBound}; pages with a tie's person {total _.TiePages}, both {total _.TieTogether}"

        if showTies then
            for name, seed, (_, ties) in rows do
                for first, other in ties do
                    let wants = first.Wants |> Option.defaultValue ""
                    printfn $"  {name}/{seed}: {first.Name} -> {other.Name}: {first.Role} | {wants}"

// What could be tied instead: anyone outside the party the story made. A turn page counts when a person beside the
// party (awake, not hostile, not a creature with a stat block's name alone) has: another living person the party's world
// holds; an unmet cast person of the arc; and, for the arc's own people, an unmet cast person.
for run in runs do
    match Images.readSet (System.IO.Path.Combine(run, "pages.jsonl")) with
    | Error _ -> ()
    | Ok stories ->
        let rows =
            [ for _, _, pages in stories do
                  let worlds =
                      pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  for page, world in List.zip pages (List.truncate pages.Length worlds) do
                      if page.Number > 0 && page.Round.IsNone then
                          let npc (person: Character) =
                              person.Kind = NonPlayer && person.Life = Alive && person.Attitude <> Hostile

                          let talkers = World.present world |> List.filter npc
                          let all = world.Characters.Values |> Seq.filter npc |> Seq.length

                          let unmet =
                              world.Arc
                              |> Option.map (fun arc ->
                                  arc.Cast |> List.filter (fun entry -> entry.Kind = CastPerson && entry.Bound.IsNone))
                              |> Option.defaultValue []

                          let castHere = not (here world).IsEmpty
                          yield not talkers.IsEmpty, not talkers.IsEmpty && all >= 2, not talkers.IsEmpty && not unmet.IsEmpty, castHere && not unmet.IsEmpty ]

        let count test = rows |> List.filter test |> List.length
        printfn $"{System.IO.Path.GetFileName run}: turn pages {rows.Length}; a non-hostile person here {count (fun (a, _, _, _) -> a)}; and another in the world {count (fun (_, b, _, _) -> b)}; and an unmet cast person {count (fun (_, _, c, _) -> c)}; an arc person here and an unmet one {count (fun (_, _, _, d) -> d)}"

// Today's baseline for "someone here speaks of a person the party has not met": turn pages with an arc person here (as
// the page was written) whose narration names an unmet cast person, and of them the ones whose name was offered to the
// page by the arc's own note (`StoryArc.due`, the next turn's words).
for run in runs do
    match Images.readSet (System.IO.Path.Combine(run, "pages.jsonl")) with
    | Error _ -> ()
    | Ok stories ->
        let rows =
            [ for name, seed, pages in stories do
                  let worlds =
                      pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  for page, world in List.zip pages (List.truncate pages.Length worlds) do
                      match world.Arc with
                      | Some arc when page.Number > 0 && page.Round.IsNone && not (here world).IsEmpty ->
                          let unmet =
                              arc.Cast
                              |> List.filter (fun entry ->
                                  entry.Kind = CastPerson
                                  && entry.Bound.IsNone
                                  && PlayersView.named entry.Name page.Narration)

                          let offered = String.concat "\n" (RPGGen.Engine.ArcPrompts.noteLines world page.Number)
                          let own = unmet |> List.filter (fun entry -> not (PlayersView.named entry.Name offered))
                          yield $"{name}/{seed}", page.Number, unmet, own
                      | _ -> () ]

        let naming = rows |> List.filter (fun (_, _, unmet, _) -> not unmet.IsEmpty)
        let own = rows |> List.filter (fun (_, _, _, own) -> not own.IsEmpty)
        let storiesOf rows = rows |> List.map (fun (story, _, _, _) -> story) |> List.distinct |> List.length
        printfn $"{System.IO.Path.GetFileName run}: stories with an arc person here {storiesOf rows}, pages {rows.Length}; pages naming an unmet cast person {naming.Length} (stories {storiesOf naming}); not offered by the note {own.Length} (stories {storiesOf own})"

        if showTies then
            for story, number, unmet, _ in naming do
                let names = unmet |> List.map _.Name |> String.concat ", "
                printfn $"  {story} page {number}: {names}"
