// #486's five-page run (docs/design/clues-heal.md section 5): one written world played by the ordinary cooperative player-bot.
// Compiles against this branch and against v2, so both arms play the same script. Needs Gemma in eval mode.
//   bash spikes/lead-486/five.sh <build folder> five-play.fsx <worlds.json> <id> <pages> <out folder>
#load "../act-journey/openings.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Openings

let private worlds, private id, private limit, private folder =
    match fsi.CommandLineArgs |> Array.skip 1 with
    | [| worlds; id; limit; folder |] -> worlds, id, int limit, folder
    | _ -> failwith "<worlds.json> <id> <pages> <out folder>"

let private none = CancellationToken.None

let private play () =
    task {
        let opening =
            JsonDocument.Parse(File.ReadAllText worlds).RootElement.EnumerateArray()
            |> Seq.map written
            |> Seq.find (fun (held, _) -> held = id)
            |> snd

        use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = true }

        let telling: Runner.Telling =
            { Engine = engine
              Header =
                { LogVersion = Store.currentLogVersion
                  Id = id
                  Title = opening.Bible.Title
                  Seed = Rng.scenarioSeed id 1
                  Created = DateTimeOffset.UnixEpoch
                  Parent = None
                  Style = None
                  Difficulty = None
                  Follows = None }
              Log = fun page line -> printfn "%s p%d %s" id page line }

        let bot =
            Llm.agent (Llm.chatClient http engine.Settings) "playerbot" (EvalPrompts.playerBot EvalPrompts.Cooperative) 0.9f

        let save (pages: Page list) =
            File.WriteAllText(Path.Combine(folder, $"{id}.json"), Json.serialize pages)

        // One line of the player-bot and its page. A lost connection is one failure, as in the story runner.
        let turn (pages: Page list) =
            task {
                try
                    let! move, _, _ =
                        Llm.runJson<Schema.PlayerMove> bot "playermove" Schema.playerMove (Runner.botPrompt pages) none

                    match move with
                    | Ok move when move.Input.Trim() <> "" ->
                        let! next, _ = Runner.playInput telling pages (move.Input.Trim())
                        return next
                    | Ok _ -> return Error "the player-bot wrote nothing"
                    | Error error -> return Error error
                with error ->
                    return Error $"transport: {error.Message}"
            }

        // Three failures end a story; it then counts as failed.
        let rec go (pages: Page list) failures =
            task {
                save pages

                if pages.Length <= limit && failures < 3 then
                    let! next = turn pages

                    match next with
                    | Ok next -> return! go next failures
                    | Error error ->
                        printfn "%s FAILED: %s" id error
                        return! go pages (failures + 1)
            }

        match! Runner.withRetry (fun () -> Pipeline.opening engine opening ignore none) with
        | Error error, _ -> printfn "%s OPENING FAILED: %s" id error
        | Ok first, _ ->
            let! begun = Runner.plotted telling [ first ]
            do! go begun 0
    }

Directory.CreateDirectory folder |> ignore
play().GetAwaiter().GetResult()
