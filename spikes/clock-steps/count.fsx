// What the steps and the pace of clocks cost: how often the plotter writes a clock, how long the parts that nothing
// reads are, in the replies of the plotter and of the arc's writer, and in the plotter's request. No model. Tokens by
// the rate of the recorded replies (`rate`).
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/clock-steps/count.fsx <first run stamp>
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261227-1903"

/// Each recorded reply of the plotter or the arc's writer: characters, completion tokens.
let recorded =
    [ for file in Directory.GetFiles("tests/RPGGen.Engine.Tests/cassettes", "*.json", SearchOption.AllDirectories) do
          use cassette = JsonDocument.Parse(File.ReadAllText file)
          let root = cassette.RootElement
          let request = root.GetProperty("Request").GetString() |> Option.ofObj |> Option.defaultValue ""

          for name in root.EnumerateObject() do
              if name.Name.StartsWith "Resp" && name.Value.ValueKind = JsonValueKind.String then
                  let body = name.Value.GetString() |> Option.ofObj |> Option.defaultValue ""

                  if request.Contains "TurningPoint" && request.Contains "Throughline" && request.Contains "Pace"
                     || request.Contains "planning in secret between pages" && request.Contains "Clocks" then
                      Path.GetFileName file, request.Contains "Throughline", body ]

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run ->
        String.CompareOrdinal(Path.GetFileName run, from) >= 0 && File.Exists $"{run}/pages.jsonl")
    |> Array.collect (fun run ->
        try
            match Images.readSet $"{run}/pages.jsonl" with
            | Ok stories -> stories |> List.map (fun (scenario, seed, pages) -> Path.GetFileName run, scenario, pages) |> Array.ofList
            | Error _ -> [||]
        with _ -> [||])
    |> Array.filter (fun (_, _, pages) -> (Evolve.ofPages pages).Arc.IsSome)
    |> Array.distinctBy (fun (_, _, pages) -> pages |> List.map _.Narration)

let size value = (Json.serialize value).Length

let rows =
    [ for run, scenario, pages in stories do
          let worlds = Pacing.worldsOf pages
          let last = List.last worlds
          let fronts = last.Arc.Value.Acts |> List.map _.Front

          let own =
              last.Notebook.Clocks
              |> List.filter (fun clock -> fronts |> List.exists (fun front -> front.Name = clock.Name) |> not)

          let turns = pages |> List.filter (fun page -> page.Plotted.IsSome) |> List.length

          // The request's lines of steps, on each page after which the plotter could be asked.
          let stepLines =
              worlds
              |> List.map (fun world ->
                  (NotebookPrompts.notebookText world).Split '\n'
                  |> Array.filter (fun line -> line.EndsWith "(to come)" || line.EndsWith "(done)")
                  |> Array.sumBy _.Length)

          {| Run = run
             Scenario = scenario
             Pages = pages.Length
             Own = own.Length
             OwnSteps = own |> List.sumBy (fun clock -> size clock.Steps)
             FrontSteps = fronts |> List.sumBy (fun front -> size front.Steps)
             StepLines = List.averageBy float stepLines |} ]

for row in rows do
    printfn $"{row.Run} {row.Scenario} pages {row.Pages}: clocks of the plotter {row.Own} (steps {row.OwnSteps} chars), fronts' steps {row.FrontSteps} chars, step lines in a request {row.StepLines:F0} chars"

let mean (values: float list) = if values.IsEmpty then 0.0 else List.average values
printfn $"{rows.Length} stories"
printfn "clocks of the plotter a story: %A" (rows |> List.countBy _.Own |> List.sort)
printfn $"steps of the plotter's clocks, a story: {rows |> List.map (_.OwnSteps >> float) |> mean:F0} chars"
printfn $"steps of the fronts, a plan: {rows |> List.map (_.FrontSteps >> float) |> mean:F0} chars"
printfn $"step lines in the plotter's request, a page: {rows |> List.map _.StepLines |> mean:F0} chars"

for file, isSpine, body in recorded do
    let content =
        try
            use reply = JsonDocument.Parse body
            let root = reply.RootElement
            Some(root.GetProperty("choices").[0].GetProperty("message").GetProperty("content").GetString().Length,
                 root.GetProperty("usage").GetProperty("completion_tokens").GetInt32())
        with _ -> None

    match content with
    | Some(chars, tokens) -> printfn $"""{file} {(if isSpine then "plan of the story" else "plotter")}: {chars} chars, {tokens} tokens, {float chars / float tokens:F2} a token"""
    | None -> printfn $"{file}: {body.Substring(0, min 150 body.Length)}"
