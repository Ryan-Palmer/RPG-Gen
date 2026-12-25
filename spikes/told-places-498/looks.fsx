#load "load.fsx"
open System
open System.IO
open System.Text
open RPGGen.Core
open Load
/// Per case: did a party member's look fail on the arrival page, and did the party win nothing there (#382's two notes)?
let order (text: string) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("498 " + text)))
let rows =
    File.ReadAllLines ".run/told498/found.tsv" |> Array.toList |> List.map (_.Split('\t'))
    |> List.filter (fun row -> row[6] <> "-") |> List.sortBy (fun row -> order (String.Join("|", row)))
for index, row in List.indexed rows do
    let story = stories |> List.find (fun s -> s.Key = row[0])
    let came = int row[6]
    let page = story.Pages |> List.find (fun p -> p.Number = came)
    let before = worldAfter story (came - 1)
    let failed = before.Party |> List.exists (fun hero -> Denials.failedLook before.Party hero page.Rolls)
    printfn "T%02d\t%s" (index + 1) (if not failed then "-" elif Denials.foundNothing before page.Rolls then "NOTHING" else "LOST")
