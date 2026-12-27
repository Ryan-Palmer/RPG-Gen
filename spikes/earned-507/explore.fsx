// Part 2 (#507, docs/design/earned-told-measure.md): four more turns from the page on which a truth was earned, played as
// `run` plays a story, by a player who explores and never asks anybody.
//   dotnet fsi <folder>/explore.fsx <head|new> <moments.jsonl> <first> <last> <out.jsonl>     (Gemma, through gpu.sh)
// Copy this file into a folder that holds the arm's build in `bin` and a `refs.fsx` that points to it.
#load "refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Moment = { Id: string; Story: string; Truth: string; Company: int; Pages: Page list }

let turns = 4
let arm, first, last, out = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[3], int fsi.CommandLineArgs[4], fsi.CommandLineArgs[5]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

/// The player-bot's words of `run`, with a style of its own: it is no persona of the Eval, so both builds stay as they are.
let explorer =
    """You play the party in a D&D storybook game: you write what the party does next, as a reader would type it.
You see only what the players know. Write one or two short sentences in plain words, naming who acts when it
matters. Say only what the party tries; never say how it turns out and never describe the world.
Play a party that explores and never asks. Go to places, look at things, climb, open, carry, trade, help, rest and
travel. You may greet people, tell them something, help them or work beside them, but never put a question to anybody and
never press anybody to talk or explain. Keep moving; do not repeat what the party has just done."""

let bot = Llm.agent (Llm.chatClient engine.Http engine.Settings) "playerbot" explorer 0.9f

let say (pages: Page list) =
    task {
        let! move, _, _ =
            Llm.runJson<Schema.PlayerMove> bot "playermove" Schema.playerMove (Runner.botPrompt pages) CancellationToken.None

        return
            match move with
            | Ok move when move.Input.Trim() <> "" -> move.Input.Trim()
            | _ -> "We go on and look around."
    }

let clock = Diagnostics.Stopwatch.StartNew()

for line in File.ReadAllLines fsi.CommandLineArgs[2] |> Array.skip (first - 1) |> Array.truncate (last - first + 1) do
    let moment = Json.deserialize<Moment> line |> Result.defaultWith failwith

    let telling: Runner.Telling =
        { Engine = engine
          Header =
            { LogVersion = 1
              Id = moment.Id
              Title = "The Story"
              Seed = 5072UL + uint64 moment.Pages.Length
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }
          Log = fun page text -> printfn "%s p%d %s" moment.Id page text }

    let rec play (left: int) (pages: Page list) =
        task {
            if left = 0 then
                return pages, ""
            else
                let! input = say pages
                let! played, _ = Runner.playInput telling pages input

                match played with
                | Ok pages -> return! play (left - 1) pages
                | Error error -> return pages, string error
        }

    let pages, failed =
        try
            (play turns moment.Pages).Result
        with error ->
            moment.Pages, string error

    let more = pages |> List.skip moment.Pages.Length

    File.AppendAllText(
        out,
        Json.serialize {| Id = moment.Id; Arm = arm; Truth = moment.Truth; Company = moment.Company; Failed = failed; Pages = more |}
        + "\n"
    )

    printfn $"{moment.Id}: {more.Length} pages, {clock.Elapsed.TotalMinutes:F1} minutes"
