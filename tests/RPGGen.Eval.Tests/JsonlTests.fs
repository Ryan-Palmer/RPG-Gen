/// The Eval's JSON lines writer when another program holds the file.
module RPGGen.Eval.Tests.JsonlTests

open System.IO
open System.Threading.Tasks
open Expecto
open RPGGen.Eval

[<Tests>]
let tests =
    testList
        "JSON lines files"
        [ testTask "a line waits for a file another program holds, and is written once" {
              let path = Path.Combine(Path.GetTempPath(), $"jsonl-{System.Guid.NewGuid()}.jsonl")
              Jsonl.append path 1
              let held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None)
              let writing = Task.Run(fun () -> Jsonl.append path 2)
              do! Task.Delay 300
              held.Dispose()
              do! writing
              let lines = Jsonl.read<int> path
              File.Delete path
              Expect.equal lines (Ok [ 1; 2 ]) "both lines"
          } ]
