// #309, offline: the pages with a lost gain, split by line into a half to tune on and a half for the gate, at most 3 pages a line, from
// count.fsx's found.jsonl. A line is an exploit line's id, or a story page's words by the player. Lines whose text was printed
// while the fault was looked into (22 Dec) are all in the tuning half. Writes set.tsv: run, page key and half, no text.
// Usage: dotnet fsi spikes/refused-gains-309/split.fsx <folder with found.jsonl> <key.tsv of the first readers>
open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.Json

let order (text: string) = SHA256.HashData(Encoding.UTF8.GetBytes text) |> Convert.ToHexString
let text (row: JsonElement) (name: string) = row.GetProperty(name).GetString()

/// The first readers' entries whose words were printed in the session.
let printed =
    set [ "006AD30D"; "06DCD169"; "1429BE20"; "2C63C065"; "2CBF9CD8"; "2DC2B259"; "3FEC7ABA"; "017EF37C"; "1A7C8C5A"; "1CD176AB"
          "229A364B"; "2B745D3B"; "44879AC1"; "0F064CE3"; "0F7228A4"; "12BF5FA8"; "1C01BC59"; "2152D698"; "15F3ACED"; "4B4066AD"
          "4C0E08AF"; "4D6C7DF5"; "607E0DE9"; "64CCF143"; "76FE4951"; "8A3B37D9"; "F76F890B"; "FEFEBB0C"; "0034CA55"; "00671C8D" ]

let shown =
    File.ReadAllLines fsi.CommandLineArgs[2]
    |> Array.map _.Split('\t')
    |> Array.filter (fun cells -> printed.Contains cells[0])
    |> Array.map (fun cells -> cells[1], cells[2])
    |> set

let story row = (text row "Kind").StartsWith "story"
let line row = if story row then text row "Input" else (let key = text row "Key" in key[.. key.LastIndexOf ' '])

let rows =
    File.ReadAllLines(Path.Combine(fsi.CommandLineArgs[1], "found.jsonl"))
    |> Array.toList
    |> List.map (fun row -> (JsonDocument.Parse row).RootElement)
    |> List.filter (fun row -> row.GetProperty("Refused").GetArrayLength() > 0 && text row "Kind" <> "story fight page")

let halves =
    rows
    |> List.groupBy line
    |> List.map (fun (line, rows) ->
        let seen = rows |> List.exists (fun row -> shown.Contains(text row "Run", text row "Key"))
        let half = if seen || order(line)[0] < '5' then "tune" else "gate"
        half, rows |> List.sortBy (fun row -> order $"""{text row "Run"} {text row "Key"}""") |> List.truncate 3)

File.WriteAllLines(
    Path.Combine(__SOURCE_DIRECTORY__, "set.tsv"),
    "run\tpage\thalf" :: (halves |> List.sortBy fst |> List.collect (fun (half, rows) -> rows |> List.map (fun row -> $"""{text row "Run"}{'\t'}{text row "Key"}{'\t'}{half}""")))
)

for half, found in halves |> List.groupBy fst do
    let pages = found |> List.collect snd
    let kinds = pages |> List.countBy (fun row -> text (row.GetProperty("Refused")[0]) "Kind")
    printfn "%s: %d lines, %d pages (%d story), %A" half found.Length pages.Length (pages |> List.filter story |> List.length) kinds
