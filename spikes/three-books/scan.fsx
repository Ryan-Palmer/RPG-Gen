// Every saved story closed by code and carried through three books (no model): what is lost, and what drifts between books 2 and 3 when
// nothing is played. Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/three-books/scan.fsx [how many]
// Prints counts and field names only. Runs of a blind set or of the mechanics sheet are not opened.
#load "../refs.fsx"
open System.IO
open FSharp.Reflection
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let most = if fsi.CommandLineArgs.Length > 1 then int fsi.CommandLineArgs[1] else 100000

let isOpen (run: string) =
    let name = (Path.GetFileName run).ToLowerInvariant()
    not (name.Contains "blind" || name.Contains "sheet" || name.Contains "mechanics")

let arc: Arc =
    { Throughline = "t"; Ending = "e"
      Opening = { Place = CastKey "k1"; Situation = ""; Present = [] }
      Acts = []; Beats = []; Cast = []; Closed = None; Truth = None }

/// The story with its book closed on its last page.
let closed (pages: Page list) =
    let last = List.last pages
    let has = (Evolve.ofPages pages).Arc.IsSome
    let ending = [ if not has then ArcDrafted arc
                   BookClosed last.Number ]
    List.updateAt (pages.Length - 1) { last with Arced = Some((last.Arced |> Option.defaultValue []) @ ending) } pages

/// A next book that ends as it opens.
let opened (like: Page) (sequel: Sequel.Sequel) =
    let sequel = Sequel.startingAt (Sequel.wayside sequel) sequel
    let picks = Sequel.pick 0UL [] sequel
    let recall = Sequel.recall sequel
    sequel,
    recall,
    [ { like with
          Number = 0; Input = ""; Actions = []; Rolls = []; Round = None; Requested = []; Rejected = []; Asides = None; Counter = None
          Chronicle = None; Plotted = None; Arced = None; Interpreted = None; Shot = None; Summary = "The new book began."
          Narration = recall
          Events = sequel.Setup @ SequelBegan(picks.Threat, picks.Earlier, recall) :: List.map LoreAdded sequel.Tale } ]


let safe name one other =
    FSharpType.GetRecordFields(one.GetType())
    |> Array.filter (fun field -> not (obj.Equals(field.GetValue one, field.GetValue other)))
    |> Array.map (fun field -> $"{name}.{field.Name}")
    |> Array.toList

let of' name (one: Map<_, _>) (other: Map<_, _>) =
    [ for KeyValue(id, value) in one do
          match other.TryFind id with
          | None -> $"{name} gone"
          | Some later -> yield! safe name value later
      for KeyValue(id, _) in other do
          if not (one.ContainsKey id) then $"{name} new" ]

