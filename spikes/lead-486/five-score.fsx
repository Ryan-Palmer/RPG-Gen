// #486's five-page marks (docs/design/clues-heal.md section 5), from the stories of five-play.fsx. No model.
//   ... five-score.fsx score <new folder> <worlds.json>          the marks code reads, read from what a player can read
//   ... five-score.fsx sheets <new folder> <v2 folder> <out>     the blind sheets and their key: hold pages, never committed
open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let private read (file: string) =
    match Json.deserialize<Page list> (File.ReadAllText file) with
    | Ok pages -> Path.GetFileNameWithoutExtension file, pages
    | Error error -> failwith $"{file}: {error}"

let private stories (folder: string) =
    Directory.GetFiles(folder, "*.json") |> Array.sort |> Array.map read |> List.ofArray

/// The act's place of act 1 by its name in the plan. It stays the same when act 1 ends.
let private goalOf (world: World) =
    world.Arc
    |> Option.bind (fun arc ->
        StoryArc.turnOf 1 arc
        |> Option.bind _.Goal
        |> Option.bind (fun goal -> StoryArc.tryCast goal.Place arc))
    |> Option.map _.Name

/// Plain text search over what a player can read of a page: its narration, its line in the journal and the DM's answers. On
/// purpose not the rule that the journal uses, which also counts the picture's prompt.
let private names (page: Page) (name: string) =
    let bare = if name.StartsWith("The ", StringComparison.Ordinal) then name.Substring 4 else name

    page.Narration :: page.Summary :: (page.Asides |> Option.defaultValue [] |> List.map _.Answer)
    |> List.exists _.Contains(bare, StringComparison.OrdinalIgnoreCase)

let private holder (world: World) (pointer: Pointer) =
    match pointer.Holder with
    | Character id -> World.tryCharacter id world |> Option.map _.Name
    | Location id -> Some(World.placeName world id)
    | Item id -> World.tryItem id world |> Option.map _.Name
    | Quest _ -> None
    |> Option.defaultValue "-"

let private score (folder: string) (worldsFile: string) =
    let asked =
        JsonDocument.Parse(File.ReadAllText worldsFile).RootElement.EnumerateArray()
        |> Seq.map (fun world ->
            let said (name: string) = world.GetProperty(name).GetString() |> Option.ofObj |> Option.defaultValue ""
            said "Id", String.Join("\n", [ said "Premise"; said "MainQuest"; said "StartDescription"; said "StartName" ]))
        |> Map.ofSeq

    let rows =
        [ for id, pages in stories folder do
              let upTo n = List.truncate (n + 1) pages
              let worlds = [ for n in 0 .. pages.Length - 1 -> Evolve.ofPages (upTo n) ]
              let last = List.last worlds
              let goal = goalOf last
              let lead = last.Leads.TryFind 1
              let leadPlace = lead |> Option.map (fun lead -> World.placeName last lead.At)
              let namedOn = goal |> Option.bind (fun name -> pages |> List.tryFindIndex (fun page -> names page name))
              let wentOn = lead |> Option.bind (fun lead -> worlds |> List.tryFindIndex (fun world -> world.PartyLocation = lead.At))

              let typed =
                  goal
                  |> Option.exists (fun name -> PlayersView.namesWhole name (asked.TryFind id |> Option.defaultValue ""))

              let early =
                  match namedOn with
                  | Some 0 -> true
                  | Some 1 -> wentOn |> Option.forall (fun page -> page > 1)
                  | _ -> false

              let actOver =
                  worlds
                  |> List.tryFindIndex (fun world ->
                      world.Arc |> Option.exists (fun arc -> arc.Acts |> List.tryHead |> Option.exists _.Ended.IsSome))

              // The journal and the ring against the pages' own words, in act 1.
              let wrong =
                  [ for n in 0 .. pages.Length - 1 do
                        if actOver |> Option.forall (fun page -> n < page) then
                            let told name = name |> Option.exists (fun name -> upTo n |> List.exists (fun page -> names page name))
                            let world = worlds[n]
                            let belief = Leads.belief (upTo n) world
                            let ring = belief |> Option.bind _.Place |> Option.map (World.placeName world)

                            let shown =
                                belief |> Option.map _.Words |> Option.defaultValue ""

                            let endsWith (name: string) =
                                let bare = name.Replace("The ", "")
                                shown.EndsWith($"{bare}.", StringComparison.Ordinal)

                            let right =
                                match belief with
                                | None -> not (world.Leads.ContainsKey 1 && (told goal || told leadPlace))
                                | Some _ when told goal -> Option.exists endsWith goal && (ring.IsNone || ring = goal)
                                | Some _ ->
                                    told leadPlace
                                    && ring = leadPlace
                                    && not (goal |> Option.exists (fun name -> PlayersView.namesWhole name shown))

                            if not right then
                                n, shown, ring ]

              printfn
                  "%s: pages %d; act's place %A named on page %A (typed by the quest %b); lead %A, there on page %A; early %b; act 1 over %A"
                  id (pages.Length - 1) goal namedOn typed leadPlace wentOn early actOver

              for n, shown, ring in wrong do
                  printfn "  JOURNAL OR RING WRONG on page %d: %s (ring %A)" n shown ring

              {| Id = id; Whole = pages.Length > 8; Typed = typed; Early = early; Named = namedOn; Went = wentOn; Over = actOver; Wrong = not wrong.IsEmpty; Lead = lead.IsSome |} ]

    let count holds = rows |> List.filter holds |> List.length
    let went = rows |> List.filter (fun row -> row.Went |> Option.exists (fun page -> page <= 8))
    let named = went |> List.filter (fun row -> row.Named |> Option.exists (fun page -> page <= 8))
    printfn "\nstories %d, all eight pages %d, with a lead %d" rows.Length (count _.Whole) (count _.Lead)
    printfn "went to the lead by page 8: %d; of these the act's place named by page 8: %d (bar 8 in 10; not judged under 10; a reader confirms)" went.Length named.Length
    printfn "named early, not typed: %d (bar: at most 2); typed quests that name it: %d" (count (fun row -> row.Early && not row.Typed)) (count _.Typed)
    printfn "act 1 over before page 6: %d (bar: 0)" (count (fun row -> row.Over |> Option.exists (fun page -> page < 6)))
    printfn "stories where the journal or the ring disagrees with the pages: %d (bar: 0)" (count _.Wrong)

