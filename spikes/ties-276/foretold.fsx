// #276: does a pick run on the seen moments give the ties that round 2's saved picks foretell for the combination
// (docs/design/ordinary-ties.md section 7)? Every moment's tie must be the same, or none in both. One is free: the living-person
// question was never asked about the smuggler's Elder Kaelen, so that tie may also be gone. Exits 1 on any other
// difference. No model.
// Usage: dotnet fsi spikes/ties-276/foretold.fsx <round 2's run> <new run>
open System.IO
open System.Text.Json

let picks (folder: string) =
    File.ReadAllLines(Path.Combine(folder, "picks.jsonl"))
    |> Array.toList
    |> List.map (fun line ->
        let root = JsonDocument.Parse(line).RootElement

        let tie =
            match root.TryGetProperty "Asked" with
            | true, asked when asked.ValueKind = JsonValueKind.Object ->
                Some(asked.GetProperty("Kind").GetString(), asked.GetProperty("To").GetString())
            | _ -> None

        root.GetProperty("Key").GetString(), tie)

let before, now = picks fsi.CommandLineArgs[1], picks fsi.CommandLineArgs[2]

if List.map fst before <> List.map fst now then
    failwith "not the same moments"

let free (key: string) = key.EndsWith "compass-trouble/3/smuggler"

let differ =
    List.zip before now
    |> List.filter (fun ((key, foretold), (_, given)) -> foretold <> given && not (free key && given.IsNone))

let tied = List.choose snd >> List.length
printfn $"foretold {tied before} ties, given {tied now}, differ {differ.Length}"

for (key, foretold), (_, given) in differ do
    printfn $"  {key}: foretold %A{foretold}, given %A{given}"

exit (if differ.IsEmpty then 0 else 1)
