/// Marks 1 and 2: the readers' labels scaled to every condition ops gave heroes on calm pages, a story as the unit.
///   dotnet fsi spikes/condition-sources-281/shares.fsx
open System.IO

let folder = Path.Combine(__SOURCE_DIRECTORY__, "labels")
let rows name = File.ReadAllLines(Path.Combine(folder, name)) |> Array.filter ((<>) "") |> Array.map _.Split('\t') |> Array.toList
let sample = List.map2 (fun (key: string array) (label: string array) -> key[6], label[1].Trim()) (rows "heroes-key.tsv") (rows "heroes.tsv")
let stories = 2190.0

// Conditions in all: counts.fsx, heroes on calm pages. The four rare ones were sampled together.
let every = [ "Poisoned", 485; "Restrained", 288; "Prone", 3418; "Blinded", 162; "Stunned", 70; "Unconscious", 50; "Deafened", 24; "Incapacitated", 14; "Charmed", 8; "Grappled", 2; "Invisible", 2 ]

let held = [ "captors"; "trap-net"; "rockfall" ]

let scaled wanted condition total =
    let read = sample |> List.filter (fst >> (=) condition)
    let hits = read |> List.filter (snd >> wanted) |> List.length
    float hits / float (max 1 read.Length) * float total

let sum wanted chosen = every |> List.filter (fst >> chosen) |> List.sumBy (fun (condition, total) -> scaled wanted condition total)
let show name amount = printfn "%s: about %.0f, one in %.0f stories" name amount (stories / amount)
show "held for real" (sum (fun label -> List.contains label held) (fun condition -> condition = "Restrained" || condition = "Grappled"))
show "other real ones" (sum (fun label -> label <> "none" && not (List.contains label held)) ((<>) "Prone"))
show "Prone for real" (sum ((<>) "none") ((=) "Prone"))

for condition, total in every do
    let read = sample |> List.filter (fst >> (=) condition)
    printfn "  %-13s %4d in all, %d read, %d real: %A" condition total read.Length (read |> List.filter (snd >> (<>) "none")).Length (read |> List.countBy snd |> List.filter (fst >> (<>) "none"))
