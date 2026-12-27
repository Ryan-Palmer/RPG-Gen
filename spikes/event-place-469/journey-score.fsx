// Counts the readers' answers for places first (docs/design/event-place.md, #469). No model.
// Usage: dotnet fsi spikes/event-place-469/journey-score.fsx spikes/event-place-469/run2
open System.IO

let private folder = (fsi.CommandLineArgs |> Array.skip 1)[0]

let private rows (file: string) =
    [ for line in File.ReadAllLines(Path.Combine(folder, file)) do
          if line.Trim() <> "" then
              yield line.Split '\t' |> Array.map _.Trim() ]

/// number -> (first answer, second answer)
let private answers (file: string) =
    rows file
    |> List.map (fun row ->
        let second = if row.Length > 2 then row[2].Trim('`').ToUpperInvariant() else ""
        int row[0], (row[1].Trim('`').ToUpperInvariant(), second))
    |> Map.ofList

/// number, arm, world, act, turning point, place, start
let private key = rows "fit-key.tsv"
let private readers = [ answers "fit-1.tsv"; answers "fit-2.tsv" ]
let private atStart (row: string array) = row[5] = row[6]

let private fits (row: string array) =
    readers
    |> List.forall (fun reader ->
        let where, _ = reader[int row[0]]
        where = "PLACE" || (where = "START" && atStart row))

let private saidAway (row: string array) =
    readers |> List.forall (fun reader -> snd reader[int row[0]] = "AWAY")

let private count (title: string) (items: string array list) =
    printfn "  %s: fit %d of %d" title (items |> List.filter fits |> List.length) items.Length

for arm in [ "J"; "T" ] do
    let items = key |> List.filter (fun row -> row[1] = arm)
    let actOne = items |> List.filter (fun row -> row[3] = "1")
    let beats = actOne |> List.filter (fun row -> row[4] = "False")
    printfn "%s" arm
    count "all" items
    count "act 1 beats" beats
    count "act 1 turning points" (actOne |> List.filter (fun row -> row[4] = "True"))
    count "later turning points" (items |> List.filter (fun row -> row[3] <> "1"))
    count "act 1, place named other than the start" (actOne |> List.filter (atStart >> not))

    printfn
        "  J2 by the readers: act 1 events that fit and both call AWAY: %d"
        (actOne |> List.filter (fun row -> fits row && saidAway row) |> List.length)

/// number, arm, world
let private whole = rows "thread-key.tsv"

for reader, file in [ 1, "thread-1.tsv"; 2, "thread-2.tsv" ] do
    let found = answers file

    for arm in [ "J"; "T" ] do
        let plans = whole |> List.filter (fun row -> row[1] = arm)
        let yes = plans |> List.filter (fun row -> fst found[int row[0]] = "YES")
        let lost = plans |> List.filter (fun row -> fst found[int row[0]] <> "YES") |> List.map (fun row -> row[2])
        printfn "reader %d, %s: one story %d of %d; not: %A" reader arm yes.Length plans.Length lost

// K5: is the ending told early (retold-key.tsv: number, arm, world). Round 2's folder holds the brief's trial.
if File.Exists(Path.Combine(folder, "retold-key.tsv")) then
    for reader, file in [ 1, "retold-1.tsv"; 2, "retold-2.tsv" ] do
        let found = answers file

        for arm, plans in rows "retold-key.tsv" |> List.groupBy (fun row -> row[1]) do
            let early = plans |> List.filter (fun row -> fst found[int row[0]] = "YES") |> List.map (fun row -> row[2])
            printfn "reader %d, %s: ending told early %d of %d: %A" reader arm early.Length plans.Length early

// Added after round 4, no mark: how a dealt event of act 1 was missed, and the endings that fit and are AWAY.
for arm in [ "J"; "T" ] do
    let actOne = key |> List.filter (fun row -> row[1] = arm && row[3] = "1")
    let missed = actOne |> List.filter (fun row -> row[4] = "False" && not (fits row))

    let elsewhere =
        missed
        |> List.filter (fun row ->
            readers
            |> List.exists (fun reader ->
                let where, _ = reader[int row[0]]
                where = "OTHER" || (where = "START" && not (atStart row))))

    let ends = actOne |> List.filter (fun row -> row[4] = "True")

    printfn
        "%s: dealt events missed %d, another place named %d, place not told %d; endings that fit and are AWAY %d of %d"
        arm
        missed.Length
        elsewhere.Length
        (missed.Length - elsewhere.Length)
        (ends |> List.filter (fun row -> fits row && saidAway row) |> List.length)
        ends.Length
