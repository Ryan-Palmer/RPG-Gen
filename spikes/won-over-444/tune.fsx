// #444: the question "do the words go for what this person hides?" on lines with a known answer.
//   dotnet fsi <folder>/tune.fsx <lines.jsonl> <out.jsonl>     (Gemma, through gpu.sh)
// A line: id, name, concept, before, input, want ("YES", "NO" or "-": either). Copy beside a `refs.fsx` and the build in `bin`.
#load "refs.fsx"

open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let engine = Shared.create (new HttpClient()) Llm.defaults
let clock = System.Diagnostics.Stopwatch.StartNew()

let rows =
    [ for line in File.ReadAllLines fsi.CommandLineArgs[1] do
          use document = JsonDocument.Parse line
          let field (name: string) = document.RootElement.GetProperty(name).GetString() |> string

          let answers =
              (QuestionPrompts.yesNoOrders
               |> Shared.untilShort Notebook.yes (fun order ->
                   Shared.askSecretOdds
                       engine
                       "hidescheck"
                       NotebookPrompts.goesForRule
                       (NotebookPrompts.goesForQuestion (field "name") (field "concept") (field "before") (field "input") order)
                       [ "YES"; "NO" ]
                       CancellationToken.None))
                  .Result

          {| Id = field "id"
             Want = field "want"
             Yes = answers |> List.map fst |> Notebook.yes
             Odds = answers |> List.map (fst >> Option.bind (Map.tryFind "YES") >> Option.defaultValue -1.0)
             Seconds = answers |> List.sumBy (fun (_, call) -> call.Seconds)
             Input = field "input" |} ]

File.WriteAllLines(fsi.CommandLineArgs[2], rows |> List.map Json.serialize)

for want, group in rows |> List.groupBy _.Want do
    let yes, no = group |> List.partition _.Yes
    printfn $"want {want}: YES {yes.Length}, NO {no.Length}"

    for row in (if want = "YES" then no elif want = "NO" then yes else group) do
        printfn $"   {row.Id} {row.Odds} {row.Input}"

let seconds = rows |> List.map _.Seconds |> List.sort
printfn $"seconds a line: median {seconds[seconds.Length / 2]:F2}, 95%% {seconds[seconds.Length * 95 / 100]:F2}; all {clock.Elapsed.TotalSeconds:F0}"
