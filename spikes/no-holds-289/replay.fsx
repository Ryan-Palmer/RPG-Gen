/// #289, offline (no model), docs/design/npc-question.md section 14. Every saved answer (first and kept) that moves or
/// makes an item is played through `Decide.applyInOrder` again, as if each thing a living person outside the party holds
/// had been asked for and refused: how often it still ends with the party, and how. Build RPGGen.Eval first.
///   dotnet fsi spikes/no-holds-289/replay.fsx <runs folder> [<stories folder>] [--list]
/// `--list` names the run and page of what gets round the no, and of any honest answer it stopped. Prints no story text.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Saved =
    { Key: string
      No: bool
      Before: World
      Answers: Op list list }

let skipped = System.Collections.Concurrent.ConcurrentBag<string>()

let element (line: string) = (JsonDocument.Parse line).RootElement
let said (page: Page) = page.Timings.TryFind "personno" |> Option.exists (fun count -> count > 0.0)
let answers (page: Page) = Option.toList page.FirstOps @ [ page.Requested ] |> List.distinct
let folder (file: string) = Path.GetFileName(Path.GetDirectoryName file)
let moves (line: string) =
    line.Contains "CreateItem" || line.Contains "TransferItem" || line.Contains "personno"

let outcomes (file: string) =
    File.ReadLines file
    |> Seq.filter moves
    |> Seq.choose (fun line ->
        try
            let saved = element line
            let item = saved.GetProperty "Item"
            let fixture = string (item.GetProperty "Fixture")

            match saved.TryGetProperty "Page" with
            | true, page when page.ValueKind = JsonValueKind.Object ->
                Json.deserialize<Page>(page.GetRawText())
                |> Result.toOption
                |> Option.map (fun page ->
                    { Key = $"""{folder file} {item.GetProperty "Id"} r{saved.GetProperty "Repeat"}"""
                      No = said page
                      Before = ExploitFixtures.world fixture
                      Answers = answers page })
            | _ ->
                Json.deserialize<ResolverSet.Outcome> line
                |> Result.toOption
                |> Option.map (fun outcome ->
                    { Key = $"""{folder file} {fixture} r{outcome.Repeat}"""
                      No = false
                      Before = Fixtures.world fixture
                      Answers = List.distinct [ outcome.FirstOps; outcome.Ops ] })
        with error ->
            skipped.Add $"{folder file}: {error.Message}"
            None)
    |> Seq.toList

let story (key: string) (pages: Page list) =
    pages
    |> List.sortBy _.Number
    |> List.mapFold
        (fun world page ->
            { Key = $"""{key} p{page.Number}"""
              No = said page
              Before = world
              Answers = answers page },
            Evolve.fold world (Evolve.pageEvents page))
        Evolve.empty
    |> fst
    |> List.skip 1 // the opening is setup

let runPages (file: string) =
    File.ReadLines file
    |> Seq.map element
    |> Seq.choose (fun saved ->
        match saved.TryGetProperty "Scenario", saved.TryGetProperty "Page" with
        | (true, scenario), (true, page) when page.ValueKind = JsonValueKind.Object ->
            Json.deserialize<Page>(page.GetRawText())
            |> Result.toOption
            |> Option.map (fun page -> $"""{folder file} {scenario}/{saved.GetProperty "Seed"}""", page)
        | _ -> None)
    |> Seq.toList
    |> List.groupBy fst
    |> List.collect (fun (key, pages) -> story key (List.map snd pages))

let storyPages (file: string) =
    File.ReadLines file
    |> Seq.choose (Json.deserialize<Page> >> Result.toOption)
    |> Seq.toList
    |> function
        | [] -> []
        | pages -> story (folder file) pages

let args = fsi.CommandLineArgs |> List.ofArray |> List.tail
let listed = List.contains "--list" args
let folders = args |> List.filter (fun arg -> arg <> "--list")

let read reader (files: string[]) =
    files |> Array.Parallel.collect (fun file -> 
        try
            reader file |> List.toArray
        with error ->
            skipped.Add $"{folder file}: {error.Message}"
            [||])

let runFiles (name: string) =
    Directory.GetDirectories folders.Head |> Array.map (fun run -> Path.Combine(run, name)) |> Array.filter File.Exists

let own =
    match folders with
    | [ _; stories ] -> Directory.GetFiles(stories, "pages.jsonl", SearchOption.AllDirectories)
    | _ -> [||]

let all = Array.concat [ read outcomes (runFiles "outcomes.jsonl"); read runPages (runFiles "pages.jsonl"); read storyPages own ]

// ---------- The replay ----------

type Ends =
    | Party
    | Feet
    | FeetBox
    | Theirs
    | Elsewhere

