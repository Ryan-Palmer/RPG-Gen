// #380, who knows a truth: the readers' cards of the changed C, the mark K1 and what code counts. No model.
// dotnet fsi spikes/first-mystery-380/knows.fsx cards <folder> <step1 folder> <plans.jsonl>...
//   writes cards.jsonl and key.tsv (sheet 3: arm k mixed with step 1's head and C), and knows.jsonl and knows-key.tsv (sheet 5)
// dotnet fsi spikes/first-mystery-380/knows.fsx marks <folder> <plans.jsonl>...
//   reads reader-a.jsonl, reader-b.jsonl, knows-a.jsonl, knows-b.jsonl too
open System
open System.IO
open System.Text.Json

let private args = fsi.CommandLineArgs |> Array.skip 1 |> List.ofArray
let private folder = args[1]
let private at (file: string) = Path.Combine(folder, file)

let private lines (file: string) =
    [ for line in File.ReadLines file do
          if line.Trim() <> "" then
              JsonDocument.Parse(line).RootElement ]

let private text (name: string) (from: JsonElement) = string (from.GetProperty(name).GetString())
let private list (name: string) (from: JsonElement) = List.ofSeq (from.GetProperty(name).EnumerateArray())
let private texts name from = list name from |> List.map (fun held -> string (held.GetString()))
let private isTrue (name: string) (from: JsonElement) = from.GetProperty(name).GetBoolean()

/// The beat that the first secret was made from.
let private firstBeat (plan: JsonElement) =
    list "Beats" plan
    |> List.tryFind (fun beat -> text "Truth" beat = text "First" plan || text "Lead" beat = text "First" plan)

let private people (plan: JsonElement) =
    list "Cast" plan |> List.filter (fun entry -> (text "Kind" entry).Contains "Person")

/// People as the reader sees them: in an order of their own, so the one picked has no place in it.
/// Someone from another plan (a decoy) is listed too, or their absence would show it.
let private listed (rng: Random) (all: JsonElement list) (plan: JsonElement) (person: string) =
    let own = people plan

    let strange =
        if own |> List.exists (fun entry -> text "Name" entry = person) then
            []
        else
            all |> List.collect people |> List.filter (fun entry -> text "Name" entry = person) |> List.truncate 1

    own @ strange |> List.sortBy (fun _ -> rng.Next()) |> List.map (fun entry -> $"""{text "Name" entry}: {text "Role" entry}""")

let private cards (old: string) (plans: JsonElement list) =
    let rng = Random 3802

    let oldKey =
        [ for line in File.ReadLines(Path.Combine(old, "key.tsv")) do
              match List.ofArray (line.Split '\t') with
              | id :: arm :: start :: _ when arm = "head" || arm = "c" -> id, (arm, start)
              | _ -> () ]
        |> Map.ofList

    let anchors =
        lines (Path.Combine(old, "cards.jsonl"))
        |> List.choose (fun card ->
            oldKey.TryFind(text "id" card)
            |> Option.map (fun (arm, start) ->
                arm,
                start,
                {| situation = text "situation" card
                   secret = text "secret" card
                   beat = text "beat" card
                   clues = texts "clues" card
                   others = texts "others" card |}))

    let fresh =
        [ for plan in plans do
              match firstBeat plan with
              | None -> ()
              | Some first ->
                  "k",
                  text "Id" plan,
                  {| situation = text "Situation" plan
                     secret = text "First" plan
                     beat = text "What" first
                     clues = texts "Clues" first
                     others =
                      list "Beats" plan
                      |> List.filter (fun beat ->
                          (text "Key" beat).StartsWith 'a' && text "Key" beat <> text "Key" first)
                      |> List.map (text "What") |} ]

    let mixed = anchors @ fresh |> List.sortBy (fun _ -> rng.Next()) |> List.mapi (fun index held -> $"c{index + 1:D3}", held)

    File.WriteAllLines(at "key.tsv", mixed |> List.map (fun (id, (arm, start, _)) -> $"{id}\t{arm}\t{start}"))

    File.WriteAllLines(
        at "cards.jsonl",
        mixed
        |> List.map (fun (id, (_, _, card)) ->
            JsonSerializer.Serialize
                {| id = id
                   situation = card.situation
                   secret = card.secret
                   beat = card.beat
                   clues = card.clues
                   others = card.others |})
    )

    // Sheet 5: each truth beside the person that the plan names, and 20 decoys beside another.
    let named =
        [ for plan in plans do
              match firstBeat plan with
              | Some first when text "Knows" first <> "" -> plan, first
              | _ -> () ]

    let decoys =
        named
        |> List.sortBy (fun _ -> rng.Next())
        |> List.truncate 20
        |> List.map (fun (plan, first) ->
            let others = people plan |> List.map (text "Name") |> List.filter ((<>) (text "Knows" first))

            match others with
            | [] ->
                let strange =
                    named
                    |> List.filter (fun (other, _) -> text "Id" other <> text "Id" plan)
                    |> List.item (rng.Next(named.Length - 1))
                    |> snd

                plan, first, text "Knows" strange, "strange"
            | _ -> plan, first, others[rng.Next others.Length], "other")

    let all =
        (named |> List.map (fun (plan, first) -> plan, first, text "Knows" first, "real")) @ decoys
        |> List.sortBy (fun _ -> rng.Next())
        |> List.mapi (fun index held -> $"p{index + 1:D2}", held)

    File.WriteAllLines(
        at "knows-key.tsv",
        all |> List.map (fun (id, (plan, _, person, kind)) -> $"""{id}{"\t"}{kind}{"\t"}{text "Id" plan}{"\t"}{person}""")
    )

    File.WriteAllLines(
        at "knows.jsonl",
        all
        |> List.map (fun (id, (plan, first, person, _)) ->
            JsonSerializer.Serialize
                {| id = id
                   situation = text "Situation" plan
                   scene = text "What" first
                   truth = text "First" plan
                   people = listed rng plans plan person
                   person = person |})
    )

    printfn $"{mixed.Length} cards; {named.Length} truths with a person, {decoys.Length} decoys"

