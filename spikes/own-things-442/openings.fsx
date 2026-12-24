// #442, check 4: 20 fight openings with an ordinary person among the foes, played once as whole turns.
//   ... openings.fsx draw <runs> <since> <openings.tsv>           no model: saved round-1 pages, the pages before the fight as they are
//   ... openings.fsx play <runs> <openings.tsv> <out.jsonl>       NEEDS THE GPU (eval mode)
#load "../harmless-clubs-429/people.fsx"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "openings.fsx")) |> Array.tail

let order (text: string) =
    System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("442" + text)) |> Convert.ToHexString

/// The commoners a page brought into a fight.
let entered (world: World) (page: Page) =
    page.Events
    |> List.collect (function
        | FightBegan fight -> fight.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.map _.Id
        | _ -> [])
    |> List.filter (fun id -> world.Characters.TryFind id |> Option.exists (fun one -> one.StatBlock = Some "commoner"))

/// Saved stories hold the old Club: it is taken away with its events, so the people are as the new build makes them.
let clubless (page: Page) =
    let isClub (item: Item) = item.Name = "Club" && item.Description = ""

    let clubs =
        page.Events |> List.choose (function ItemCreated item when isClub item -> Some item.Id | _ -> None) |> Set.ofList

    clubs,
    fun (gone: Set<ItemId>) ->
        { page with
            Events =
                page.Events
                |> List.filter (function
                    | ItemCreated item -> not (gone.Contains item.Id)
                    | Equipped(_, id)
                    | Unequipped(_, id)
                    | ItemTransferred(id, _)
                    | ItemDestroyed(id, _) -> not (gone.Contains id)
                    | _ -> true) }

let withoutClubs (pages: Page list) =
    let gone = pages |> List.map (clubless >> fst) |> Set.unionMany
    pages |> List.map (fun page -> (clubless page |> snd) gone)

let wholeOf (story: StoryJudge.Story) =
    story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd

match List.ofArray args with
| [ "draw"; runs; since; out ] ->
    let found =
        [ for folder in Directory.GetDirectories runs |> Array.sort do
              let run = Path.GetFileName folder

              if run >= since then
                  for story in People.readRun runs run do
                      let whole = wholeOf story
                      let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                      for index, page in List.indexed whole do
                          let before = worlds[index]
                          // Only a fight the party's own line opens: its foes are here before the page, so play meets them again.
                          let foes = entered before page

                          if index > 0 && before.Combat.IsNone && not foes.IsEmpty && page.Input.Trim() <> "" && not (page.Input.StartsWith "/") then
                              (run, story.Scenario, story.Seed, page.Number), before.Characters[foes.Head].Name, page.Input ]

    let different =
        found |> List.sortBy (fun (where, _, _) -> order $"{where}") |> List.distinctBy (fun (_, _, input) -> input)

    // 20: first one for each person, then other lines with the same people.
    let first = different |> List.distinctBy (fun (_, name, _) -> name)
    let taken = first @ (different |> List.except first) |> List.truncate 20

    printfn "%d openings, %d different lines, %d different people, %d taken" found.Length different.Length first.Length taken.Length
    File.WriteAllLines(out, [ for (run, scenario, seed, number), _, _ in taken -> $"{run}\t{scenario}\t{seed}\t{number}" ])
| [ "play"; runs; openings; out ] ->
    let http = Cassette.httpClient Cassette.Live
    let engine = Shared.create http Llm.defaults
    let mode = (ModelGuard.detect "before the replay").Result

    for line in File.ReadAllLines openings do
        let row = line.Split '\t'
        let run, scenario, seed, number = row[0], row[1], int row[2], int row[3]
        let story = People.readRun runs run |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed)
        let earlier, input = withoutClubs (List.take number story.Pages), story.Pages[number].Input
        let key = $"{run}/{scenario}/{seed}/{number}"

        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = key
              Title = "A tale"
              Seed = Rng.scenarioSeed key 1
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }

        let clock = Diagnostics.Stopwatch.StartNew()

        let played =
            try
                (Pipeline.turn engine header earlier input ignore CancellationToken.None).Result
            with error ->
                Error error.Message

        let before = Evolve.ofPages earlier

        let row =
            match played with
            | Error error -> {| Key = key; Input = input; Error = error; Fight = false; People = []; Holding = []; Narration = "" |}
            | Ok page ->
                let after = Evolve.fold before page.Events

                {| Key = key
                   Input = input
                   Error = ""
                   Fight = page.Events |> List.exists _.IsFightBegan
                   People =
                    [ for event in page.Events do
                          match event with
                          | TookUp(who, OwnThing.Thing id) -> after.Characters[who].Name, after.Items[id].Name
                          | TookUp(who, OwnThing.BareHands) -> after.Characters[who].Name, "Bare Hands"
                          | _ -> () ]
                   Holding = [ for item in after.Items.Values do if item.Name = "Club" then item.Name ]
                   Narration = page.Narration |}

        File.AppendAllText(out, Json.serialize row + "\n")
        printfn "%s %.1f s %s" key clock.Elapsed.TotalSeconds row.Error

    printfn "done %A" mode
| _ -> printfn "see the top of this file"