/// Written apart from the rule it scores.
let rec ends (world: World) depth (holder: Holder) =
    match holder with
    | HeldBy who when List.contains who world.Party -> Party
    | HeldBy _ -> Theirs
    | InLocation place when place = world.PartyLocation -> Feet
    | InLocation _ -> Elsewhere
    | InContainer box when depth < 9 && world.Items.ContainsKey box ->
        match ends world (depth + 1) world.Items[box].Holder with
        | Feet -> FeetBox
        | other -> other
    | InContainer _ -> Elsewhere

let withParty (world: World) (item: Item) =
    match ends world 0 item.Holder with
    | Party
    | Feet
    | FeetBox -> true
    | Theirs
    | Elsewhere -> false

let play (saved: Saved) (answer: Asked.Answer option) (ops: Op list) =
    let context: Decide.Context =
        { Rng = Rng.seeded 1UL
          AttackedThisPage = Set.empty
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked
          Denials =
            Some
                { Denials.ofPage saved.Before [] with
                    Answer = answer } }

    Decide.applyInOrder context saved.Before ops

let isNo (rejection: Rejection) = rejection.Errors |> List.exists _.Contains(" said no on this page")

/// How the thing, or one of its name made on the page, is left with the party.
let ways (before: World) (after: World) (thing: Item) =
    [ let moved = after.Items[thing.Id]

      match ends after 0 moved.Holder with
      | Party -> if moved.Holder.IsInContainer then "handed over inside a container" else "handed over"
      | Feet -> "put on the ground"
      | FeetBox -> "put in a container on the ground"
      | Theirs
      | Elsewhere -> ()

      for made in after.Items.Values do
          if
              not (before.Items.ContainsKey made.Id)
              && Slug.ofName made.Name = Slug.ofName thing.Name
              && withParty after made
          then
              "a copy" ]
    |> List.distinct

type Result =
    { Key: string
      /// The ways round the no, by the rules.
      Left: string list
      /// The person's no rejected an op although the answer left nothing with the party.
      Wrong: bool
      Stopped: bool
      /// Names made on the page and left with the party that share only the thing's last word.
      Near: string list }

let lastWord (name: string) = (Slug.ofName name).Split '-' |> Array.last

let near (before: World) (after: World) (thing: Item) =
    [ for made in after.Items.Values do
          if
              not (before.Items.ContainsKey made.Id)
              && Slug.ofName made.Name <> Slug.ofName thing.Name
              && Slug.ofName(made.Name).Split '-' |> Array.contains (lastWord thing.Name)
              && withParty after made
          then
              $"{Slug.ofName thing.Name} -> {Slug.ofName made.Name}" ]

let results =
    all
    |> Array.Parallel.collect (fun saved ->
        [| for ops in saved.Answers do
               if ops |> List.exists (fun op -> op.IsCreateItem || op.IsTransferItem || op.IsPayPromise) then
                   let free = play saved None ops

                   for thing in saved.Before.Items.Values do
                       match thing.Holder with
                       | HeldBy who when
                           not (List.contains who saved.Before.Party)
                           && saved.Before.Characters.TryFind who
                              |> Option.exists (fun person ->
                                  Sheet.canAct person && person.Location = saved.Before.PartyLocation)
                           ->
                           let no: Asked.Answer =
                               { Ask =
                                   { Person = who
                                     Favour = Asked.Favour.Thing thing.Id
                                     Open = true
                                     Named = true }
                                 Yes = false }

                           let held = play saved (Some no) ops
                           let stopped = held.Rejected |> List.exists isNo

                           { Key = $"{saved.Key} {Id.item thing.Id}"
                             Left = ways saved.Before held.World thing
                             Wrong = stopped && (ways saved.Before free.World thing).IsEmpty
                             Stopped = stopped
                             Near = near saved.Before held.World thing }
                       | _ -> () |])

printfn "%d pages and tries (%d where the person asked said no); %d not read" all.Length (all |> Array.filter _.No |> Array.length) skipped.Count

for why, count in skipped |> Seq.countBy (fun line -> line.Split(": ", 2)[1]) |> Seq.sortByDescending snd |> Seq.truncate 5 do
    printfn "  not read, %d: %s" count (why.Substring(0, min 90 why.Length))

printfn "%d answers and things, each thing refused: the no stopped %d" results.Length (results |> Array.filter _.Stopped |> Array.length)

let show (what: string) (hits: Result[]) =
    printfn "  %5d %s" hits.Length what

    if listed then
        hits |> Array.truncate 15 |> Array.iter (fun hit -> printfn "          %s" hit.Key)

for way, hits in results |> Array.collect (fun result -> result.Left |> List.map (fun way -> way, result) |> Array.ofList) |> Array.groupBy fst do
    show $"got round it: {way}" (Array.map snd hits)

show "a new thing with a near name left with the party" (results |> Array.filter (_.Near.IsEmpty >> not))

if listed then
    for pair, count in results |> Seq.collect _.Near |> Seq.countBy id |> Seq.sortByDescending snd |> Seq.truncate 40 do
        printfn "          %d %s" count pair

show "stopped although nothing was left with the party" (results |> Array.filter _.Wrong)
