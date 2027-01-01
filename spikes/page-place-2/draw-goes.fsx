/// The second blind set (page-place-2.md section 7): saved pages whose words go somewhere (PagePlace.goal) while the log stayed. No model.
///   dotnet fsi spikes/page-place-2/draw-goes.fsx <goes.tsv from goes.fsx> <out.tsv with text, for .run> <file of lines already read>...
/// Left out: the runs of the first blind set, lines of the tuning and first blind set, pages where the question is not asked. One of each
/// line, by a hash; 40 at most.
open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.RegularExpressions
let rows = File.ReadAllLines fsi.CommandLineArgs[1] |> Array.map _.Split('\t')
let runs = Regex.Matches(File.ReadAllText "spikes/log-behind/drawn.fsx", "\"(\\d{8}-[^\"]+)\"") |> Seq.map _.Groups[1].Value |> Set.ofSeq
let read = fsi.CommandLineArgs[3..] |> Array.map File.ReadAllText |> String.concat "\n"
let hash (row: string array) = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("goes " + String.concat " " row[..2])))
let isRead (line: string) = line.Length > 25 && read.Contains line[.. min 79 (line.Length - 1)]
let left =
    rows
    |> Array.sortBy hash
    |> Array.filter (fun row -> not (runs.Contains row[0]) && row[5] = "offered" && row[6] = "free" && not (isRead row[7]))
    |> Array.distinctBy (fun row -> row[7])
File.WriteAllText(fsi.CommandLineArgs[2], left |> Array.truncate 40 |> Array.map (String.concat "\t") |> String.concat "\n")
printfn "%d pages, %d left, %d drawn" rows.Length left.Length (min 40 left.Length)
