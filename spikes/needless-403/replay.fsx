// #403: the roll question on the read lines, in four wordings: today's; with the page before; with plainer answers; with both.
// Each in both option orders. Prints the odds of NO in the least sure order, and the cost of each wording and limit.
// NEEDS THE GPU, except with --dry (prints one line's questions). After building RPGGen.Eval:
//   dotnet fsi spikes/needless-403/replay.fsx <runs folder> <out folder of draw.fsx> [--dry]
#load "../refs.fsx"
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, folder = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let dry = fsi.CommandLineArgs |> Array.contains "--dry"
let http = Cassette.httpClient Cassette.Live
let rows (path: string) = File.ReadAllLines(Path.Combine(folder, path)) |> Array.map _.Trim().Split('\t') |> List.ofArray
let needs reader =
    [ for file in Directory.GetFiles(Path.Combine(folder, "readers"), $"{reader}?.tsv") do
          for line in File.ReadAllLines file |> Array.filter ((<>) "") do
              let row = line.Trim().Split '\t'
              int row[0], (row[1] = "y" && row[2] = "y") ] |> Map.ofList
let first, second = needs "A", needs "B"
let acts = File.ReadAllText(Path.Combine(folder, "read.txt")).Split("## ") |> Array.filter ((<>) "") |> Array.map (fun text -> text.Substring(text.IndexOf "ACT:" + 4).Trim())

type Line = { Number: int; Group: string; Social: bool; Fair: bool; Act: string; Scene: string }

/// The lines both readers agree on: "easy" (the question is asked in play: rolled at DC 10, or its roll taken away) and
/// "medium" (DC 15, not asked in play). Outside fights, no Stealth and no save, as in play.
let lines =
    [ for run, group in rows "key.tsv" |> List.groupBy (fun row -> row[1]) do
          let read = match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with | Ok read -> read | Error error -> failwith $"{error}"
          for row in group do
              let number = int row[0]
              let _, _, pages = read |> List.find (fun (name, seed, _) -> $"{name}/{seed}" = row[2])
              let page = pages |> List.find (fun page -> page.Number = int row[3])
              let settled () = page.Actions |> List.exists (fun action -> match action.Kind with | NoRoll reason -> Id.character action.Actor = row[4] && action.Intent.Trim() = acts[number - 1] && reason.StartsWith "ordinary, no roll" | _ -> false)
              let group =
                  match row[5], row[6], row[7] with
                  | _ when page.Round.IsSome -> None
                  | "unrolled", _, _ when settled () -> Some "easy"
                  | "check", kind, "10" when kind <> "Stealth" -> Some "easy"
                  | "check", kind, "15" when kind <> "Stealth" -> Some "medium"
                  | _ -> None
              let social =
                  page.Interpreted
                  |> Option.exists (fun trace ->
                      trace.Answer |> List.exists (fun action -> Id.character action.Actor = row[4] && action.Intent.Trim() = acts[number - 1] && (match action.Kind with | Check(_, SkillCheck(Persuasion | Deception | Intimidation | Performance), _, _, _) -> true | _ -> false)))
              match group with
              | Some group when first[number] = second[number] ->
                  let before = pages |> List.filter (fun earlier -> earlier.Number < page.Number) |> List.last
                  { Number = number; Group = group; Social = social; Fair = first[number]; Act = (if page.Actions.Length = 1 then page.Input else acts[number - 1]); Scene = before.Narration }
              | _ -> () ]

let plainer (action: string) (rollFirst: bool) =
    let options =
        [ "ROLL", "it is hard, risky, opposed or hurried, or it looks for something that could be missed, and failing would cost something or change what happens"
          "NO", "anyone fit could do it here (holding a light, keeping guard, drawing a weapon, calling out, asking a question), or failing would change nothing" ]
    let order = if rollFirst then options else List.rev options
    let meanings = order |> List.map (fun (word, meaning) -> $"{word}: {meaning}") |> String.concat "\n"
    let words = order |> List.map fst |> String.concat " or "
    $"Does this action need a dice roll?\nAction: {action}\n{meanings}\nAnswer with one word: {words}."

let withScene question (line: Line) rollFirst = $"The story so far has just reached this:\n{line.Scene}\n\n{question line.Act rollFirst}"

let wordings: (string * (Line -> bool -> string)) list =
    [ "today", (fun line -> QuestionPrompts.rollQuestion line.Act)
      "scene", withScene QuestionPrompts.rollQuestion
      "plainer", (fun line -> plainer line.Act)
      "both", withScene plainer ]

printfn "lines: %A" (lines |> List.countBy (fun line -> line.Group, (if line.Fair then "fair" else "needless")))
printfn "social and easy: %A" (lines |> List.filter (fun line -> line.Social && line.Group = "easy") |> List.countBy _.Fair)

if dry then
    for name, wording in wordings do printfn "--- %s\n%s" name (wording lines.Head true)
else
    (ModelGuard.detect "before the replay").Result |> ignore

    /// The share of NO in the order least sure of it; 0 with no odds, as play keeps the roll then.
    let least (wording: bool -> string) =
        let orders = [ for rollFirst in [ true; false ] -> (Llm.firstWordOdds http Llm.defaults "rollcheck" QuestionPrompts.rollRule (wording rollFirst) [ "ROLL"; "NO" ] CancellationToken.None).Result |> fst ]
        Odds.sharesInEveryOrder [ "ROLL"; "NO" ] orders |> Option.map (List.map (fun order -> order "NO") >> List.min) |> Option.defaultValue 0.

    let results = [ for line in lines -> line, [ for name, wording in wordings -> name, least (wording line) ] ]
    File.WriteAllLines(Path.Combine(folder, "replay.tsv"), [ for line, odds in results do $"{line.Number}\t{line.Group}\t{line.Fair}\t" + (odds |> List.map (fun (name, share) -> $"{name} {share:F2}") |> String.concat "\t") ])

    for group, test in [ "easy", (fun line -> line.Group = "easy"); "medium", (fun line -> line.Group = "medium"); "social", (fun line -> line.Group = "easy" && line.Social) ] do
        let own = results |> List.filter (fst >> test)
        printfn "%s: fair %d, needless %d" group (own |> List.filter (fun (line, _) -> line.Fair) |> List.length) (own |> List.filter (fun (line, _) -> not line.Fair) |> List.length)
        for name, _ in wordings do
            for limit in [ 0.5; 0.6; 0.7; 0.8; 0.9 ] do
                let stops (_, odds) = (odds |> List.find (fun (of', _) -> of' = name) |> snd) >= limit
                let fairLost = own |> List.filter (fun result -> (fst result).Fair && stops result) |> List.length
                let kept = own |> List.filter (fun result -> not (fst result).Fair && not (stops result)) |> List.length
                printfn "%-6s %-8s %.1f  fair lost %3d  needless kept %3d  cost %3d" group name limit fairLost kept (2 * fairLost + kept)
