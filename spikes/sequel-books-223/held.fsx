// #223 redesign, before any GPU: step 1's 24 drafts of request D (docs/design/sequel-books.md §9), held to the picks by the
// app's own code and made an arc. Counts what is refused and shows who comes back, who was dropped and act 1's owner.
// The drafts were asked for without a place of the app's, so each starts at the wayside inn. No model.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/sequel-books-223/held.fsx <step 1 run folder> <run folder>/<scenario>/<seed> ...
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let run, stories =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | run :: stories when not stories.IsEmpty -> run, stories
    | _ -> failwith "usage: held.fsx <step 1 run folder> <story> ..."

let wanted (result: Result<'T, string>) =
    match result with
    | Ok value -> value
    | Error error -> failwith error

type Line =
    { Book: string
      Repeat: int
      Request: string
      Draft: ArcDraft.Spine option }

let drafts =
    File.ReadAllLines(Path.Combine(run, "drafts.jsonl"))
    |> Array.toList
    |> List.map (Json.deserialize<Line> >> wanted)
    |> List.filter (fun line -> line.Request = "D")

let books =
    Map
        [ for story in stories do
              let parts = story.Replace('\\', '/').Split '/'
              let scenario, seed = parts[parts.Length - 2], int parts[parts.Length - 1]
              let folder = String.Join("/", Array.take (parts.Length - 2) parts)

              let _, _, pages =
                  Images.readSet (Path.Combine(folder, "pages.jsonl"))
                  |> wanted
                  |> List.find (fun (name, number, _) -> name = scenario && number = seed)

              let last = List.last pages
              let closing = Some(Option.defaultValue [] last.Arced @ [ BookClosed last.Number ])
              let closed = List.take (pages.Length - 1) pages @ [ { last with Arced = closing } ]
              $"{scenario}-{seed}", Sequel.ofBook (Evolve.ofPages closed).Bible.Title closed |> wanted ]

let outcomes =
    [ for line in drafts do
          let carried = books[line.Book]
          let picks = Sequel.pick 1UL [] carried
          let sequel = Sequel.startingAt (Sequel.wayside carried) carried
          let world = sequel.World
          let draft = line.Draft.Value
          let held = Sequel.heldSpine picks sequel draft
          let made = StoryArc.ofSpine world world.PartyLocation 0 held
          let names (cast: ArcDraft.Cast list) = cast |> List.map _.Name
          let bound = made |> Result.map (fun arc -> arc.Cast |> List.filter (fun entry -> entry.Bound.IsSome) |> List.map _.Name)
          let gone = names draft.Cast |> List.except (names held.Cast)
          let added = names held.Cast |> List.except (names draft.Cast)

          printfn
              "%s %d | %s | bound %A | renamed or dropped %A, added %A | owner %s -> %s"
              line.Book
              line.Repeat
              (match made with
               | Ok _ -> "kept"
               | Error problems -> "REFUSED " + String.Join("; ", problems))
              (Result.defaultValue [] bound)
              gone
              added
              draft.Acts.Head.Front.Owner
              held.Acts.Head.Front.Owner

          made.IsOk ]

printfn "\n%d of %d drafts make an arc at the first try" (outcomes |> List.filter id |> List.length) outcomes.Length
