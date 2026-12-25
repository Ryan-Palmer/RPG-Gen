// #435: the readers' labels, what the log did, and the question's answers. No model.
//   dotnet fsi score.fsx labels <folder>          joins read-A|B(|C)-<half>.tsv into labels.tsv beside this script (no page text)
//   dotnet fsi score.fsx count <folder>           how many lines of each kind brought a move
//   dotnet fsi score.fsx marks <folder> <half> <out.jsonl> [show]
//   dotnet fsi score.fsx both <folder> <half> <first.jsonl> <all.jsonl>      the two questions together, as frozen
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Did =
    { Id: string
      Moved: string option
      MovedNext: string option
      Asked: bool
      MadePlace: bool
      Failed: bool }

type Row =
    { Id: string
      Answers: Map<string, string>
      Odds: Map<string, float> option list
      Seconds: float }

let args = fsi.CommandLineArgs
let folder = args[2]
let labelsFile = Path.Combine(__SOURCE_DIRECTORY__, "labels.tsv")
let plain (name: string) = Slug.ofPlace name

let read reader half =
    let file = $"{folder}/read-{reader}-{half}.tsv"

    if not (File.Exists file) then
        Map.empty
    else
        File.ReadAllLines file
        |> Array.filter (fun line -> line.Trim() <> "")
        |> Array.map (fun line -> line.Split '\t' |> Array.map _.Trim())
        |> Array.map (fun cells -> cells[0], cells)
        |> Map.ofArray

/// goes | some | quiet: what matters for a move of the party.
let group (cells: string[]) =
    match cells[1] with
    | "KNOWN"
    | "ON" -> "goes"
    | "SOME" -> "some"
    | "STEPS"
    | "STAYS" -> "quiet"
    | other -> failwith $"{cells[0]}: {other}"

let drawn =
    lazy
        ((System.Text.Json.JsonDocument.Parse(File.ReadAllText $"{folder}/set.json")).RootElement.EnumerateArray()
         |> Seq.map (fun case -> string (case.GetProperty "Id"), string (case.GetProperty "Drawn"))
         |> Map.ofSeq)

type Label =
    { Id: string
      Half: string
      Drawn: string
      Group: string // goes, some, quiet, or split: the readers differ and nobody settled it
      Kind: string // the first reader's, of that group
      Place: string // slug of the known place that both name, else ""
      First: bool
      Try: bool
      Elsewhere: bool
      Sure: bool }

if args[1] = "labels" then
    let rows =
        [ for half in [ "tune"; "gate" ] do
              let a, b, c = read "A" half, read "B" half, read "C" half
              let same = a |> Map.filter (fun id cells -> group cells = group b[id])
              printfn "%s: %d lines; same group %d, same kind %d" half a.Count same.Count (a |> Map.filter (fun id cells -> cells[1] = b[id][1])).Count

              for KeyValue(id, one) in a do
                  let two = b[id]
                  let voices = [ yield one; yield two; if c.ContainsKey id then yield c[id] ]
                  let groups = voices |> List.countBy group |> List.sortByDescending snd
                  let settled = if snd groups[0] >= 2 then fst groups[0] else "split"
                  let mine = voices |> List.filter (fun cells -> group cells = settled)

                  let known =
                      match mine |> List.filter (fun cells -> cells[1] = "KNOWN") |> List.countBy (fun cells -> plain cells[2]) with
                      | [ place, count ] when count >= 2 -> place
                      | _ -> ""

                  let anyY index = mine |> List.exists (fun cells -> cells[index] = "Y")
                  let kind = if mine.IsEmpty then "-" else mine[0][1]

                  { Id = id
                    Half = half
                    Drawn = drawn.Value[id]
                    Group = settled
                    Kind = if settled = "goes" then (if known <> "" then "KNOWN" else "ON") else kind
                    Place = known
                    First = anyY 3
                    Try = anyY 4
                    Elsewhere = voices |> List.exists (fun cells -> cells[5] = "Y")
                    Sure = voices |> List.forall (fun cells -> cells[6] = "sure") } ]

    let yes value = if value then "Y" else "N"

    File.WriteAllLines(
        labelsFile,
        "id\thalf\tdrawn\tgroup\tkind\tplace\tfirst\ttry\telsewhere\tsure"
        :: [ for row in rows ->
                 $"{row.Id}\t{row.Half}\t{row.Drawn}\t{row.Group}\t{row.Kind}\t{row.Place}\t{yes row.First}\t{yes row.Try}\t{yes row.Elsewhere}\t{yes row.Sure}" ]
    )

    printfn "%A" (rows |> List.countBy (fun row -> row.Half, row.Group) |> List.sort)
    printfn "to settle: %s" (rows |> List.filter (fun row -> row.Group = "split") |> List.map _.Id |> String.concat " ")

