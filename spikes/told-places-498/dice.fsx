#load "load.fsx"
open System
open System.IO
open System.Text
open RPGGen.Core
open Load
let order (text: string) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("498 " + text)))
let rows =
    File.ReadAllLines ".run/told498/found.tsv" |> Array.toList |> List.map (_.Split('\t'))
    |> List.filter (fun row -> row[6] <> "-") |> List.sortBy (fun row -> order (String.Join("|", row)))
for index, row in List.indexed rows do
    let story = stories |> List.find (fun s -> s.Key = row[0])
    let dice n =
        story.Pages |> List.filter (fun p -> p.Number = n) |> List.collect _.Rolls
        |> List.choose (function Checked(_, SkillCheck skill, _, _, ok) -> Some $"""{skill}:{(if ok then "won" else "lost")}""" | _ -> None)
    let came = int row[6]
    printfn "T%02d\t%s\t%s\t%s" (index + 1) row[0] (String.Join(" ", dice came)) (story.Pages |> List.find (fun p -> p.Number = came) |> _.Input)