let look (id: string) (pages: Page list) =
    let pages = closed pages
    let first = Evolve.ofPages pages
    match Sequel.ofBook "Book One" pages with
    | Error why -> [ $"no next book: {why}" ]
    | Ok sequel ->
        let two, recall, book = opened (List.last pages) sequel
        let second = Evolve.ofPages book
        let heroes (world: World) = world.Party |> List.map (fun id -> world.Characters[id])
        let living = heroes first |> List.filter (fun who -> who.Life <> Dead)
        let held (world: World) (who: Character) = World.itemsHeldBy who.Id world |> List.map (fun (item: Item) -> item.Name, item.Quantity) |> List.sort
        [ if Evolve.fold Evolve.empty two.Setup <> two.World then "book 2: fold is not state"
          for fault in Invariants.check Evolve.empty second do "book 2 invariant: " + System.Text.RegularExpressions.Regex.Replace(fault, @"'[^']*'|\b[A-Z][\w'’-]*(?: [A-Z][\w'’-]*)*|\d+", "_")
          for who in living do
              match second.Characters.TryFind who.Id with
              | None -> "book 2: a living hero is gone"
              | Some later ->
                  if later.Purse <> who.Purse then "book 2: a hero's purse"
                  if later.Xp <> who.Xp || later.Level <> who.Level then "book 2: a hero's level"
                  if held first who <> held second later then "book 2: a hero's things"
                  if later.Spells <> who.Spells then "book 2: a hero's spells"
          for KeyValue(id, who) in first.Characters do
              if who.Kind = NonPlayer && second.Characters.ContainsKey id then
                  if second.Characters[id].Attitude <> who.Attitude then "book 2: a feeling"
          let strangers = (Strangers.ofPages pages).Called
          for KeyValue(id, _) in strangers do
              if second.Characters.ContainsKey id && not (two.Secrets.Contains(Character id)) then
                  if (Strangers.ofPages book).Called.ContainsKey id then "a stranger goes on as one" else "book 2: a stranger's name is told"
          match (Sequel.pick 0UL [] two).Thread with
          | Some(Sequel.Person(id, _)) when two.Unnamed |> List.exists (fun one -> one.Who = id) -> "the one who comes back has no name yet"
          | _ -> ()
          // The portraits and voices that book 2 has a copy of, and what book 3 has of those though book 2 drew none.
          let portraits (pages: Page list) (setup: Event list) =
              let looks = Portraits.looksOf pages
              setup |> List.choose (function
                  | CharacterCreated who -> Portraits.pathOf who.Id (looks.TryFind who.Id |> Option.defaultValue []) (Portraits.looks who) |> Option.map (fun path -> who.Id, path)
                  | _ -> None) |> Map.ofList
          let drawn = portraits pages two.Setup
          for who in heroes second do if not (drawn.ContainsKey who.Id) then "book 2: a hero has no portrait to copy"
          let three = Sequel.ofBook "Book Two" (closed book)
          match three with
          | Ok three ->
              let again = portraits book three.Setup
              for KeyValue(id, _) in drawn do
                  if three.World.Characters.ContainsKey id && again.TryFind id <> Some(Portraits.original id) then "book 3: a portrait is lost"
              if not (Set.isSubset (Clips.carried pages two.Setup) (Clips.carried book three.Setup)) then "book 3: a voice is lost"
              for KeyValue(id, _) in strangers do
                  if three.World.Characters.ContainsKey id && not (three.Secrets.Contains(Character id)) && not (three.Unnamed |> List.exists (fun one -> one.Who = id)) then "book 3: a stranger's name is told"
              if List.length (List.distinct three.Tale) < List.length three.Tale then "3: a line of the tale twice"
          | Error _ -> ()
          match three with
          | Error why -> $"no third book: {why}"
          | Ok three ->
              if Evolve.fold Evolve.empty three.Setup <> three.World then "book 3: fold is not state"
              for fault in Invariants.check Evolve.empty three.World do "book 3 invariant: " + System.Text.RegularExpressions.Regex.Replace(fault, @"'[^']*'|\b[A-Z][\w'’-]*(?: [A-Z][\w'’-]*)*|\d+", "_")
              yield! of' "3 person" second.Characters three.World.Characters
              yield! of' "3 thing" second.Items three.World.Items
              yield! of' "3 place" second.Locations three.World.Locations
              yield! of' "3 quest" second.Quests three.World.Quests
              yield! of' "3 shop" second.Shops three.World.Shops
              yield! safe "3 world" { second with Characters = Map.empty; Items = Map.empty; Locations = Map.empty; Quests = Map.empty; Shops = Map.empty; Arc = None }
                                      { three.World with Characters = Map.empty; Items = Map.empty; Locations = Map.empty; Quests = Map.empty; Shops = Map.empty; Arc = None }
              if not (two.Tale.IsEmpty) && not (three.World.Lore |> List.exists _.Contains("Book One")) && not (three.Tale |> List.exists _.Contains("Book One")) then "3: book one's tale is gone"
              let one, other = set (two.Secrets |> Seq.map string), set (three.Secrets |> Seq.map string)
              if not (one - other).IsEmpty then "3: a secret is no secret any more" ]

let runs =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> isOpen run && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.sortDescending

let stories =
    seq {
        for run in runs do
            yield!
                File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
                |> Array.Parallel.choose (fun line -> match Json.deserialize<Scorecard.SavedPage> line with Ok saved -> Some saved | _ -> None)
                |> Array.groupBy (fun saved -> saved.Scenario, saved.Seed)
                |> Array.map (fun ((scenario, seed), saved) -> $"{Path.GetFileName run} {scenario} {seed}", saved |> Array.map _.Page |> Array.sortBy _.Number |> Array.toList)
                |> Array.filter (fun (_, pages) -> pages.Length > 3 && pages |> List.mapi (fun at page -> page.Number = at) |> List.forall id)
    }
    |> Seq.truncate most
    |> Seq.toArray

printfn "%d stories" stories.Length
stories
|> Array.Parallel.collect (fun (id, pages) ->
    (try look id pages with error -> [ "threw " + error.GetType().Name + ": " + (string error.StackTrace).Substring(0, 150) ])
    |> List.distinct |> List.map (fun fault -> fault, id) |> List.toArray)
|> Array.groupBy fst
|> Array.sortBy fst
|> Array.iter (fun (fault, found) -> printfn "%5d  %s   (%s)" found.Length fault (Array.head found |> snd))
