/// The words alone, over the 80 blind lines: dotnet fsi spikes/said-hours/blind.fsx
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"

open System.IO
open System.Text.Json.Nodes
open RPGGen.Core

let clock (written: string) = int (written.Substring(0, 2)) * 60 + int (written.Substring(3, 2))

let judged =
    [ for line in (JsonNode.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "blind.json")))).AsArray() do
          let now = clock (string line["now"])
          let input = string line["line"]
          let world = { Evolve.empty with Clock = GameTime(1440 + now) }
          let until = TimeTold.untilSaid world input |> Option.map (fun minutes -> (now + minutes) % 1440)
          let hours = TimeTold.restHours input
          let isSaid (name: string) = not (isNull line[name])
          let kind = string line["kind"]

          let right =
              if isSaid "until" then until = Some(clock (string line["until"]) % 1440)
              elif isSaid "hours" then until.IsNone && hours = Some(int (string line["hours"]))
              else until.IsNone && hours.IsNone

          string line["id"], kind, right, until.IsSome || hours.IsSome, input ]

for kind, lines in judged |> List.groupBy (fun (_, kind, _, _, _) -> kind) do
    let count test = lines |> List.filter test |> List.length
    printfn "%s: %d of %d right, %d read as lasting" kind (count (fun (_, _, right, _, _) -> right)) lines.Length (count (fun (_, _, _, read, _) -> read))

if fsi.CommandLineArgs |> Array.contains "--lines" then
    for id, kind, right, read, input in judged do
        if not right then printfn "%s %s %b | %s" id kind read input
