#load "load.fsx"
open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open Load
/// The person's own line as code joined it to the beat (`Replies.toldAfter`): "Name says: “...”".
let spoken (page: Page) = [ for m in Regex.Matches(page.Beat, "says: “([^”]+)”") -> m.Groups[1].Value ]
let letters (text: string) = Regex.Replace(text.ToLowerInvariant(), "[^a-z]+", " ").Trim().Split(' ') |> Set.ofArray
let rows = File.ReadAllLines ".run/told498/found.tsv" |> Array.toList |> List.map (_.Split('\t'))
let held (row: string[]) =
    let story = stories |> List.find (fun s -> s.Key = row[0])
    let page = story.Pages |> List.find (fun p -> p.Number = int row[1])
    let quote = letters row[4]
    spoken page |> List.exists (fun line -> float (Set.intersect quote (letters line)).Count >= 0.7 * float quote.Count)
let quoted (row: string[]) =
    let story = stories |> List.find (fun s -> s.Key = row[0])
    let page = story.Pages |> List.find (fun p -> p.Number = int row[1])
    let quote = letters row[4]
    [ for m in Regex.Matches(page.Narration, "[“\"]([^”\"]+)[”\"]") -> letters m.Groups[1].Value ]
    |> Set.unionMany |> Set.intersect quote |> fun shared -> float shared.Count >= 0.7 * float quote.Count
printfn "told %d: in code's own line %d; in quotes on the page %d" rows.Length (rows |> List.filter held |> List.length) (rows |> List.filter quoted |> List.length)
for key, page in [ "S17", "3"; "S15", "4"; "S82", "8"; "S66", "0"; "S73", "4"; "S54", "4"; "S45", "2"; "S51", "10"; "S82", "1"; "S11", "8" ] do
    for row in rows |> List.filter (fun r -> r[0] = key && r[1] = page) do
        printfn "%s p%s code's line=%b quotes=%b | %s" key page (held row) (quoted row) row[4]
let perStory = stories |> List.map (fun s -> s.Pages |> List.collect spoken)
let words = perStory |> List.map (List.sumBy (fun (l: string) -> l.Split(' ').Length))
printfn "lines per story: %A" (perStory |> List.map _.Length |> List.countBy id |> List.sort)
printfn "words per story: median %d, most %d; per line %.0f" (words |> List.sort |> List.item (words.Length / 2)) (List.max words) (float (List.sum words) / float (perStory |> List.sumBy _.Length))
// Which followed cases stand in the person's own line, by the key of cases.fsx; and how many pages lie between.
let order (text: string) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes("498 " + text)))
let followed = rows |> List.filter (fun row -> row[6] <> "-") |> List.sortBy (fun row -> order (String.Join("|", row)))
for index, row in List.indexed followed do
    printfn "CASE\tT%02d\t%s\t%s\t%d" (index + 1) row[0] (if held row then "LINE" else "-") (int row[6] - int row[1])
