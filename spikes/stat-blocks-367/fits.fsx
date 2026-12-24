// #367: how many stat blocks a party of two could meet Hostile, alone, at each level and difficulty (offline).
#load "../refs.fsx"
open RPGGen.Core

for level in 1..8 do
    let cell tier =
        let budget = 2 * Srd.xpAward tier level
        let count limit = Srd.statBlocks |> List.filter (fun block -> block.Xp <= limit) |> List.length
        $"{count budget} ({count (Encounter.ceiling budget)})"
    printfn $"| {level} | {cell Low} | {cell Moderate} | {cell High} |"

printfn "first letters that more than one key shares"
for letters, keys in Srd.statBlocks |> List.map _.Key |> List.groupBy (fun key -> key.Substring(0, 2)) |> List.filter (fun (_, keys) -> keys.Length > 1) do
    printfn $"""{letters}: {String.concat ", " keys}"""
printfn $"""characters in the {Srd.statBlocks.Length - Srd.offeredBlocks.Length} new keys: {Srd.statBlocks |> List.except Srd.offeredBlocks |> List.sumBy (fun block -> block.Key.Length + 2)}"""
