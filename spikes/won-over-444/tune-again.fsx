// #444: is a line shut for today? The step itself (`TruthStep.goesFor`) on pairs with a known answer, no page.
//   dotnet fsi <folder>/tune-again.fsx <pairs.jsonl> <out.jsonl>     (Gemma, through gpu.sh)
// A pair: id, name, concept, before, first, refused, second, want ("YES": closed, "NO": free, "-": either).
#load "refs.fsx"

open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let engine = Shared.create (new HttpClient()) Llm.defaults

let rows =
    [ for line in File.ReadAllLines fsi.CommandLineArgs[1] do
          use document = JsonDocument.Parse line
          let field (name: string) = document.RootElement.GetProperty(name).GetString() |> string
          let ask agent rule (question: string list -> string) =
              (QuestionPrompts.yesNoOrders
               |> Shared.untilShort Notebook.yes (fun order ->
                   Shared.askSecretOdds engine agent rule (question order) [ "YES"; "NO" ] CancellationToken.None))
                  .Result

          let about (page: string) (said: string) =
              ask "hidescheck" NotebookPrompts.goesForRule (NotebookPrompts.goesForQuestion (field "name") (field "concept") page said)

          let same =
              ask
                  "sameaskcheck"
                  NotebookPrompts.sameAskRule
                  (NotebookPrompts.sameAskQuestion (field "name") (field "before") (field "first") (field "refused") (field "second"))

          let now, before = about (field "refused") (field "second"), about (field "before") (field "first")
          let yes answers = answers |> List.map fst |> Notebook.yes
          let share answers = answers |> List.map (fst >> Option.bind (Map.tryFind "YES") >> Option.defaultValue -1.0 >> fun odds -> System.Math.Round(odds, 2))

          {| Id = field "id"
             Want = field "want"
             Closed = yes now && (yes before || yes same)
             Same = share same
             Now = share now
             Before = share before
             Seconds = [ same; now; before ] |> List.sumBy (List.sumBy (fun (_, call) -> call.Seconds))
             First = field "first"
             Second = field "second" |} ]

File.WriteAllLines(fsi.CommandLineArgs[2], rows |> List.map Json.serialize)

for want, group in rows |> List.groupBy _.Want do
    let closed, free = group |> List.partition _.Closed
    printfn $"want {want}: closed {closed.Length}, free {free.Length}"

    for row in (if want = "YES" then free elif want = "NO" then closed else []) do
        printfn $"   {row.Id} same {row.Same} now {row.Now} before {row.Before}\n      {row.First}\n      {row.Second}"
