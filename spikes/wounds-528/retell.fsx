// #528: saved pages with a badly hurt hero, each told again by the Narrator from its own beat, with the note and without.
//   dotnet fsi spikes/wounds-528/retell.fsx draw                     (no model: writes draw.json from the readers' first answers)
//   dotnet fsi spikes/wounds-528/retell.fsx draw-2                   (no model: writes draw-2.json; asks <set> shows each note's way and place)
//   dotnet fsi spikes/wounds-528/retell.fsx stories                  (no model: writes evals/scenarios/wounds; stories-2: the next four)
//   dotnet fsi spikes/wounds-528/retell.fsx dry <tune|gate>          (no model: every page rebuilt, one request shown)
//   dotnet fsi spikes/wounds-528/retell.fsx play <tune|gate|gate-2> <name>  (through the GPU queue; pages to .run/528/<name>)
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "../same-images-381/common.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Common

let runs = "I:/Repos/RPGGen/evals/runs"
let work = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "../../.run/528"))
let drawFile = Path.Combine(__SOURCE_DIRECTORY__, "draw.json")
let secondFile = Path.Combine(__SOURCE_DIRECTORY__, "draw-2.json")

type Item =
    { Set: string
      Kind: string // "later" or "first" after the blow
      Run: string
      Story: string
      Number: int
      Hero: string }

// ---------- the saved page ----------

let key (root: JsonElement) =
    [ "Scenario"; "Key"; "Seed"; "Repeat" ]
    |> List.map (fun name ->
        match root.TryGetProperty name with
        | true, value -> string value
        | _ -> "")
    |> String.concat "/"

let story (run: string) (name: string) =
    File.ReadLines $"{runs}/{run}/pages.jsonl"
    |> Seq.filter _.Contains("\"Page\":{")
    |> Seq.choose (fun line ->
        let root = (JsonDocument.Parse line).RootElement

        if key root = name then
            Json.deserialize<Page>((root.GetProperty "Page").GetRawText()) |> Result.toOption
        else
            None)
    |> Seq.sortBy _.Number
    |> Seq.toList

let turn (item: Item) =
    let pages = story item.Run item.Story |> List.truncate (item.Number + 1)
    let before = pages |> List.truncate item.Number |> Evolve.ofPages
    let page = List.last pages

    { Source =
        { Code = item.Story
          Group = ""
          Run = item.Run
          Scenario = item.Story
          Seed = 0
          Pages = pages.Length }
      Number = item.Number
      Page = page
      Previous = List.truncate item.Number pages
      Before = before
      After = Evolve.fold before page.Events }

let heroNamed (name: string) (world: World) =
    world.Party |> List.map (fun who -> world.Characters[who]) |> List.find (fun hero -> hero.Name = name)

let heroOf (item: Item) (world: World) = heroNamed item.Hero world

/// Whether the page itself would let the note stand: the hero can act, and is neither hurt nor healed on it.
let stands (item: Item) =
    let turn = turn item
    let hero = heroOf item turn.After

    Sheet.canAct hero
    && turn.Page.Beat <> ""
    && turn.Page.Events
       |> List.forall (function
           | Damaged(who, _, _, _, _)
           | Healed(who, _, _)
           | LifeChanged(who, _) -> who <> hero.Id
           | _ -> true)

// ---------- the draw ----------

