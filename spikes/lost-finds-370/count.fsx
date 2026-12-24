// #370, offline (no model): every move of a thing that the rules refused because it was in another place than the taker
// (`Decide.decideTransferItem`), in the kept answer or in the first one, and where the thing was when the page began.
// Prints counts only; writes the pages with their words to the folder named (ignored by git).
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/lost-finds-370/count.fsx <out folder> <folder of runs or stories> [...]
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let page (element: JsonElement) = Json.deserialize<Page>(element.GetRawText()) |> Result.toOption

let parsed (line: string) =
    try
        Some (JsonDocument.Parse line).RootElement
    with :? JsonException ->
        None

/// Every story of a run: its key and its pages in order.
let storiesOf (file: string) =
    File.ReadAllLines file
    |> Array.toList
    |> List.choose parsed
    |> List.choose (fun saved ->
        match saved.TryGetProperty "Page" with
        | true, found when found.ValueKind = JsonValueKind.Object ->
            let text (name: string) =
                match saved.TryGetProperty name with
                | true, value -> value.ToString()
                | _ -> "?"

            page found |> Option.map (fun page -> $"""{text "Scenario"}/{text "Seed"}""", page)
        | true, _ -> None
        | false, _ -> page saved |> Option.map (fun page -> "played", page))
    |> List.groupBy fst
    |> List.map (fun (key, pages) -> key, pages |> List.map snd |> List.sortBy _.Number)
    // A file of single pages (the same number twice) is a set, not a story.
    |> List.filter (fun (_, pages) -> (pages |> List.distinctBy _.Number).Length = pages.Length)

let rec placeOf (world: World) (depth: int) (holder: Holder) =
    match holder with
    | InLocation id -> Some id
    | HeldBy id -> world.Characters.TryFind id |> Option.map _.Location
    | InContainer box when depth < 9 -> world.Items.TryFind box |> Option.bind (fun found -> placeOf world (depth + 1) found.Holder)
    | InContainer _ -> None

let placeOfItem (world: World) item = world.Items.TryFind item |> Option.bind (fun found -> placeOf world 0 found.Holder)

/// The place an id is in: a place, a person or a thing.
let placeOfTarget (world: World) (target: string) =
    world.Locations.Keys
    |> Seq.tryFind (fun id -> Id.location id = target)
    |> Option.orElseWith (fun () ->
        world.Characters.Values |> Seq.tryFind (fun who -> Id.character who.Id = target) |> Option.map _.Location)
    |> Option.orElseWith (fun () ->
        world.Items.Keys |> Seq.tryFind (fun id -> Id.item id = target) |> Option.bind (placeOfItem world))

type Slip =
    { Run: string
      Key: string
      Page: Page
      Item: string
      Target: string
      /// Which answer it stands in.
      First: bool
      ToParty: bool
      /// The taker (or their place) and the thing were in one place when the page began.
      Together: bool
      /// Some person outside the party had it.
      Theirs: bool
      New: bool
      Moved: bool
      /// The thing is where it was meant to go at the page's end, or the party has a thing of that name.
      Right: bool
      Reason: string }

let isSlip (rejection: Rejection) = rejection.Errors |> List.exists _.Contains("an item changes hands only within one place")

let slips run key (world: World) (page: Page) =
    let after = Evolve.fold world page.Events
    let party who = List.contains who world.Party

    let of' first (rejections: Rejection list) =
        rejections
        |> List.filter isSlip
        |> List.choose (fun rejection ->
            match rejection.Op with
            | TransferItem(item, Destination target) ->
                let was = placeOfItem world item
                let holder = Denials.holderOf after Set.empty target

                let name = after.Items.TryFind item |> Option.map _.Name |> Option.defaultValue (Id.item item)

                Some
                    { Run = run
                      Key = key
                      Page = page
                      Item = name
                      Target = target
                      First = first
                      ToParty = holder |> Option.exists party
                      Together = was.IsSome && was = placeOfTarget world target
                      Theirs = Denials.holderOf world Set.empty (Id.item item) |> Option.exists (party >> not)
                      New = not (world.Items.ContainsKey item)
                      Moved = page.Events |> List.exists _.IsPartyMoved
                      Right =
                        after.Items.Values
                        |> Seq.exists (fun found ->
                            found.Name = name
                            && (match holder with
                                | Some who when party who -> Denials.holderOf after Set.empty (Id.item found.Id) |> Option.exists party
                                | _ -> found.Id = item && placeOfItem after item = placeOfTarget after target))
                      Reason = String.concat " | " rejection.Errors }
            | _ -> None)

    let kept = of' false page.Rejected

    kept
    @ (of' true (page.FirstRejected |> Option.defaultValue [])
       |> List.filter (fun first -> kept |> List.exists (fun slip -> slip.Item = first.Item) |> not))
    |> List.distinctBy (fun slip -> slip.Item, slip.Target)

