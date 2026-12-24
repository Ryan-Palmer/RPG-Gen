// #403: counts the two readers' answers on the sample of draw.fsx, as sheet.md says. No model.
//   dotnet fsi spikes/needless-403/count.fsx <out folder of draw.fsx>
open System.IO

let folder = fsi.CommandLineArgs[1]
let rows (path: string) = File.ReadAllLines(Path.Combine(folder, path)) |> Array.map _.Trim() |> Array.filter ((<>) "") |> Array.map _.Split('\t') |> List.ofArray

/// Number -> could fail, would matter, sure.
let answers reader =
    [ for part in 1..3 do
          for row in rows $"readers/{reader}{part}.tsv" -> int row[0], (row[1] = "y", row[2] = "y", row[3] = "y") ]
    |> Map.ofList

let first, second = answers "A", answers "B"
let needs (fail, matter, _) = fail && matter

type Verdict = Needless | Fair | Split

let lines =
    [ for row in rows "key.tsv" do
          let number = int row[0]
          let verdict =
              match needs first[number], needs second[number] with
              | false, false -> Needless
              | true, true -> Fair
              | _ -> Split

          {| Number = number; Story = $"{row[1]}/{row[2]}"; Group = row[5]; Kind = row[6]; Dc = int row[7]; Success = row[8] = "True"; InFight = row[9] = "True"; Verdict = verdict |} ]

let rolled = lines |> List.filter (fun line -> line.Group <> "unrolled")

/// The 95% interval of a share, drawing whole stories again 4,000 times.
let interval (test: Verdict -> bool) (lines: (string * Verdict) list) =
    let stories = lines |> List.groupBy fst |> List.map (snd >> List.map (snd >> test)) |> List.toArray
    let rng = System.Random 403
    let shares =
        [| for _ in 1..4000 do
               let drawn = [ for _ in stories do yield! stories[rng.Next stories.Length] ]
               float (drawn |> List.filter id |> List.length) / float drawn.Length |]
        |> Array.sort
    shares[100], shares[3899]

let show name (lines: {| Number: int; Story: string; Group: string; Kind: string; Dc: int; Success: bool; InFight: bool; Verdict: Verdict |} list) =
    let of' verdict = lines |> List.filter (fun line -> line.Verdict = verdict)
    let low, high = lines |> List.map (fun line -> line.Story, line.Verdict) |> interval ((=) Needless)
    let needless = of' Needless
    let failed = needless |> List.filter (_.Success >> not) |> List.length
    printfn "| %s | %d | %d (%.0f%%) | %.0f-%.0f%% | %d | %d | %d of %d |" name lines.Length needless.Length (100. * float needless.Length / float lines.Length) (100. * low) (100. * high) (of' Fair).Length (of' Split).Length failed needless.Length

let table title (key: _ -> string) =
    printfn "\n| %s | Rolls | Needless | 95%% | Fair | Split | Needless and failed |\n|---|---|---|---|---|---|---|" title
    for name, lines in rolled |> List.groupBy key |> List.sortByDescending (snd >> List.length) do show name lines

table "All" (fun _ -> "all")
table "Group" (fun line -> line.Group)
table "Kind" (fun line -> (if line.Group = "contest" then "contest " else "") + line.Kind)
table "DC" (fun line -> $"DC {line.Dc}")
table "Where" (fun line -> if line.InFight then "in a fight" else "outside a fight")

let agree test = lines |> List.filter (fun line -> test first[line.Number] = test second[line.Number]) |> List.length
let kappa =
    let total = float lines.Length
    let yes reader = float (lines |> List.filter (fun line -> needs (Map.find line.Number reader)) |> List.length) / total
    let a, b = yes first, yes second
    let chance = a * b + (1. - a) * (1. - b)
    (float (agree needs) / total - chance) / (1. - chance)

printfn "\nreaders agree on %d of %d (kappa %.2f)" (agree needs) lines.Length kappa
for name, reader in [ "A", first; "B", second ] do
    let own = rolled |> List.filter (fun line -> not (needs reader[line.Number]))
    printfn "reader %s alone: %d of %d rolled need no roll, %d of them sure" name own.Length rolled.Length (own |> List.filter (fun line -> let _, _, sure = reader[line.Number] in sure) |> List.length)

let sureBoth = rolled |> List.filter (fun line -> line.Verdict = Needless && (let _, _, one = first[line.Number] in one) && (let _, _, two = second[line.Number] in two))
printfn "needless and both sure: %d" sureBoth.Length
printfn "not rolled in play: %A" (lines |> List.filter (fun line -> line.Group = "unrolled") |> List.countBy _.Verdict)

let failed = rolled |> List.filter (fun line -> line.Verdict = Needless && not line.Success)
let after = File.ReadAllText(Path.Combine(folder, "after.txt")).Split("## ") |> Array.filter ((<>) "")
File.WriteAllText(Path.Combine(folder, "readers", "failed.txt"), failed |> List.map (fun line -> "## " + after[line.Number - 1]) |> String.concat "")

if File.Exists(Path.Combine(folder, "readers", "after-A.tsv")) && File.Exists(Path.Combine(folder, "readers", "after-B.tsv")) then
    let letters reader = rows $"readers/after-{reader}.tsv" |> List.map (fun row -> int row[0], row[1]) |> Map.ofList
    let one, two = letters "A", letters "B"
    printfn "failed and needless, both readers of the page after: %A" (failed |> List.countBy (fun line -> if one[line.Number] = two[line.Number] then one[line.Number] else "differ") |> List.sort)
    printfn "each reader: %A %A" (one.Values |> Seq.countBy id |> List.ofSeq |> List.sort) (two.Values |> Seq.countBy id |> List.ofSeq |> List.sort)
