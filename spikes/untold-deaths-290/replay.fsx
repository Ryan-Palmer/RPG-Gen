/// #290 marks 1 to 3. Run once per arm, each against its own build (F# Interactive reads the DLLs given with -r):
///   bash spikes/untold-deaths-290/replay.sh head|new requests          (no model)
///   bash I:/Repos/RPGGen/.run/gpu.sh 290 bash spikes/untold-deaths-290/replay.sh head|new play
/// `requests` writes every request this build would make; `play` tells each death page again and plays the page after it.
/// In the new arm the death page carries its new summary and beat, as a story played with the change would.
/// Output: .run/deaths-290/<arm>/.
open System
open System.IO
open System.Net.Http
open System.Reflection
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let arm, part = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let root = @"I:\Repos\RPGGen\evals\runs"
let output = Directory.CreateDirectory(Path.Combine(".run", "deaths-290", arm)).FullName
let deadIn (world: World) id = world.Characters.TryFind id |> Option.exists (fun who -> who.Life = Dead)

type Case =
    { Story: string
      Header: StoryHeader
      Earlier: Page list
      Page: Page // as this arm would have stored it
      Before: World
      After: World
      Died: string list
      Next: Page option }

let storyPages =
    let cache = Collections.Generic.Dictionary<string, Page list>()

    fun (story: string) (run: string) scenario seed ->
        match cache.TryGetValue story with
        | true, pages -> pages
        | _ ->
            let pages =
                File.ReadAllLines(Path.Combine(root, run, "pages.jsonl"))
                |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
                |> Array.filter (fun line -> line.Scenario = scenario && line.Seed = seed)
                |> Array.map _.Page
                |> Array.sortBy _.Number
                |> Array.toList

            cache[story] <- pages
            pages

let headerOf (run: string) scenario seed (pages: Page list) : StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = $"{scenario}-s{seed}"
      Title = (Evolve.ofPages pages).Bible.Title
      Seed = Rng.scenarioSeed scenario seed
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty =
        (if run.Contains "154-gentle" then Some StoryDifficulty.Gentle
         elif run.Contains "154-normal" then Some StoryDifficulty.Normal
         else None)
      Follows = None }

/// The page as this arm stores it. Earlier deaths' pages are patched too: a story played with the change has them all.
let stored (before: World) (after: World) (page: Page) =
    let died = after.Party |> List.filter (fun id -> deadIn after id && not (deadIn before id)) |> List.map (fun id -> after.Characters[id].Name)
    let add (text: string) = String.concat " " (text :: (died |> List.map (fun name -> $"{name} is dead.")))
    died, (if arm = "new" && not died.IsEmpty then { page with Beat = add page.Beat; Summary = add page.Summary } else page)

let caseOf (story: string) (number: int) =
    let run, name = let parts = story.Split '/' in parts[0], parts[1]
    let cut = name.LastIndexOf "-s"
    let scenario, seed = name[.. cut - 1], int name[cut + 2 ..]
    let raw = storyPages story run scenario seed

    let pages, _ =
        (([], Evolve.empty), raw)
        ||> List.fold (fun (kept, world) page ->
            let after = Evolve.fold world (Evolve.pageEvents page)
            kept @ [ snd (stored world after page) ], after)

    let earlier = pages |> List.filter (fun page -> page.Number < number)
    let page = pages |> List.find (fun page -> page.Number = number)
    let before = Evolve.ofPages earlier
    let after = Evolve.fold before (Evolve.pageEvents page)

    { Story = story
      Header = headerOf run scenario seed raw
      Earlier = earlier
      Page = page
      Before = before
      After = after
      Died = fst (stored before after page)
      Next = raw |> List.tryFind (fun next -> next.Number = number + 1) }

let frozen =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "frozen.tsv"))
    |> Array.skip 1
    |> Array.toList
    |> List.map (fun line -> let cells = line.Split '\t' in cells[0], int cells[1], cells[4] = "True")

/// A private function of the pipeline.
let pipeline (name: string) =
    match typeof<Shared.TurnEvent>.Assembly.GetType "RPGGen.Engine.Pipeline" |> Option.ofObj with
    | Some found -> found.GetMethod(name, BindingFlags.NonPublic ||| BindingFlags.Static) |> Option.ofObj |> Option.get
    | None -> failwith "no pipeline"