let out = Directory.CreateDirectory(fsi.CommandLineArgs[1]).FullName

let folders =
    fsi.CommandLineArgs[2..]
    |> Array.collect Directory.GetDirectories
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.distinctBy Path.GetFileName

let results =
    folders
    |> Array.Parallel.map (fun folder ->
        let run = Path.GetFileName folder

        [ for key, pages in storiesOf (Path.Combine(folder, "pages.jsonl")) do
              yield!
                  pages
                  |> List.mapFold (fun world page -> (page, world), Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                  |> fst
                  |> List.filter (fun (page, _) -> page.Number > 0)
                  |> List.map (fun (page, world) -> slips run key world page) ])
    |> Array.toList
    |> List.concat

let all = results |> List.concat
printfn $"{results.Length} turn pages, {all.Length} refused moves of a thing on {results |> List.filter (_.IsEmpty >> not) |> List.length} pages"

all
|> List.countBy (fun slip ->
    (if slip.ToParty then "to party" else "elsewhere"),
    (if slip.New then "made on the page" elif slip.Together then "together at the start" else "apart at the start"),
    (if slip.Theirs then "someone's" else "free or ours"),
    (if slip.Moved then "party moved" else "no move"),
    (if slip.Right then "put right" else "LOST"))
|> List.sortBy fst
|> List.iter (fun (row, count) -> printfn "%4d  %A" count row)

File.WriteAllLines(
    Path.Combine(out, "slips.md"),
    [ for slip in all do
          $"## {slip.Run} {slip.Key} p{slip.Page.Number} | {slip.Item} -> {slip.Target} | first {slip.First} party {slip.ToParty} together {slip.Together} theirs {slip.Theirs} new {slip.New} moved {slip.Moved} right {slip.Right}"
          $"reason: {slip.Reason}"
          $"> {slip.Page.Input}"
          $"summary: {slip.Page.Summary}"
          $"ops: %A{slip.Page.FirstOps |> Option.defaultValue slip.Page.Requested}"
          "" ]
)

// The same answers applied by this build: which of the refused moves stand now. Core's change can only be reached where
// it used to refuse for the place, so no other saved page can come out differently.
let ctx: Decide.Context =
    { Rng = Rng.fixedRolls [ 4 ]
      AttackedThisPage = Set.empty
      Denials = None
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

printfn "\nStand now:"

for folder in folders do
    let run = Path.GetFileName folder

    if all |> List.exists (fun slip -> slip.Run = run) then
        for key, pages in storiesOf (Path.Combine(folder, "pages.jsonl")) do
            pages
            |> List.fold
                (fun world page ->
                    for ops, rejected in
                        [ page.Requested, page.Rejected
                          page.FirstOps |> Option.defaultValue [], page.FirstRejected |> Option.defaultValue [] ] do
                        let was = rejected |> List.filter isSlip |> List.map _.Op

                        if not was.IsEmpty then
                            let now = (Decide.applyInOrder ctx world ops).Rejected |> List.filter isSlip |> List.map _.Op

                            for op in was |> List.except now do
                                printfn $"{run} {key} p{page.Number}: %A{op}"

                    Evolve.fold world (Evolve.pageEvents page))
                Evolve.empty
            |> ignore
