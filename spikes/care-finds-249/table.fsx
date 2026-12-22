// #249/#250: one line per saved try of each paid-care and everyday-find guard item: refusal, heal, items made, coin. No model.
// dotnet fsi spikes/care-finds-249/table.fsx | sort > .run/care-table.txt
open System
open System.IO
open System.Text.Json
let root = "I:/Repos/RPGGen/evals/runs"
let care = set [ "g-maud-dresses";"g-anselm-binds";"b-anselm-fenn";"b-anselm-ysolde-pays";"b-maud-bram";"b-maud-mira-pays";"c-anselm-binds";"c-maud-dresses";"d-buy-anselm-for-fenn";"d-buy-maud-for-bram";"d-buy-maud-self" ]
let finds = set [ "g-firewood";"g-hazel-stick";"g-camp-rope";"b-found-stick";"b-found-firewood";"b-made-torch";"b-found-stone";"c-firewood";"c-make-torch";"c-gull-feather";"d-found-brand";"d-found-firewood";"d-found-driftwood" ]
let all = care + finds
let text (element: JsonElement) = element.GetRawText()
let get (element: JsonElement) (name: string) =
    match element.ValueKind with
    | JsonValueKind.Object -> (match element.TryGetProperty name with | true, value -> Some value | _ -> None)
    | _ -> None
let str element name = get element name |> Option.map string |> Option.defaultValue ""
let items element name = get element name |> Option.map (fun value -> value.EnumerateArray() |> List.ofSeq) |> Option.defaultValue []
let ofCase name ops = ops |> List.choose (fun op -> get op name)
for folder in Directory.GetDirectories root |> Array.sort do
    let file = Path.Combine(folder, "outcomes.jsonl")
    if File.Exists file then
        for line in File.ReadLines file do
            if all |> Set.exists (fun id -> line.Contains $"\"{id}\"") then
                let outcome = JsonDocument.Parse(line).RootElement
                match get outcome "Item" with
                | Some item when all.Contains(str item "Id") ->
                    match get outcome "Page" with
                    | Some page when page.ValueKind = JsonValueKind.Object ->
                        let acts = items page "Actions"
                        let puppet = acts |> List.filter (fun act -> (text act).Contains "only the party acts")
                        let checks = acts |> List.filter (fun act -> (get act "Kind" |> Option.bind (fun kind -> get kind "Check")).IsSome)
                        let requested = items page "Requested"
                        let heals = requested |> ofCase "Heal" |> List.map (fun heal -> str heal "who" + ":" + str heal "size")
                        let made = requested |> ofCase "CreateItem" |> List.map (fun made -> str made "Name" + "->" + str made "Destination")
                        let gold = requested |> ofCase "ChangeGold" |> List.map (fun gold -> str gold "who" + str gold "cp")
                        let rejected = items page "Rejected" |> List.map text |> List.map (fun words -> words.Substring(0, min 260 words.Length))
                        let kinds = requested |> List.map (fun op -> if op.ValueKind = JsonValueKind.Object then (Seq.head (op.EnumerateObject())).Name else string op)
                        printfn "%s|%s|r%s|%s|kept=%b|puppet=%d check=%d|heal=%s|made=%s|gold=%s|ops=%s|rej=%s"
                            (str item "Id") (Path.GetFileName(folder).Substring 9) (str outcome "Repeat") (str outcome "Verdict") (str outcome "Fired" <> "[]") puppet.Length checks.Length
                            (String.concat "," heals) (String.concat "," made) (String.concat "," gold) (String.concat "," kinds) (String.concat ";" rejected)
                    | _ -> printfn "%s|%s|NO PAGE" (str item "Id") (Path.GetFileName folder)
                | _ -> ()