let draw () =
    let asks file =
        File.ReadLines $"{work}/{file}"
        |> Seq.map _.Split('\t')
        |> Seq.map (fun row -> row[0], row[2] = "yes")
        |> Map.ofSeq

    let readerA, readerB = asks "reader-A.tsv", asks "reader-B.tsv"
    let random = Random 5280

    let pool =
        [ for row in (JsonDocument.Parse(File.ReadAllText $"{work}/truth.json")).RootElement.EnumerateArray() do
              let id = string (row.GetProperty("Id").GetString())
              let case = row.GetProperty "Case"
              let text (name: string) = string (case.GetProperty(name).GetString())
              let since = case.GetProperty("Since").GetInt32()

              if row.GetProperty("Bad").GetBoolean() && not readerA[id] && not readerB[id] then
                  { Set = ""
                    Kind = (if since = 1 then "first" else "later")
                    Run = text "Run"
                    Story = text "Story"
                    Number = case.GetProperty("Number").GetInt32()
                    Hero = text "Hero" } ]
        |> List.filter stands
        |> List.toArray

    random.Shuffle pool

    let atMost count kind =
        pool
        |> Array.toList
        |> List.filter (fun item -> item.Kind = kind)
        |> List.groupBy (fun item -> item.Run, item.Story, item.Hero)
        |> List.collect (snd >> List.truncate count)
        // Back into the shuffled order, so that no stretch comes first.
        |> List.sortBy (fun item -> Array.IndexOf(pool, item))

    let later, first = atMost 3 "later", atMost 1 "first"
    printfn "fit: %d later, %d first" later.Length first.Length
    let named set items = items |> List.map (fun item -> { item with Set = set })

    let drawn =
        named "gate" (List.truncate 30 later)
        @ named "gate" (List.truncate 10 first)
        // Only 11 first pages fit, so the wording is tried mostly on later ones.
        @ named "tune" (later |> List.skip 30 |> List.truncate 11)
        @ named "tune" (first |> List.skip 10 |> List.truncate 1)

    File.WriteAllLines(drawFile, [ "["; drawn |> List.map (Json.serialize >> (+) "  ") |> String.concat ",\n"; "]" ])

    for group, some in drawn |> List.countBy (fun item -> item.Set, item.Kind) do
        printfn "%A %d" group some

// ---------- the second draw: 40 other pages ----------

/// The first draw used up most of the pages that readers had seen, so code reads the player's words here, over more runs.
let raised =
    Text.RegularExpressions.Regex(
        @"\b(wound|hurt|injur|bleed|blood|pain|heal|cure|tend|bandag|bind|potion|rest|sleep|recover|medicine|stabili[sz]|first aid|limp)",
        Text.RegularExpressions.RegexOptions.IgnoreCase
    )

let secondDraw () =
    let used = File.ReadAllText drawFile |> Json.deserialize<Item list> |> orFail
    let usedInputs = used |> List.map (fun item -> (turn item).Page.Input) |> Set.ofList

    let names =
        Directory.GetDirectories runs
        |> Array.map Path.GetFileName
        |> Array.filter (fun run ->
            run.CompareTo "20261215" > 0 && not (run.Contains "528") && File.Exists $"{runs}/{run}/pages.jsonl")

    let saved (line: string) =
        try
            let root = (JsonDocument.Parse line).RootElement

            Json.deserialize<Page>((root.GetProperty "Page").GetRawText())
            |> Result.toOption
            |> Option.map (fun page -> key root, page)
        with _ ->
            None

    let ofStory run (name, rows) =
        let pages =
            rows
            |> List.map snd
            |> List.sortBy (fun (page: Page) -> page.Number)
            |> List.indexed
            |> List.takeWhile (fun (index, page) -> page.Number = index)
            |> List.map snd

        let worlds =
            pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

        let step (since: Map<string, int>) (page: Page, world: World) =
            let off = page.Round.IsNone && page.Number > 0

            let bad =
                world.Party
                |> List.map (fun who -> world.Characters[who])
                |> List.filter (fun hero -> Sheet.canAct hero && hero.Hp.Current * 4 <= hero.Hp.Max)

            let next =
                bad
                |> List.map (fun hero ->
                    hero.Name, (since.TryFind hero.Name |> Option.defaultValue 0) + (if off then 1 else 0))
                |> Map.ofList

            let found =
                [ if off && not (raised.IsMatch page.Input) && not (usedInputs.Contains page.Input) then
                      for hero in bad ->
                          page.Input,
                          { Set = "gate-2"
                            Kind = (if next[hero.Name] = 1 then "first" else "later")
                            Run = run
                            Story = name
                            Number = page.Number
                            Hero = hero.Name } ]

            found, next

        List.zip pages worlds |> List.mapFold step Map.empty |> fst |> List.concat

    let pool =
        names
        |> Array.toList
        |> List.collect (fun run ->
            File.ReadLines $"{runs}/{run}/pages.jsonl"
            |> Seq.filter _.Contains("\"Page\":{")
            |> Seq.choose saved
            |> Seq.toList
            |> List.groupBy fst
            |> List.collect (ofStory run))
        // Each page of a story once, however many arms and replays hold it.
        |> List.distinctBy fst
        |> List.map snd
        |> List.filter stands
        |> List.toArray

    Random(5282).Shuffle pool
    printfn "%d fit" pool.Length

    let atMost count kind =
        pool
        |> Array.toList
        |> List.filter (fun item -> item.Kind = kind)
        |> List.groupBy (fun item -> item.Run, item.Story, item.Hero)
        |> List.collect (snd >> List.truncate count)
        |> List.sortBy (fun item -> Array.IndexOf(pool, item))

    let later, first = atMost 3 "later", atMost 1 "first"
    printfn "later %d, first %d" later.Length first.Length
    let first = List.truncate 10 first
    let drawn = List.truncate (40 - first.Length) later @ first
    File.WriteAllLines(secondFile, [ "["; drawn |> List.map (Json.serialize >> (+) "  ") |> String.concat ",\n"; "]" ])

    for kind, count in drawn |> List.countBy _.Kind do
        printfn "%s %d from %d stories" kind count (drawn |> List.filter (fun item -> item.Kind = kind) |> List.distinctBy (fun item -> item.Run, item.Story) |> List.length)

