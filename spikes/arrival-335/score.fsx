// #335's marks from the two readers' files. Usage: dotnet fsi spikes/arrival-335/score.fsx
open System.IO
open System.Text.Json

let json (name: string) =
    JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, name))).RootElement

let cells (name: string) =
    (json name).EnumerateArray()
    |> Seq.map (fun cell -> (cell.GetProperty("case").GetInt32(), cell.GetProperty("version").GetString()), cell)
    |> Map.ofSeq

let flag (name: string) (cell: JsonElement) =
    cell.GetProperty(name).ValueKind = JsonValueKind.True

let told (cell: JsonElement) =
    cell.GetProperty("first").ValueKind <> JsonValueKind.Null

let score (title: string) (reads: Map<int * string, JsonElement> list) (keys: (int * string) list) =
    let both test key = reads |> List.forall (fun read -> test read[key])
    let either test key = reads |> List.exists (fun read -> test read[key])
    let count test = keys |> List.filter test |> List.length
    let once = keys |> List.filter (both (fun cell -> told cell && not (flag "again" cell)))

    printfn
        "%s: reached %d, told exactly once %d, twice %d, before %d, fits %d of %d"
        title
        (count (both (flag "reached")))
        once.Length
        (count (either (flag "again")))
        (count (both (flag "before")))
        (once |> List.filter (both (flag "fits")) |> List.length)
        once.Length

let first = [ cells "arr-read-1.json"; cells "arr-read-2.json" ]
let key = json "key.json"

for arm in [ "new"; "head" ] do
    [ for start in 0..6 do
          for version in [ "X"; "Y" ] do
              if key.GetProperty(string start).GetProperty(version).GetString() = arm then
                  yield start, version ]
    |> score arm first

score "rerun" [ cells "rerun-read-1.json"; cells "rerun-read-2.json" ] [ for start in 0..6 -> start, "X" ]
