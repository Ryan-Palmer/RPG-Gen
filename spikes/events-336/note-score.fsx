// #336: the note test's marks, from the two readers' files and the arm key. Usage: dotnet fsi spikes/events-336/note-score.fsx
open System.IO
open System.Text.Json

let parse (name: string) =
    JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, name))).RootElement

let key = parse "note-key.json"

let reads =
    [ for file in [ "note-read-1.json"; "note-read-2.json" ] ->
          (parse file).EnumerateArray()
          |> Seq.map (fun cell ->
              let case = cell.GetProperty("case").GetInt32()
              let arm = key.GetProperty($"{case}").GetProperty(cell.GetProperty("version").GetString()).GetString()
              (case, arm), cell)
          |> Map.ofSeq ]

let cases = [ for pair in reads[0] -> fst pair.Key ] |> List.distinct

for arm in [ "a"; "b"; "c"; "d" ] do
    let says (mark: string) (read: Map<int * string, JsonElement>) case = read[case, arm].GetProperty(mark).GetBoolean()
    let both mark case = reads |> List.forall (fun read -> says mark read case)
    let either mark case = reads |> List.exists (fun read -> says mark read case)
    let listed test = cases |> List.filter test
    printfn "arm %s: told both %d (either %d), full both %d, played both %d, chased either %d %A" arm (listed (both "told")).Length (listed (either "told")).Length (listed (both "full")).Length (listed (both "played")).Length (listed (either "chased")).Length (listed (either "chased"))
    printfn "   not told %A" (listed (both "told" >> not))
