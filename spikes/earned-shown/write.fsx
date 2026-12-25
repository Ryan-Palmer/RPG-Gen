// #380 step P: the proofs, written by the app's own step (Engine/Steps/ProofStep.fs). Needs Gemma.
//   dotnet fsi spikes/earned-shown/write.fsx <smoke|a|b> <out.jsonl> <from> <to>
//   dotnet fsi spikes/earned-shown/write.fsx check      no model: the first request, and that each set can be read
#load "../refs.fsx"

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core.Proofs
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1

let starts set =
    [ for held in
          JsonDocument
              .Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, $"{set}.json")))
              .RootElement.EnumerateArray() do
          let start = held.GetProperty "Start"
          let text (name: string) = string (start.GetProperty(name).GetString())
          let texts (name: string) = [ for item in start.GetProperty(name).EnumerateArray() -> string (item.GetString()) ]

          string (held.GetProperty("Id").GetString()),
          { Truth = text "Truth"
            Clues = texts "Clues"
            Genre = text "Genre"
            Tone = text "Tone"
            Place = text "Place"
            Things = texts "Things"
            Heroes = texts "Heroes"
            Here = texts "Here"
            Away = texts "Away"
            Input = text "Input"
            Narration = text "Narration" } ]

if args[0] = "check" then
    for set in [ "smoke"; "a"; "b" ] do
        printfn $"{set}: {(starts set).Length}"

    printfn $"""{ProofPrompts.user (starts "smoke" |> List.head |> snd) None}"""
else
    let settings = Llm.defaults
    let http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let calls = ProofStep.calls (Shared.create http settings) (ProofStep.agent (Llm.chatClient http settings))

    for id, moment in starts args[0] |> List.skip (int args[2]) |> List.truncate (int args[3] - int args[2]) do
        let clock = Stopwatch.StartNew()
        let outcome = (ProofStep.write calls moment CancellationToken.None).GetAwaiter().GetResult()
        let seconds = clock.Elapsed.TotalSeconds

        let shown (proof: Proof) =
            {| Where = proof.Where
               Kind = string proof.Kind
               Shows = proof.Shows |}

        let line =
            {| Id = id
               Seconds = seconds
               Places = (places moment).Length
               Proof = outcome.Proof |> Option.map shown |> Option.toList
               Tries =
                outcome.Tries
                |> List.map (fun (answer, problem) ->
                    {| Answer = (match answer with Ok proof -> [ shown proof ] | Error _ -> [])
                       Problem = Option.defaultValue "" problem |}) |}

        File.AppendAllText(args[1], JsonSerializer.Serialize line + "\n")
        printfn $"{id}: {seconds:F1} s, {outcome.Tries.Length} tries, proof {outcome.Proof.IsSome}"