/// The Narrator's request, by the pipeline's own function (private, so by reflection).
let narrationRequest =
    let method = pipeline "narrationRequest"

    fun (case: Case) ->
        let page = case.Page
        let orders = page.Actions |> List.filter (fun action -> List.contains action.Actor case.Before.Party)

        let play =
            page.Round
            |> Option.bind (fun _ ->
                let last = case.Earlier |> List.tryLast |> Option.filter _.Round.IsSome |> Option.map _.Actions |> Option.defaultValue []

                let foes =
                    if case.Before.Combat.IsSome then []
                    else Combat.partyAttacks case.Header.Seed page.Number case.Before orders |> Combat.startingFoes case.Before

                Combat.playRoundWith case.Header.Difficulty case.Header.Seed page.Number case.Before foes last orders)

        let said = match play with Some _ -> Commands.roundSaid case.Before page.Actions | None -> page.Input

        let resolution: Resolution =
            { Beat = page.Beat
              Time = Moments 6
              Ops = []
              Illustration = page.Shot |> Option.defaultValue { Shot = ""; Mood = "" }
              Summary = page.Summary }

        method.Invoke(null, [| case.Before; case.After; case.Earlier; said; resolution; page.Events; play |]) |> string

let save (name: string) (lines: string list) = File.WriteAllLines(Path.Combine(output, name), lines)
let cases = frozen |> List.map (fun (story, number, follows) -> caseOf story number, follows)

/// What the next page's Interpreter and Resolver read of the story: the two slices, on the page's own state.
let nextSlices (case: Case) =
    let pages = case.Earlier @ [ case.Page ]
    let world = Evolve.ofPages pages
    (Interpret.view world pages).Slice, Slice.stateSlice world pages

match part with
| "requests" ->
    save
        "requests.jsonl"
        [ for case, _ in cases do
              let interpreter, resolver = nextSlices case

              Json.serialize
                  {| Case = $"{case.Story} p{case.Page.Number}"
                     Died = case.Died
                     Narrator = narrationRequest case
                     Interpreter = interpreter
                     Resolver = resolver |} ]

    // Pages of the same stories on which every member is up, before and after: nothing may move there.
    save
        "quiet.jsonl"
        [ for story, number, _ in frozen |> List.distinctBy (fun (story, _, _) -> story) do
              let case = caseOf story number

              for page in case.Earlier |> List.filter (fun page -> page.Number > 0) do
                  let quiet = caseOf story page.Number
                  let up (world: World) = world.Party |> List.forall (fun id -> world.Characters[id].Life = Alive)

                  if up quiet.Before && up quiet.After then
                      let interpreter, resolver = nextSlices quiet

                      Json.serialize
                          {| Case = $"{story} p{page.Number}"
                             Narrator = narrationRequest quiet
                             Interpreter = interpreter
                             Resolver = resolver |} ]
| "play" ->
    let work =
        task {
            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults
            let! mode = ModelGuard.detect "before the run"
            printfn $"{arm}: mode {ModelGuard.modeName mode}, {cases.Length} death pages"
            let narrate = pipeline "narrate"
            let ignored (_: Shared.TurnEvent) = ()

            for case, follows in cases do
                do! ModelGuard.ensure (ModelGuard.live mode) $"at {case.Story} p{case.Page.Number}"
                let name = $"{case.Story} p{case.Page.Number}"

                let! told =
                    narrate.Invoke(null, [| engine; narrationRequest case; ignored; CancellationToken.None |])
                    |> unbox<Task<Result<string * Llm.CallRecord option, string>>>

                let telling =
                    match told with
                    | Ok(text, _) -> text
                    | Error error -> $"ERROR {error}"

                Json.serialize {| Case = name; Round = case.Page.Round.IsSome; Died = case.Died; Text = telling |}
                |> fun line -> File.AppendAllText(Path.Combine(output, "told.jsonl"), line + "\n")

                match case.Next with
                | Some next when follows ->
                    let! page = Pipeline.turn engine case.Header (case.Earlier @ [ case.Page ]) next.Input ignored CancellationToken.None

                    let line =
                        match page with
                        | Ok page ->
                            {| Case = name
                               Died = case.Died
                               Input = next.Input
                               Error = ""
                               Beat = page.Beat
                               Summary = page.Summary
                               Text = page.Narration |}
                        | Error error -> {| Case = name; Died = case.Died; Input = next.Input; Error = error; Beat = ""; Summary = ""; Text = "" |}

                    File.AppendAllText(Path.Combine(output, "next.jsonl"), Json.serialize line + "\n")
                | _ -> ()

                printfn "%s %s" (DateTime.Now.ToString "HH:mm:ss") name
        }

    work.GetAwaiter().GetResult()
| other -> failwith $"unknown part '{other}'"
