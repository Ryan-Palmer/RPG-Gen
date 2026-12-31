/// Section 8 of docs/design/deed-turns.md: what each forked line came to, from the logs. No model, and no words of a story but its line's own act.
/// dotnet fsi spikes/deed-turns/count.fsx <stories folder> <out file of lead.fsx forks>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1
let root = DirectoryInfo(args[0]).FullName

/// The deed question's odds of YES, for each act asked about: its words and the lowest of its orders.
let asked id =
    [ for line in File.ReadLines(Path.Combine(root, id, "calls.jsonl")) do
          use call = JsonDocument.Parse line
          let text (name: string) = match call.RootElement.TryGetProperty name with | true, value -> value.ToString() | _ -> ""

          if text "Stage" = "deedcheck" then
              let act = Regex.Match(text "Question", @"What .+ does: (.+)").Groups[1].Value
              let yes = Regex.Match(text "Odds", @"YES ([\d.]+)").Groups[1].Value
              act, (if yes = "" then nan else float yes) ]
    |> List.groupBy fst
    |> List.map (fun (act, odds) -> act, odds |> List.map snd |> List.min, odds.Length)

let lines =
    use file = new StreamReader(new FileStream(args[1], FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
    file.ReadToEnd().Replace("\r", "").Split '\n'

let count story (line: string) =
    let found = Regex.Match(line, @"^== (\w) (\w+) \((\S+)\)$")

    if found.Success then
        let id = found.Groups[3].Value
        match Store.load (Store.StoriesRoot root) id with
        | Error error -> printfn "%s %s: %s" story line error
        | Ok saved ->
            let page = List.last saved.Pages
            let faced =
                Evolve.pageEvents page
                |> List.choose (function
                    | MomentFaced(_, _, Faced.Deed(_, _, _, came)) -> Some(if came then "DEED won" else "DEED lost")
                    | MomentFaced(_, _, Faced.Fought(won, _)) -> Some $"FOUGHT {won}"
                    | ActEnded _ -> Some "ENDED"
                    | FightBegan _ -> Some "fight"
                    | _ -> None)
                |> String.concat ", "
            let odds = asked id |> List.map (fun (act, yes, orders) -> $"%.2f{yes}/{orders} [{act}]") |> String.concat "; "
            printfn "%-8s %s %-7s | %-18s | %s" story found.Groups[1].Value found.Groups[2].Value faced odds

    if line.StartsWith "########" then line.Substring(9).Trim() else story

lines |> Array.fold count "" |> ignore