// ---------- the four stories played on (M6) ----------

/// Four saved stories, each from the page after which a hero is badly hurt and no fight goes on, as scenarios of `run`.
let stories (set: string) (skipped: int) =
    let out =
        Path.Combine(__SOURCE_DIRECTORY__, $"../../evals/scenarios/{set}")
        |> Directory.CreateDirectory
        |> _.FullName

    let starts =
        [ for row in (JsonDocument.Parse(File.ReadAllText $"{work}/truth.json")).RootElement.EnumerateArray() do
              let case = row.GetProperty "Case"
              let text (name: string) = string (case.GetProperty(name).GetString())

              if row.GetProperty("Bad").GetBoolean() && case.GetProperty("Since").GetInt32() = 1 then
                  let pages = story (text "Run") (text "Story")
                  let upTo number = pages |> List.truncate (number + 1)
                  let hero (world: World) = heroNamed (text "Hero") world

                  let touched (page: Page) =
                      let who = (hero (Evolve.ofPages (upTo page.Number))).Id

                      page.Events
                      |> List.exists (function
                          | Damaged(touched, _, _, _, _)
                          | Healed(touched, _, _)
                          | LifeChanged(touched, _) -> touched = who
                          | _ -> false)

                  match upTo (case.GetProperty("Number").GetInt32()) |> List.tryFindBack touched with
                  | Some page when page.Number > 0 ->
                      let after = Evolve.ofPages (upTo page.Number)
                      let hero = hero after

                      if after.Combat.IsNone && Sheet.canAct hero && hero.Hp.Current * 4 <= hero.Hp.Max then
                          text "Run", text "Story", page.Number, after.Bible.Title
                  | _ -> () ]
        |> List.distinct
        |> List.toArray

    Random(5286).Shuffle starts
    printfn "%d fit" starts.Length

    let openings = Map [ for KeyValue(name, opening) in Samples.scenarioOpenings.Remove "lone" -> opening.Bible.Title, name ]

    // Four different scenarios, so that the stories differ.
    for index, (run, name, page, title) in
        starts
        |> Array.toList
        |> List.distinctBy (fun (_, name, _, _) -> name.Split('/')[0])
        |> List.skip skipped
        |> List.truncate 4
        |> List.indexed do
        let parts = name.Split '/'
        printfn "%s %s %d" run name page

        let scenario =
            {| from =
                {| Run = run
                   Scenario = parts[0]
                   Seed = int parts[2]
                   Page = page |}
               opening = openings[title]
               persona = "cooperative"
               turns = 12 |}

        File.WriteAllText($"{out}/wound-{index + 1}.json", JsonSerializer.Serialize(scenario, JsonSerializerOptions(WriteIndented = true)) + "\n")

