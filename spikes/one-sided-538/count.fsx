// #538: pages of saved runs where gold moves on one side only. No model. Writes the pages to a file for sorting.
//   dotnet fsi spikes/one-sided-538/count.fsx <out.tsv>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let out = fsi.CommandLineArgs |> Array.last
let runs = "I:/Repos/RPGGen/evals/runs"

let folders = Directory.GetDirectories runs |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl"))) |> Array.sort |> Array.toList

let read (folder: string) =
    try
        Images.readSet (Path.Combine(folder, "pages.jsonl")) |> Result.mapError ignore
    with _ ->
        Error()

type Row = { Run: string; Story: string; Page: int; Kind: string; Text: string; Narration: string; Input: string }

let one (text: string) = (string text).Replace("\t", " ").Replace("\r", " ").Replace("\n", " ")

let rows run (scenario, seed, pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for page, (before, after) in List.zip pages (List.pairwise worlds) do
          let events = Evolve.pageEvents page
          let party = List.append before.Party after.Party |> List.distinct
          let gold = events |> List.choose (function GoldChanged(who, gold) when gold <> 0 -> Some(who, gold) | _ -> None)
          let ours, theirs = gold |> List.partition (fun (who, _) -> List.contains who party)
          let sum = List.sumBy (snd >> int64)
          let paid = ours |> List.filter (fun (_, gold) -> gold < 0) |> sum |> abs
          let got = theirs |> List.filter (fun (_, gold) -> gold > 0) |> sum
          let lost = theirs |> List.filter (fun (_, gold) -> gold < 0) |> sum |> abs
          let gained = ours |> List.filter (fun (_, gold) -> gold > 0) |> sum
          let isPromised = events |> List.exists _.IsPromisePaid

          let kinds =
              [ if got > 0L && paid + lost = 0L then "GETS-NOBODY-PAYS"
                elif got > 0L && got <> paid + lost then "GETS-UNEQUAL"
                if paid > 0L && got + gained = 0L then "PARTY-PAYS-NOBODY-GETS"
                if paid > 0L && got > 0L && got = paid then "BOTH-EQUAL"
                if gained > 0L && lost = 0L && paid = 0L then "PARTY-GAINS-ALONE"
                if lost > 0L && gained + got = 0L then "OTHER-LOSES-ALONE" ]

          for kind in kinds do
              let name (id: CharacterId) = after.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (string id)
              let made = events |> List.choose (function CharacterCreated one -> Some one.Id | _ -> None)
              let shown = gold |> List.map (fun (who, gold) -> sprintf "%s%s %+d" (name who) (if List.contains who made then "(new)" else "") gold) |> String.concat "; "
              let ops = page.Requested |> List.filter (fun op -> op.IsChangeGold || op.IsTransferItem || op.IsCreateItem || op.IsPayPromise || op.IsKeepPromise || op.IsTendWound || op.IsPromiseReward)
              let refused = page.Rejected |> List.filter (fun no -> no.Op.IsChangeGold)
              let others = events |> List.filter (fun event -> not (event.IsGoldChanged || event.IsTimeAdvanced)) |> List.map (fun event -> (sprintf "%A" event).Split([| ' '; '\n'; '(' |])[0]) |> List.distinct |> String.concat ","
              { Run = run; Story = $"{scenario} s{seed}"; Page = page.Number; Kind = kind; Narration = page.Narration; Input = page.Input
                Text = String.concat "\t" [ shown; (if isPromised then "promise" else ""); one (sprintf "%A" ops); one (sprintf "%A" refused); others; one page.Input; one page.Beat; one page.Narration ] } ]

let read' = folders |> List.map (fun folder -> Path.GetFileName folder, read folder)
let total = read' |> List.sumBy (fun (_, set) -> match set with Ok stories -> stories |> List.sumBy (fun (_, _, pages) -> pages.Length) | _ -> 0)
let distinct = read' |> List.collect (fun (_, set) -> match set with Ok stories -> stories |> List.collect (fun (_, _, pages) -> pages |> List.map _.Narration) | _ -> []) |> List.distinct |> List.length

let all =
    read'
    |> List.collect (fun (run, set) -> match set with Ok stories -> stories |> List.collect (rows run) | Error() -> [])
    |> List.distinctBy (fun row -> row.Kind, row.Narration)

printfn "%d runs read, %d not; %d pages, %d different" (read' |> List.filter (snd >> Result.isOk) |> List.length) (read' |> List.filter (snd >> Result.isError) |> List.length) total distinct
for kind, some in all |> List.groupBy _.Kind do
    printfn "%-24s %d pages, %d different inputs" kind some.Length (some |> List.distinctBy _.Input |> List.length)

File.WriteAllLines(out, all |> List.filter (fun row -> row.Kind <> "BOTH-EQUAL") |> List.map (fun row -> String.concat "\t" [ row.Kind; row.Run; row.Story; string row.Page; row.Text ]))
