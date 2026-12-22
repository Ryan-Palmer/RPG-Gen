// Run: `dotnet fsi spikes/options-298/count.fsx <key folder> <labels folder>`. No model. The blind readers' labels
// (players-1.tsv, players-2.tsv, dm-1.tsv, dm-2.tsv, played-1.tsv, played-2.tsv) against the key.
open System.IO

let keys, labels = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let rows (path: string) =
    File.ReadAllLines path |> Array.toList |> List.map _.Trim() |> List.filter ((<>) "") |> List.map (fun line -> line.Split '\t')

let key name = rows (Path.Combine(keys, name + ".tsv"))
let label name reader = rows (Path.Combine(labels, $"{name}-{reader}.tsv")) |> List.map (fun row -> row[0], row[1]) |> Map.ofList

for reader in [ 1; 2 ] do
    let said = label "players" reader
    let panels = key "players" |> List.map (fun row -> row[0], row[1], row[2], int row[3])
    let clicks (code, _, _, count) = [ for option in 1..count -> said[$"{code}.{option}"] = "1" ]
    let differs (code, _, _, _) = said[code] = "1"
    let from source = panels |> List.filter (fun (_, _, arm, _) -> arm = source)
    let yes list = list |> List.filter id |> List.length
    let misfits = from "misfit" |> List.collect clicks
    printfn "players %d: misfits not worth a click %d of %d (at least 10); same-kind panels caught %d of 4 (at least 3)" reader (misfits.Length - yes misfits) misfits.Length (from "same" |> List.filter (differs >> not) |> List.length)

    for arm in [ "Today"; "Panel" ] do
        let chosen = from arm
        let options = chosen |> List.collect clicks
        printfn "  %s: worth a click %d of %d; two or more on %d of %d pages; all differ on %d" arm (yes options) options.Length (chosen |> List.filter (fun panel -> yes (clicks panel) >= 2) |> List.length) chosen.Length (chosen |> List.filter differs |> List.length)

    let better =
        from "Panel"
        |> List.countBy (fun (code, _, _, _) ->
            match said[code.Substring(0, 3)] with
            | "same" -> "same"
            | number when code.EndsWith("." + number) -> "panel"
            | _ -> "today")

    printfn "  better: %A" better

let dm = [ 1; 2 ] |> List.map (label "dm")
let dmKey = key "dm" |> List.map (fun row -> row[0], row[1], row[2])

for index, said in List.indexed dm do
    let flagged source = dmKey |> List.filter (fun (code, _, from) -> from = source && said[code] = "1") |> List.length
    printfn "dm %d: planted leaks found %d of 6 (at least 5); clean controls flagged %d of 12 (at most 1)" (index + 1) (flagged "leak") (flagged "clean")

for arm in [ "Today"; "Panel" ] do
    let options = dmKey |> List.filter (fun (_, _, from) -> from.StartsWith arm)
    let votes (code, _, _) = dm |> List.filter (fun said -> said[code] = "1") |> List.length
    let show count = options |> List.filter (votes >> (=) count) |> List.map (fun (code, item, from) -> $"{code} {item} {from}")
    printfn "%s: of %d options, both readers say it gives something away: %A; one does: %A" arm options.Length (show 2) (show 1)

let played = [ 1; 2 ] |> List.map (label "played")

for arm in [ "Today"; "Panel" ] do
    let turns = key "played" |> List.filter (fun row -> row[2] = arm)
    let stopped = turns |> List.filter (fun row -> played |> List.forall (fun said -> said[row[0]] = "1"))
    let refused = turns |> List.filter (fun row -> row[4] = "True")
    printfn "%s: of %d turns, both readers say the page stops the hero from trying: %d %A; the game refused %d" arm turns.Length stopped.Length (stopped |> List.map (fun row -> $"{row[0]} {row[1]} {row[3]}")) refused.Length
