// #223 offline: the next book after each saved story that has an arc. A story that never closed gets a closing on its
// last page. Checked: page 0's events fold to the carried world, the carried world breaks no invariant the finished one
// did not, and nobody is left out that a page named. Printed: the size of the sequel's spine request. No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/sequel-books-223/replay.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Row =
    { Story: string
      Folds: bool
      Broken: string list
      Unmet: int // arc-made things no page named
      KeptHidden: int // of them, kept because something known needs them
      Leaks: string list // an unmet name in the carried facts, lore, quests or promises
      Tale: int
      Spine: int }

let private closed (pages: Page list) =
    if StoryArc.closed (Evolve.ofPages pages) then
        pages
    else
        let last = List.last pages
        let closing = Some(Option.defaultValue [] last.Arced @ [ BookClosed last.Number ])
        List.take (pages.Length - 1) pages @ [ { last with Arced = closing } ]

let private replay (story: string) (pages: Page list) : Row option =
    let pages = closed pages
    let finished = Evolve.ofPages pages

    match Sequel.ofBook "The First Book" pages with
    | Error reason ->
        printfn $"{story}: none ({reason})"
        None
    | Ok sequel ->
        let world = sequel.World
        let unmet = PlayersView.unrevealed pages "" finished

        let kept (entity: EntityRef) =
            match entity with
            | EntityRef.Character id -> world.Characters.ContainsKey id
            | EntityRef.Item id -> world.Items.ContainsKey id
            | EntityRef.Location id -> world.Locations.ContainsKey id
            | EntityRef.Quest id -> world.Quests.ContainsKey id

        let name (entity: EntityRef) =
            match entity with
            | EntityRef.Character id -> finished.Characters[id].Name
            | EntityRef.Item id -> finished.Items[id].Name
            | EntityRef.Location id -> finished.Locations[id].Name
            | EntityRef.Quest id -> finished.Quests[id].Title

        let texts =
            [ yield! world.Lore
              for KeyValue(key, value) in world.Facts do
                  yield $"{key} {value}"
              for quest in world.Quests.Values do
                  yield $"{quest.Title}. {quest.Goal}"
                  yield! quest.Notes
              for promise in world.Promises do
                  yield promise.For ]

        let start = world.Locations[world.PartyLocation]
        let before = Invariants.check Evolve.empty finished |> Set.ofList

        Some
            { Story = story
              Folds = Evolve.fold Evolve.empty sequel.Setup = world
              Broken = Invariants.check Evolve.empty world |> List.filter (before.Contains >> not)
              Unmet = unmet.Count
              KeptHidden = unmet |> Seq.filter kept |> Seq.length
              Leaks =
                unmet
                |> Seq.map name
                |> Seq.filter (fun name -> texts |> List.exists (PlayersView.named name))
                |> Seq.toList
              Tale = (List.last world.Lore).Length
              Spine = (ArcPrompts.spineUser world [] start + ArcPrompts.sequelSpine sequel).Length }

let rows =
    [ for folder in fsi.CommandLineArgs |> Array.skip 1 do
          match Images.readSet (System.IO.Path.Combine(folder, "pages.jsonl")) with
          | Error error -> eprintfn $"{folder}: {error}"
          | Ok stories ->
              for scenario, seed, pages in stories do
                  if (Evolve.ofPages pages).Arc.IsSome then
                      yield! replay $"{System.IO.Path.GetFileName folder}/{scenario}/{seed}" pages |> Option.toList ]

for row in rows do
    if not row.Folds || not row.Broken.IsEmpty || not row.Leaks.IsEmpty then
        printfn $"{row.Story}: folds {row.Folds}, broken %A{row.Broken}, leaks %A{row.Leaks}"

let most (size: Row -> int) = rows |> List.map size |> List.max

printfn
    $"stories {rows.Length}, fold differs {rows |> List.filter (_.Folds >> not) |> List.length}, new invariant breaks {rows |> List.filter (_.Broken.IsEmpty >> not) |> List.length}, leaks {rows |> List.filter (_.Leaks.IsEmpty >> not) |> List.length}"

printfn
    $"unmet arc-made {rows |> List.sumBy _.Unmet}, of them kept hidden {rows |> List.sumBy _.KeptHidden}; longest tale {most _.Tale} characters, longest spine request {most _.Spine} characters"
