// #551: the blind sheet of the rule by words. Needs .run/551/words.jsonl (words.fsx). dotnet fsi spikes/act-places-551/sheet.fsx
open System
open System.IO
open System.Security.Cryptography
open System.Text.Json
type Row = { Run: string; Story: string; What: string; Plan: string; Here: string; Places: string list; Words: string }
let hash (text: string) = SHA256.HashData(Text.Encoding.UTF8.GetBytes text) |> Convert.ToHexString
let bare (name: string) = (if name.StartsWith("The ", StringComparison.OrdinalIgnoreCase) then name.Substring 4 else name).ToLowerInvariant()
let rows =
    File.ReadAllLines ".run/551/words.jsonl"
    |> Array.toList
    |> List.map JsonSerializer.Deserialize<Row>
    |> List.filter (fun row -> isNull row.Plan && not (isNull row.Words) && String.CompareOrdinal(row.Run, "20261227") < 0)
    |> List.sortBy (_.What >> hash)
/// The places of the same world that the event does not name.
let others (row: Row) = row.Places |> List.filter (fun place -> not (row.What.ToLowerInvariant().Contains(bare place)) && bare place <> bare row.Words)
let cards =
    [ for row in List.truncate 30 rows do row, row.Words, "rule"
      for row in rows |> List.skip 30 |> List.filter (others >> List.isEmpty >> not) |> List.truncate 12 do
          row, (others row |> List.minBy (fun place -> hash (place + row.What))), "changed" ]
    |> List.sortBy (fun (row, _, _) -> hash ("s" + row.What))
let text =
    cards
    |> List.mapi (fun index (row, place, _) ->
        let rest = String.Join(", ", row.Places |> List.filter ((<>) row.Here))
        $"##### CARD {index + 1}\nSTORY: {row.Story}\nSTART: {row.Here}\nOTHER PLACES: {rest}\nEVENT: {row.What}\nTHE PLACE: {place}\n")
    |> String.concat "\n"
File.WriteAllText(".run/551/sheet-fs.txt", text)
printfn "%d rows, %d cards" rows.Length cards.Length