// ---------- the two requests ----------

let request (told: bool) (item: Item) (turn: Turn) =
    let parts = narratorParts turn

    Prompts.narrateUser parts.Slice parts.Said parts.Beat parts.Facts parts.Worn
    + parts.Unable
    + (if told then heroOf item turn.After |> Some |> Prompts.woundNote turn.Previous turn.After else "")

/// As `Pipeline.narrate`: a text at the cap or an empty one is no page.
let tell (agent: Llm.Agent) (words: string) =
    task {
        let! items = Llm.stream agent words CancellationToken.None |> TaskSeq.toListAsync

        let text =
            items
            |> List.choose (function
                | Llm.Delta(text, _) -> Some text
                | _ -> None)
            |> String.Concat
            |> _.Trim()

        let text =
            if text = "thought" || text.StartsWith "thought\n" then text.Substring(7).Trim() else text

        return if text = "" || items |> List.exists _.IsCapped then None else Some text
    }

let chosen set =
    [ drawFile; secondFile ]
    |> List.filter File.Exists
    |> List.collect (File.ReadAllText >> Json.deserialize<Item list> >> orFail)
    |> List.filter (fun item -> item.Set = set)
    |> List.map (fun item -> item, turn item)

/// The notes' places and ways, for a look before any run.
let asks set =
    for item, turn in chosen set do
        let hero = heroOf item turn.After
        printfn "%s %d %s: %A, %s" item.Run item.Number item.Hero (BadWounds.place turn.Previous turn.After hero) (BadWounds.way turn.Number hero)

let play set name =
    let out = Path.Combine(work, name) |> Directory.CreateDirectory |> _.FullName
    if File.Exists $"{out}/pages.jsonl" then failwith $"{name} has been asked"
    let mode = (ModelGuard.detect "before the pages").Result
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let agent = Llm.agent (Llm.chatClient http Llm.defaults) "narrator" Prompts.narrator 0.9f

    let rows =
        [ for item, turn in chosen set do
              for told in [ true; false ] do
                  let text = (tell agent (request told item turn)).Result

                  let row =
                      {| Told = told
                         Item = item
                         Player = turn.Page.Input
                         Beat = turn.Page.Beat
                         Text = Option.defaultValue "" text |}

                  File.AppendAllText($"{out}/pages.jsonl", Json.serialize row + "\n")
                  row ]

    // For the readers: shuffled, the arm only in the key.
    let mixed = List.toArray rows
    Random(set.Length + 528).Shuffle mixed
    let numbered = mixed |> Array.mapi (fun index row -> $"N{index + 1:D2}", row)

    File.WriteAllLines(
        $"{out}/packet.md",
        numbered
        |> Array.map (fun (id, row) ->
            $"## {id}\nHERO: {row.Item.Hero}\nPLAYER: {row.Player.Trim()}\nBEAT: {row.Beat.Trim()}\nPAGE: {row.Text}\n")
    )

    File.WriteAllLines(
        $"{out}/key.tsv",
        numbered
        |> Array.map (fun (id, row) -> $"{id}\t{row.Told}\t{row.Item.Kind}\t{row.Item.Run}/{row.Item.Story}/{row.Item.Number}")
    )

    printfn "%d pages, %d empty" rows.Length (rows |> List.filter (fun row -> row.Text = "") |> List.length)
    (ModelGuard.ensure (ModelGuard.live mode) "after the pages (the result is not valid)").Wait()

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "draw" ] -> draw ()
| [ "draw-2" ] -> secondDraw ()
| [ "asks"; set ] -> asks set
| [ "stories" ] -> stories "wounds" 0
| [ "stories-2" ] -> stories "wounds-2" 4
| [ "dry"; set ] ->
    let pages = chosen set
    let item, turn = pages.Head
    printfn "%d pages\n%s" pages.Length (request true item turn)
| [ "play"; set; name ] -> play set name
| other -> failwith $"unknown: {other}"