let labels =
    lazy
        [ for line in File.ReadAllLines labelsFile |> Array.skip 1 do
              let c = line.Split '\t'

              { Id = c[0]
                Half = c[1]
                Drawn = c[2]
                Group = c[3]
                Kind = c[4]
                Place = c[5]
                First = c[6] = "Y"
                Try = c[7] = "Y"
                Elsewhere = c[8] = "Y"
                Sure = c[9] = "Y" } ]

if args[1] = "count" then
    let did = File.ReadAllText $"{folder}/did.json" |> Json.deserialize<Did list> |> Result.defaultWith failwith
    let did = did |> List.map (fun row -> row.Id, row) |> Map.ofList

    let show name (rows: Label list) =
        let has test = rows |> List.filter (fun row -> test did[row.Id]) |> List.length
        let lost = rows |> List.filter (fun row -> did[row.Id].Moved.IsNone)

        printfn
            "%-34s %4d | moved %3d | on the next page %3d | no move, and the move question was not asked %3d of %3d | no move, a roll failed %3d"
            name
            rows.Length
            (has _.Moved.IsSome)
            (has (fun d -> d.Moved.IsNone && d.MovedNext.IsSome))
            (lost |> List.filter (fun row -> not did[row.Id].Asked) |> List.length)
            lost.Length
            (lost |> List.filter (fun row -> did[row.Id].Failed) |> List.length)

    for name, rows in
        [ "drawn by chance", labels.Value |> List.filter (fun row -> row.Drawn = "fair"); "all", labels.Value ] do
        printfn "\n%s" name
        let of' test = rows |> List.filter test
        show "all lines" rows
        show "goes" (of' (fun row -> row.Group = "goes"))
        show "  to a known place" (of' (fun row -> row.Group = "goes" && row.Kind = "KNOWN"))
        show "  on, or to a place not listed" (of' (fun row -> row.Group = "goes" && row.Kind = "ON"))
        show "  plain (nothing first, no try)" (of' (fun row -> row.Group = "goes" && not row.First && not row.Try))
        show "  something first" (of' (fun row -> row.Group = "goes" && row.First))
        show "  needs luck or skill" (of' (fun row -> row.Group = "goes" && row.Try))
        show "one hero goes" (of' (fun row -> row.Group = "some"))
        show "steps" (of' (fun row -> row.Group = "quiet" && row.Kind = "STEPS"))
        show "stays" (of' (fun row -> row.Group = "quiet" && row.Kind = "STAYS"))
        show "readers differ" (of' (fun row -> row.Group = "split"))

        let right = of' (fun row -> row.Kind = "KNOWN" && did[row.Id].Moved.IsSome)
        printfn "known place and moved: to that place %d of %d" (right |> List.filter (fun row -> plain (did[row.Id].Moved.Value) = row.Place)).Length right.Length

if args[1] = "marks" then
    let half, file = args[3], args[4]
    let rows = File.ReadAllLines file |> Array.map (Json.deserialize<Row> >> Result.defaultWith failwith) |> Array.toList
    let labels = labels.Value |> List.filter (fun row -> row.Half = half) |> List.map (fun row -> row.Id, row) |> Map.ofList

    /// Where the answer takes them: None (nobody moves), or the place's slug, or "new".
    let goes limit (row: Row) =
        Odds.verdict limit (row.Answers.Keys |> Seq.toList) row.Odds
        |> Option.map (fun letter -> row.Answers[letter])
        |> Option.bind (function
            | "HERE"
            | "SOME" -> None
            | "NEW" -> Some "new"
            | place -> Some(plain place))

    for limit in [ 0.5; 0.7; 0.8; 0.9; 0.95 ] do
        let judged = rows |> List.map (fun row -> labels[row.Id], goes limit row)
        let of' name = judged |> List.filter (fun (label, _) -> label.Group = name)
        let quiet, some, going = of' "quiet", of' "some", of' "goes"
        let moved rows = rows |> List.filter (fun (_, went: string option) -> went.IsSome) |> List.length
        let known = going |> List.filter (fun (label, _) -> label.Kind = "KNOWN")
        let on = going |> List.filter (fun (label, _) -> label.Kind = "ON")

        printfn
            "at %.2f: HARM quiet moved %d of %d; one hero goes, all moved %d of %d | HELP going moved %d of %d; known: right place %d, another %d of %d; on: new %d, a known place %d of %d"
            limit
            (moved quiet)
            quiet.Length
            (moved some)
            some.Length
            (moved going)
            going.Length
            (known |> List.filter (fun (label, went) -> went = Some label.Place)).Length
            (known |> List.filter (fun (label, went) -> went.IsSome && went <> Some label.Place)).Length
            known.Length
            (on |> List.filter (fun (_, went) -> went = Some "new")).Length
            (on |> List.filter (fun (_, went) -> went.IsSome && went <> Some "new")).Length
            on.Length

        if args.Length > 5 && limit = float args[5] then
            for label, went in judged do
                let asked = went |> Option.defaultValue "-"
                let wanted = match label.Group with "goes" when label.Place <> "" -> label.Place | "goes" -> "new" | _ -> "-"
                if asked <> wanted then printfn "   %s %s %s %s: wanted %s, got %s" label.Id label.Group label.Kind (if label.Sure then "" else "(unsure)") wanted asked

    let seconds = rows |> List.map _.Seconds |> List.sort
    printfn "seconds: p50 %.2f p95 %.2f" seconds[seconds.Length / 2] seconds[int (0.95 * float seconds.Length)]

type All =
    { Id: string
      All: Map<string, float> option list
      Seconds: float }

if args[1] = "both" then
    let read file = File.ReadAllLines file |> Array.toList
    let first = read args[4] |> List.map (Json.deserialize<Row> >> Result.defaultWith failwith)
    let all = read args[5] |> List.map (Json.deserialize<All> >> Result.defaultWith failwith) |> List.map (fun row -> row.Id, row) |> Map.ofList
    let labels = labels.Value |> List.filter (fun row -> row.Half = args[3]) |> List.map (fun row -> row.Id, row) |> Map.ofList
    let did = File.ReadAllText $"{folder}/did.json" |> Json.deserialize<Did list> |> Result.defaultWith failwith
    let did = did |> List.map (fun row -> row.Id, row) |> Map.ofList

    // Sent when every hero is taken away at 0.7 in both orders; to the place that has 0.7 in both orders, else to a new one.
    let judged =
        [ for row in first ->
              let sent = all |> Map.tryFind row.Id |> Option.exists (fun one -> Odds.allAtLeast 0.7 [ "YES"; "NO" ] "YES" one.All)

              let place =
                  Odds.verdict 0.7 (row.Answers.Keys |> Seq.toList) row.Odds
                  |> Option.map (fun letter -> row.Answers[letter])
                  |> Option.filter (fun answer -> not (List.contains answer [ "HERE"; "SOME"; "NEW" ]))
                  |> Option.map plain

              labels[row.Id], (if sent then Some place else None) ]

    for group in [ "quiet"; "some"; "goes"; "split" ] do
        let rows = judged |> List.filter (fun (label, _) -> label.Group = group)
        let sent = rows |> List.filter (snd >> Option.isSome)
        let today = rows |> List.filter (fun (label, _) -> did[label.Id].Moved.IsSome)
        let ids = if group = "goes" then "" else sent |> List.map (fun (label, _) -> label.Id) |> String.concat " "
        printfn "%-5s sent away %d of %d (today moved %d) %s" group sent.Length rows.Length today.Length ids

    let going = judged |> List.choose (fun (label, sent) -> if label.Group = "goes" then sent |> Option.map (fun place -> label, place) else None)
    let known, on = going |> List.partition (fun (label, _) -> label.Kind = "KNOWN")
    let count test rows = rows |> List.filter test |> List.length

    printfn
        "to a known place: right %d, wrong %d, as new %d; on: new %d, to a known place %d"
        (known |> count (fun (label, place) -> place = Some label.Place))
        (known |> count (fun (label, place) -> place.IsSome && place <> Some label.Place))
        (known |> count (snd >> Option.isNone))
        (on |> count (snd >> Option.isNone))
        (on |> count (snd >> Option.isSome))

    let seconds = first |> List.map (fun row -> row.Seconds + (all |> Map.tryFind row.Id |> Option.map _.Seconds |> Option.defaultValue 0.)) |> List.sort
    printfn "seconds: p50 %.2f p95 %.2f" seconds[seconds.Length / 2] seconds[int (0.95 * float seconds.Length)]
