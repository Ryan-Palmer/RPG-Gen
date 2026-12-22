// #223 offline: the next book after each saved story that has an arc. A story that never closed gets a closing on its
// last page. Checked: page 0's events fold to the carried world, the carried world breaks no invariant the finished one
// did not, everything the players know is kept, and neither the carried texts (by a word of a name, the rule that
// filters them), the story view nor the DM screen without its toggle (by the whole name) tell of an unmet one.
// Since the redesign (§9) also: the party stands at a new place, and the tale is apart from the world. Printed: the size of
// what the arc writer is told, and how many pick each kind of thread. No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/sequel-books-223/replay.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Server

type Row =
    { Story: string
      Folds: bool
      Broken: string list
      Unmet: int // arc-made things no page named
      KeptHidden: int // of them, kept because something known needs them
      Leaks: string list // an unmet name in the carried facts, lore, quests or promises
      Told: string list // an unmet name on the new book's DM screen or in its story view
      Control: int // unmet names the DM screen shows with its toggle on: what the check above can find
      LeftOut: string list // what the players know, not carried
      Tale: int
      Thread: string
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
    | Ok carried ->
        let picks = Sequel.pick 1UL [] carried
        let sequel = Sequel.startingAt (Sequel.wayside carried) carried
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
              yield! sequel.Tale
              for KeyValue(key, value) in world.Facts do
                  yield $"{key} {value}"
              for quest in world.Quests.Values do
                  yield $"{quest.Title}. {quest.Goal}"
                  yield! quest.Notes
              for promise in world.Promises do
                  yield promise.For ]

        let opening =
            { pages.Head with
                Events = sequel.Setup @ (sequel.Tale |> List.map LoreAdded)
                Narration = ""
                Summary = ""
                Input = ""
                Shot = None
                Chronicle = None
                Plotted = None
                Arced = None
                Asides = None }

        let book: Store.Story =
            { Header =
                { LogVersion = Store.currentLogVersion
                  Id = "next"
                  Title = "The Next Book"
                  Seed = 1UL
                  Created = System.DateTimeOffset.UnixEpoch
                  Parent = None
                  Style = None
                  Difficulty = None
                  Follows = None }
              Pages = [ opening ] }

        let everything =
            [ yield! finished.Characters.Keys |> Seq.map EntityRef.Character
              yield! finished.Items.Keys |> Seq.map EntityRef.Item
              yield! finished.Locations.Keys |> Seq.map EntityRef.Location ]

        let known = everything |> List.filter (unmet.Contains >> not)
        let shown = Json.serialize (DmScreen.ofStory false book []) + Json.serialize (StoryView.ofStory book)

        // What the known wear is known with them.
        let worn =
            finished.Characters.Values
            |> Seq.filter (fun person -> not (unmet.Contains(EntityRef.Character person.Id)))
            |> Seq.collect _.Equipped
            |> Seq.map EntityRef.Item
            |> Set.ofSeq

        // What the players know by the same name, or read in a party member's own concept, is no leak.
        let ownWords =
            [ yield! known |> List.map name
              yield! worn |> Seq.map name
              yield! finished.Party |> List.map (fun id -> finished.Characters[id].Concept) ]

        let secrets =
            unmet - worn
            |> Seq.filter kept
            |> Seq.map name
            |> Seq.filter (fun secret -> not (ownWords |> List.exists _.Contains(secret)))
            |> Seq.toList

        let spoiled = Json.serialize (DmScreen.ofStory true book [])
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
              Told = secrets |> List.filter shown.Contains
              Control = secrets |> List.filter spoiled.Contains |> List.length
              LeftOut = known |> List.filter (kept >> not) |> List.map name
              Tale = sequel.Tale |> List.sumBy _.Length
              Thread =
                (match picks.Thread with
                 | Some(Sequel.Person(_, known)) when known.StartsWith "whom" -> "someone known"
                 | Some(Sequel.Person _) -> "a promise"
                 | Some(Sequel.Errand _) -> "a quest"
                 | None -> "nobody")
              Spine = (ArcPrompts.sequelAbout picks world).Length }

let rows =
    [ for folder in fsi.CommandLineArgs |> Array.skip 1 do
          match Images.readSet (System.IO.Path.Combine(folder, "pages.jsonl")) with
          | Error error -> eprintfn $"{folder}: {error}"
          | Ok stories ->
              for scenario, seed, pages in stories do
                  if (Evolve.ofPages pages).Arc.IsSome then
                      yield! replay $"{System.IO.Path.GetFileName folder}/{scenario}/{seed}" pages |> Option.toList ]

for row in rows do
    if not row.Folds || not row.Broken.IsEmpty || not row.Leaks.IsEmpty || not row.Told.IsEmpty || not row.LeftOut.IsEmpty then
        printfn $"{row.Story}: folds {row.Folds}, broken %A{row.Broken}, leaks %A{row.Leaks}, told %A{row.Told}, left out %A{row.LeftOut}"

let most (size: Row -> int) = rows |> List.map size |> List.max

printfn
    $"stories {rows.Length}, fold differs {rows |> List.filter (_.Folds >> not) |> List.length}, new invariant breaks {rows |> List.filter (_.Broken.IsEmpty >> not) |> List.length}, carried texts leak {rows |> List.filter (_.Leaks.IsEmpty >> not) |> List.length}, screen or view tells {rows |> List.filter (_.Told.IsEmpty >> not) |> List.length} (with the toggle on, {rows |> List.sumBy _.Control} names), known left out {rows |> List.filter (_.LeftOut.IsEmpty >> not) |> List.length}"

printfn
    $"unmet arc-made {rows |> List.sumBy _.Unmet}, of them kept hidden {rows |> List.sumBy _.KeptHidden}; longest tale {most _.Tale} characters, the arc writer is told at most {most _.Spine} characters; threads %A{rows |> List.countBy _.Thread}"
