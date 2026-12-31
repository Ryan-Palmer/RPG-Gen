// Which answers end a quest by code, with no quest question (`QuestPaid.isDone`, #587)? On the pages of the reeve's hall, and in saved story play.
// No model. Run from the root of the checkout, for the scenes: dotnet fsi --use:<refs> spikes/ends-582/bypass.fsx
open System.IO
open System.Text.Json
open RPGGen.Core

let runs = "I:/Repos/RPGGen/evals/runs"
let options = RPGGen.Engine.Json.options

let ends (world: World) (ops: Op list) =
    let filled = Payments.fill world ops

    filled
    |> List.choose (function
        | CompleteQuest(id, _) when not (World.isJob world id) -> World.tryQuest id world
        | _ -> None)
    |> List.map (fun quest -> quest, QuestPaid.isDone world filled quest)

// 1. The two lines, with the ops of their own pages.
for file in [ "head"; "again" ] do
    for line in File.ReadLines $"{runs}/20261230-224500-beat-after-log/{file}.jsonl" do
        use json = JsonDocument.Parse line
        let row = json.RootElement
        let text (name: string) = match row.TryGetProperty name with | true, value -> value.ToString() | _ -> ""

        if line.Contains "what she makes of the reeve" || line.Contains "old tax rolls" then
            let page = (match row.TryGetProperty "Page" with | true, page -> page | _ -> row).Deserialize<Page> options
            let world = Evolve.ofPages [ (RPGGen.Eval.MechanicsScenes.scene "ex-hall").Page ]

            printfn "%s | %s | %A" file page.Input (ends world page.Requested |> List.map (fun (quest, isDone) -> quest.Title, isDone))

// 2. Scenes where a promise and its proof stand ready.
for name in RPGGen.Eval.MechanicsScenes.names.Value do
    let world = Evolve.ofPages [ (RPGGen.Eval.MechanicsScenes.scene name).Page ]

    for promise in Promises.opened world do
        let whole = [ PayPromise(promise.Id, world.Party.Head, promise.Amount, []) ]

        for quest in world.Quests.Values do
            if quest.Status = QuestStatus.Active && QuestPaid.isDone world whole quest then
                printfn "scene %s: %s" name quest.Title

// 3. Story play since 17 December.
let turns =
    Directory.GetDirectories runs
    |> Array.filter (fun run ->
        let name = Path.GetFileName run
        name >= "20261217" && not (name.Contains "known") && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match RPGGen.Eval.StoryJudge.readStories run with
            | Ok found -> [| for story in found -> Path.GetFileName run, List.ofSeq story.Pages |]
            | Error _ -> [||]
        with _ -> [||])
    |> Array.filter (fun (_, pages) -> not pages.IsEmpty && pages.Head.Number = 0)
    |> Array.sortByDescending (fun (_, pages) -> pages.Length)
    |> Array.distinctBy (fun (_, pages) -> pages |> List.truncate 3 |> List.map _.Narration)
    |> Array.Parallel.collect (fun (run, pages) ->
        try
            pages
            |> List.pairwise
            |> List.mapFold (fun world (before, page) ->
                let world = match world with None -> Evolve.ofPages [ before ] | Some world -> world
                (run, world, page), Some(Evolve.fold world (Evolve.pageEvents page))) None
            |> fst
            |> Array.ofList
        with _ -> [||])

let isPaid (page: Page) = page.Events |> List.exists _.IsPromisePaid
let isEnded (page: Page) = page.Events |> List.exists _.IsQuestEnded
printfn "story turns %d; a promise paid on %d; a quest ended on %d" turns.Length (turns |> Array.filter (fun (_, _, page) -> isPaid page) |> _.Length) (turns |> Array.filter (fun (_, _, page) -> isEnded page) |> _.Length)

for run, world, page in turns do
    for quest, isDone in ends world page.Requested do
        if isDone then printfn "BYPASS | %s | %s | %s" run quest.Title page.Input

    if isPaid page then
        printfn "PAID | %s | ended %b | %s | %s" run (isEnded page) page.Input page.Summary

// 4. How often a reward stands ready: owed, the proof in the pack, and the one who owes it here.
let isReady (world: World) =
    Promises.opened world
    |> List.exists (fun promise ->
        world.Characters.TryFind promise.From
        |> Option.exists (fun person ->
            person.Location = world.PartyLocation
            && person.Life = Alive
            && world.Quests.Values
               |> Seq.exists (fun quest ->
                   quest.Status = QuestStatus.Active
                   && QuestPaid.isDone world [ PayPromise(promise.Id, world.Party.Head, promise.Amount, []) ] quest)))

let ready = turns |> Array.filter (fun (_, world, page) -> page.Round.IsNone && isReady world)
let isRolled (page: Page) = page.Rolls |> List.exists _.IsChecked

printfn "READY turns %d in %d runs; a check rolled on %d; paid on %d" ready.Length (ready |> Array.distinctBy (fun (run, _, _) -> run)).Length (ready |> Array.filter (fun (_, _, page) -> isRolled page)).Length (ready |> Array.filter (fun (_, _, page) -> isPaid page)).Length

for run, _, page in ready do
    printfn "R | %s | rolled %b paid %b | %s" run (isRolled page) (isPaid page) page.Input
