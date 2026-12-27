// #555: coin that moves on one side only, on every saved page whose log is in gold. No model.
//   dotnet fsi spikes/coin-555/count.fsx <out.txt>
// Three strict rules are tried: a plus outside the party needs a minus, a minus of the party's needs a plus, a plus of the party's needs a minus.
#load "../story-bugs/saved.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let out = Array.last fsi.CommandLineArgs
let old = Regex "\"(cp|Cp|priceCp|ValueCp)\":"
let folders = Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
let inGold = folders |> Array.filter (fun folder -> Path.GetFileName folder > "20261223-13" && not (old.IsMatch(File.ReadAllText(Path.Combine(folder, "pages.jsonl")))))
let read = inGold |> Array.map (fun folder -> Path.GetFileName folder, RPGGen.Eval.StoryJudge.readStories folder)
printfn "%d runs in gold, %d of them not read" inGold.Length (read |> Array.filter (snd >> Result.isError) |> Array.length)

let turns =
    read
    |> Seq.collect (fun (run, found) -> match found with Ok stories -> stories |> List.map (fun story -> run, story) | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

type Side = { Ours: (CharacterId * int) list; Theirs: (CharacterId * int) list }

let kind (turn: Saved.Turn) =
    let events = Evolve.pageEvents turn.Page
    let party = turn.Before.Party @ turn.After.Party
    let gold = events |> List.choose (function GoldChanged(who, gold) when gold <> 0 -> Some(who, gold) | _ -> None)
    let ours, theirs = gold |> List.partition (fun (who, _) -> List.contains who party)
    let up side = side |> List.sumBy (snd >> max 0)
    let down side = side |> List.sumBy (snd >> min 0 >> abs)
    let promised = events |> List.exists _.IsPromisePaid
    match up ours, down ours, up theirs, down theirs with
    | 0, 0, 0, 0 -> None
    | _, 0, got, 0 when got > 0 -> Some "A: another gains, nobody pays"
    | _, paid, got, lost when got > 0 && got <> paid + lost -> Some "B: another gains, other sums"
    | 0, paid, 0, _ when paid > 0 -> Some "C: the party pays, nobody gains"
    | gain, 0, 0, 0 when gain > 0 -> Some(if promised then "E: the party gains by a promise" else "D: the party gains, nobody pays")
    | gain, _, _, lost when gain > 0 && lost = gain -> Some "F: both sides, the same sum"
    | 0, paid, got, _ when paid = got -> Some "F: both sides, the same sum"
    | _ -> Some "G: other"

let rows = turns |> List.choose (fun turn -> kind turn |> Option.map (fun kind -> kind, turn))
printfn "%d different turn pages, %d with gold moved" turns.Length rows.Length
for kind, some in rows |> List.groupBy fst |> List.sortBy fst do printfn "%4d pages, %4d inputs  %s" some.Length (some |> List.distinctBy (fun (_, turn) -> turn.Page.Input) |> List.length) kind

let one (text: string) = text.Replace("\n", " ")
File.WriteAllLines(out,
    [ for kind, turn in rows |> List.sortBy fst do
          let page, name = turn.Page, (fun id -> Id.character id)
          let gold = Evolve.pageEvents page |> List.choose (function GoldChanged(who, gold) -> Some $"{name who} {gold}" | _ -> None) |> String.concat "; "
          let askers = turn.Before.Hooks |> List.choose (fun hook -> match hook.Holder with ContactPerson who -> Some(name who + (if hook.Taken.IsSome then "*" else "")) | _ -> None) |> String.concat ","
          $"\n## {kind} | {turn.Run} {turn.Story} p{page.Number} | {gold} | askers {askers} | promises {turn.Before.Promises.Length}"
          $"IN {one page.Input}"
          $"BEAT {one page.Beat}" ])