let private sheets (newFolder: string) (oldFolder: string) (out: string) =
    Directory.CreateDirectory out |> ignore
    
    let told (inputs: bool) (until: int) (pages: Page list) =
        [ for page in pages do
              if page.Number <= until then
                  if inputs && page.Input <> "" then
                      $"\n(The party: {page.Input})"

                  $"\n## Page {page.Number}\n\n{page.Narration}" ]

    // Both arms mixed, in an order that a hash of the first page gives.
    let mixed =
        [ for id, pages in stories newFolder do "new", id, pages
          for id, pages in stories oldFolder do "v2", id, pages ]
        |> List.sortBy (fun (_, _, pages) -> Rng.hashText pages.Head.Narration)
        |> List.indexed

    File.WriteAllLines(
        Path.Combine(out, "five-pages.md"),
        [ for index, (_, _, pages) in mixed do
              $"# STORY {index + 1}"
              yield! told false 5 pages
              "" ]
    )

    File.WriteAllLines(
        Path.Combine(out, "key.tsv"),
        [ for index, (arm, id, pages) in mixed do
              let world = Evolve.ofPages pages
              let lead = world.Leads.TryFind 1
              let place = lead |> Option.map (fun lead -> World.placeName world lead.At) |> Option.defaultValue "-"
              let who = lead |> Option.bind (_.Pointers >> List.tryHead) |> Option.map (holder world) |> Option.defaultValue "-"
              let reason = lead |> Option.map _.Reason |> Option.defaultValue "-"
              String.Join("\t", [ string (index + 1); arm; id; place; who; goalOf world |> Option.defaultValue "-"; reason ]) ]
    )

    // The second pair of readers: this build only, eight pages, with what the DM knows.
    File.WriteAllLines(
        Path.Combine(out, "eight-pages.md"),
        [ for index, (arm, _, pages) in mixed do
              if arm = "new" then
                  let world = Evolve.ofPages pages
                  let what = world.Arc |> Option.bind (StoryArc.turnOf 1) |> Option.map _.What |> Option.defaultValue "-"
                  $"# STORY {index + 1}"
                  let place = goalOf world |> Option.defaultValue "-"
                  $"\nTHE PLACE: {place}"
                  $"SECRET (what waits there): {what}"
                  yield! told true 8 pages
                  "" ]
    )

    printfn "%d stories on the five-page sheet" mixed.Length

match fsi.CommandLineArgs |> Array.skip 1 with
| [| "score"; folder; worlds |] -> score folder worlds
| [| "sheets"; fresh; old; out |] -> sheets fresh old out
| _ -> failwith "score <new folder> <worlds.json> | sheets <new folder> <v2 folder> <out>"
