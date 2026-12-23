// #351: joins two readers' labels to the picked lines, and adds the written ones. A picked line stays only where both readers
// gave the same class (for skills: a skill in common) and it is a skill, force or none. No model.
//   dotnet fsi spikes/skill-351/join.fsx <folder of pick.fsx, with -A, -B and written files>
// Out: spikes/skill-351/<set>.tsv: label, run or "fixture", story or fixture, page, hero, the line (written ones only)
open System.IO

let folder = fsi.CommandLineArgs[1]
let cells (name: string) = File.ReadAllLines(Path.Combine(folder, name)) |> Array.filter ((<>) "") |> Array.map _.Trim().Split('\t')

for set in [ "seen"; "blind" ] do
    let labels reader = cells $"{set}-{reader}.tsv" |> Array.map (fun row -> row[0], row[1]) |> Map.ofArray
    let first, second = labels "A", labels "B"

    let agreed (one: string) (other: string) =
        if one.StartsWith "skill:" && other.StartsWith "skill:" then
            match Set.intersect (Set.ofArray (one.Substring(6).Split '|')) (Set.ofArray (other.Substring(6).Split '|')) with
            | common when common.IsEmpty -> None
            | _ -> Some("skill:" + String.concat "|" (Set.union (Set.ofArray (one.Substring(6).Split '|')) (Set.ofArray (other.Substring(6).Split '|'))))
        elif one = other && (one = "force" || one = "none") then
            Some one
        else
            None

    let picked =
        [ for row in cells $"{set}-key.tsv" do
              match agreed first[row[0]] second[row[0]] with
              | Some label -> String.concat "\t" [ label; row[1]; row[2]; row[3]; row[4]; "" ]
              | None -> () ]

    let same = first |> Map.filter (fun number label -> second[number] = label) |> Map.count
    let written = [ for row in cells $"written-{set}.tsv" -> String.concat "\t" [ row[0]; "fixture"; row[1]; "0"; row[2]; row[3] ] ]
    File.WriteAllLines(Path.Combine(__SOURCE_DIRECTORY__, $"{set}.tsv"), picked @ written)
    printfn "%s: the readers gave the same label on %d of %d; kept %d picked, %d written" set same first.Count picked.Length written.Length
    printfn "%A" (picked @ written |> List.countBy (fun line -> line.Split('\t')[0]) |> List.sort)
