// Head's plan prompt against this build's, turn about, on saved turns (docs/design/difficulty.md). Needs Gemma; through gpu.sh.
//   dotnet fsi spikes/difficulty/run.fsx <head prompt .txt> <lines> <a|b> <out.tsv> [minutes]
// Lines: number, set, hero, the story's pages up to the turn as JSON (tabs between). Writes no story text.
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let head, lines, set, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], fsi.CommandLineArgs[4]
let minutes = if fsi.CommandLineArgs.Length > 5 then float fsi.CommandLineArgs[5] else 14.0
let http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
let engine = Shared.create http Llm.defaults

let withPrompt (prompt: string) =
    { engine with Interpreter = Llm.agent (Llm.chatClient http Llm.defaults) "interpreter" prompt 0.2f }

let arms = [ "head", withPrompt ((File.ReadAllText head).Replace("\r\n", "\n")); "new", withPrompt (Prompts.interpreter.Replace("\r\n", "\n")) ]

let rows =
    File.ReadAllLines lines
    |> Array.map (_.Split('\t', 4))
    |> Array.filter (fun cells -> cells[1] = set)
    |> Array.sortBy (fun cells -> int cells[0])

/// How the hero of the line rolls: each check's difficulty, a contest, a save, or anything else by its kind.
let rolls (hero: CharacterId) (actions: PlannedAction list) =
    actions
    |> List.filter (fun action -> action.Actor = hero)
    |> List.map (fun action ->
        match action.Kind with
        | Check(_, SavingThrow _, pick, _, _) -> $"save {Rules.dc pick}"
        | Check(_, _, pick, advantage, _) -> $"check {Rules.dc pick} {advantage}"
        | Contest _ -> "contest"
        | kind -> (string kind).Split([| ' '; '\n' |])[0])
    |> String.concat "; "

let clock = Diagnostics.Stopwatch.StartNew()
let writer = new StreamWriter(out, AutoFlush = true)
writer.WriteLine "line\trepeat\tarm\trolls\tseconds"

for repeat in 1..2 do
    for index, cells in Array.indexed rows do
        if clock.Elapsed.TotalMinutes < minutes then
            match Json.deserialize<Page list> cells[3] with
            | Error error -> eprintfn $"{cells[0]}: {error}"
            | Ok pages ->
                let before = List.take (pages.Length - 1) pages
                let world = Evolve.ofPages before
                let input = (List.last pages).Input

                // Turn about, so that neither arm always has the warm cache.
                for name, arm in (if (index + repeat) % 2 = 0 then arms else List.rev arms) do
                    let started = clock.Elapsed.TotalSeconds

                    let told =
                        try
                            let result, _, _ =
                                (Interpret.interpret arm world (Interpret.view world before) input CancellationToken.None).Result

                            match result with
                            | Ok(actions, _) -> rolls (CharacterId cells[2]) actions
                            | Error error -> $"ERROR {error}"
                        with error ->
                            $"ERROR {error.GetBaseException().Message}"

                    writer.WriteLine $"{cells[0]}\t{repeat}\t{name}\t{told}\t%.1f{clock.Elapsed.TotalSeconds - started}"

writer.Close()
printfn $"%.1f{clock.Elapsed.TotalMinutes} minutes"
