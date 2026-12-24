// #303 offline: what the two readers said (labels.txt), by group and set. Usage: dotnet fsi spikes/won-look-303/tally.fsx
open System.IO

let rows =
    File.ReadAllLines "spikes/won-look-303/labels.txt"
    |> List.ofArray
    |> List.filter (fun line -> line.StartsWith "2026")
    |> List.map (fun line ->
        let parts = line.Split " ; "
        let id, group = let head = parts[0].Split ' ' in head[0], head[1]
        let set = if id.Contains "281-dev" then "dev" elif id.Contains "288-head" then "head1/2" else "long"
        set, group, id, parts[1].Split ' ', parts[2].Split ' ')

for (set, group), pages in rows |> List.groupBy (fun (set, group, _, _, _) -> set, group) do
    printfn "\n%s %s: %d pages" set group pages.Length
    let codes = if group = "LOST-FOUND" then [ "HOW" ] elif group = "WON-MISS" then [ "ACT"; "GAVE"; "AIM"; "FIT"; "TOLD" ] else [ "ACT"; "GAVE" ]
    for index, code in List.indexed codes do
        let both = pages |> List.map (fun (_, _, _, one, two) -> one[index], two[index])
        let show pick = both |> List.countBy pick |> List.sort |> List.map (fun (value, count) -> $"{value} {count}") |> String.concat ", "
        let agreed = both |> List.filter (fun (one, two) -> one = two)
        printfn "  %-5s one: %s | two: %s | agree %d: %s" code (show fst) (show snd) agreed.Length (agreed |> List.countBy fst |> List.sort |> List.map (fun (value, count) -> $"{value} {count}") |> String.concat ", ")

let miss = rows |> List.filter (fun (_, group, _, _, _) -> group = "WON-MISS")
printfn "\nWon misses, both readers: aimed at the clue or broad (T, B), and the clue could be found (Y)"
for set, _, id, one, two in miss do
    let owed (codes: string array) = codes[2] <> "E" && codes[3] = "Y"
    if owed one || owed two then printfn "  %s %s %s" (if owed one && owed two then "both" else "one ") set id
printfn "\nWon looks that gave nothing or only what was plain (N, K)"
for set, group, id, one, two in rows |> List.filter (fun (_, group, _, _, _) -> group <> "LOST-FOUND") do
    let empty (codes: string array) = codes[1] = "N" || codes[1] = "K"
    if empty one || empty two then printfn "  %s %s %s %s act %s/%s" (if empty one && empty two then "both" else "one ") set group id one[0] two[0]
printfn "\nThe clue is in OPS, not on the page (TOLD O): %A" (miss |> List.countBy (fun (set, _, _, one, two) -> set, (one[4] = "O"), (two[4] = "O")))
printfn "\nWon looks left vague (V) by both: %A" (rows |> List.filter (fun (_, g, _, one, two) -> g <> "LOST-FOUND" && one[1] = "V" && two[1] = "V") |> List.countBy (fun (set, group, _, one, _) -> set, group))