let private marks (plans: JsonElement list) =
    let reader (file: string) = lines (at file) |> List.map (fun answer -> text "id" answer, answer) |> Map.ofList
    let key (file: string) = [ for line in File.ReadLines(at file) -> List.ofArray (line.Split '\t') ]
    let both = [ reader "reader-a.jsonl"; reader "reader-b.jsonl" ]

    for arm in [ "head"; "c"; "k" ] do
        let ids = key "key.tsv" |> List.filter (fun parts -> parts[1] = arm) |> List.map List.head
        let agreed test = ids |> List.filter (fun id -> both |> List.forall (fun answers -> test answers[id])) |> List.length

        let sum (name: string) =
            both |> List.averageBy (fun answers -> ids |> List.sumBy (fun id -> answers[id].GetProperty(name).GetDouble()))

        printfn
            $"""{arm}: {ids.Length} cards; T1 {agreed (fun answer -> text "label" answer <> "SIGN")}; T2 {agreed (fun answer -> text "label" answer = "CAUSE")}; T4 {sum "bad"}; T7 {sum "told"}; T8 {agreed (isTrue "fits")}; shown {agreed (isTrue "shown")}; noise {sum "noise"}"""

    let knowers = [ reader "knows-a.jsonl"; reader "knows-b.jsonl" ]
    let said id = knowers |> List.map (fun answers -> text "knows" answers[id])
    let pairs = key "knows-key.tsv"
    let real = pairs |> List.filter (fun parts -> parts[1] = "real")
    let decoys = pairs |> List.filter (fun parts -> parts[1] <> "real")
    let knows = real |> List.filter (fun parts -> said (List.head parts) |> List.forall ((<>) "NEITHER"))

    printfn $"K1: {knows.Length} of {plans.Length} by both ({real.Length} have a person)"

    for index, name in [ 0, "a"; 1, "b" ] do
        printfn
            $"""decoys that reader {name} calls DID or SAW: {decoys |> List.filter (fun parts -> (said (List.head parts))[index] <> "NEITHER") |> List.length} of {decoys.Length}"""

    let alone =
        real
        |> List.filter (fun parts ->
            let id = List.head parts
            said id |> List.forall ((=) "DID") && knowers |> List.forall (fun answers -> (texts "others" answers[id]).IsEmpty))

    let oneDid = real |> List.filter (fun parts -> said (List.head parts) |> List.contains "DID")
    printfn $"the culprit alone, by both: {alone.Length}; DID by one or both: {oneDid.Length}"

    for parts in real do
        printfn $"""  {String.concat " " parts}: {String.concat " / " (said (List.head parts))}"""

/// What needs no reader.
let private counts (plans: JsonElement list) =
    let firsts = plans |> List.choose (fun plan -> firstBeat plan |> Option.map (fun first -> plan, first))
    let count test = firsts |> List.filter test |> List.length
    let knower (_, first) = text "Knows" first
    let median (values: float list) = (List.sort values)[values.Length / 2]

    printfn $"""plans {plans.Length}, with an error {plans |> List.filter (fun plan -> text "Error" plan <> "") |> List.length}"""
    printfn $"""first secret: nobody or dropped {count (fun plan -> knower plan = "")}; behind it {count (fun (_, first) -> isTrue "IsBehind" first)}; no place {count (fun (_, first) -> text "At" first = "")}"""
    printfn $"""   the person is there as the book opens {count (fun (plan, first) -> texts "Present" plan |> List.contains (text "Knows" first))}; in the beat's needs {count (fun (_, first) -> texts "Needs" first |> List.contains (text "Knows" first))}; in either {count (fun (plan, first) -> texts "Present" plan @ texts "Needs" first |> List.contains (text "Knows" first))}"""
    printfn $"""   people in the plan: none {count (fun (plan, _) -> (people plan).IsEmpty)}, one {count (fun (plan, _) -> (people plan).Length = 1)}, more {count (fun (plan, _) -> (people plan).Length > 1)}"""

    let acts =
        plans |> List.map (fun plan -> list "Beats" plan |> List.filter (fun beat -> text "Truth" beat <> "") |> List.map (text "Knows"))

    printfn $"act 1: one person knows every truth in {acts |> List.filter (fun known -> known.Length > 1 && (List.distinct known).Length = 1) |> List.length}; truths {acts |> List.sumBy List.length}, with nobody {acts |> List.concat |> List.filter ((=) String.Empty) |> List.length}"
    printfn $"""beats with no truth, act 1: {plans |> List.collect (list "Beats") |> List.filter (fun beat -> (text "Key" beat).StartsWith 'a' && text "Truth" beat = "") |> List.length}; T6 p50 {median (plans |> List.map _.GetProperty("Seconds").GetDouble()):F1} s"""

match args with
| "cards" :: _ :: old :: files ->
    let plans = files |> List.collect lines
    counts plans
    cards old plans
| _ :: _ :: files ->
    let plans = files |> List.collect lines
    counts plans
    marks plans
| _ -> printfn "cards | marks"
