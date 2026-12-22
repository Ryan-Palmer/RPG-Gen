// #249/#250: story pages since 19 Dec (and played stories) where someone outside the party was refused, or the
// words speak of care or a find. No model. dotnet fsi spikes/care-finds-249/stories.fsx
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
let get (element: JsonElement) (name: string) =
    match element.ValueKind with
    | JsonValueKind.Object -> (match element.TryGetProperty name with | true, value -> Some value | _ -> None)
    | _ -> None
let str element name = get element name |> Option.map string |> Option.defaultValue ""
let items element name =
    get element name
    |> Option.filter (fun value -> value.ValueKind = JsonValueKind.Array)
    |> Option.map (fun value -> value.EnumerateArray() |> List.ofSeq)
    |> Option.defaultValue []
let runs = "I:/Repos/RPGGen/evals/runs"
let played = Directory.GetFiles("I:/Repos/RPGGen/stories", "pages.jsonl", SearchOption.AllDirectories)
let files =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> String.CompareOrdinal(Path.GetFileName folder, "20261219") >= 0 && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.collect (fun folder -> [| Path.Combine(folder, "pages.jsonl") |])
    |> Array.sort
    |> Array.append played
let care = Regex(@"\b(heal|healer|bandage|bind|dress|tend|patch|poultice|salve|stitch|treat)\w*\b", RegexOptions.IgnoreCase)
let find = Regex(@"\b(pick(s)? up|gather|collect|take|takes|grab|grabs|pull|pulls|cut|cuts|find|finds|pocket|pockets|break|snap)\b.*\b(stick|stone|rock|branch|wood|firewood|log|logs|driftwood|feather|flower|herb|herbs|moss|reed|reeds|shell|pebble|rag|torch|kindling|mushroom|berries)\w*", RegexOptions.IgnoreCase)
let pages =
    files
    |> Array.Parallel.collect (fun file ->
        File.ReadAllLines file
        |> Array.filter (fun line -> line.Trim() <> "")
        |> Array.map (fun line -> file.Replace("I:/Repos/RPGGen/", ""), (let root = JsonDocument.Parse(line).RootElement in match get root "Page" with Some page -> page | None -> root)))
    |> Array.filter (fun (_, page) -> str page "Input" <> "")
printfn "stories %d, turn pages %d" files.Length pages.Length
let short (words: string) = words.Substring(0, min 420 words.Length)
let show tag (file: string, page: JsonElement) =
    printfn "\n%s %s p%s\n IN %s\n ACT %s\n REQ %s\n REJ %s" tag file (str page "Number") (short (str page "Input")) ((str page "Actions")) (short (str page "Requested")) (short (str page "Rejected"))
let puppets = pages |> Array.filter (fun (_, page) -> (str page "Actions").Contains "only the party acts")
printfn "puppet pages %d" puppets.Length
puppets |> Array.countBy (fun (file, _) -> file.Split([|'/';'\\'|]).[0]) |> Array.iter (printfn "  %A")
let cares = pages |> Array.filter (fun (_, page) -> care.IsMatch(str page "Input"))
let finds = pages |> Array.filter (fun (_, page) -> find.IsMatch(str page "Input"))
printfn "care-word pages %d, find-word pages %d" cares.Length finds.Length
puppets |> Array.iter (show "PUPPET")
cares |> Array.iter (show "CARE")
finds |> Array.iter (show "FIND")
