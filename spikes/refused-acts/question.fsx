// #392: the claim question alone, in both orders. Gemma, through gpu.sh.
//   dotnet fsi spikes/refused-acts/question.fsx tune <runs folder>   tune-claims.tsv: lines of saved stories, labelled by hand
//   dotnet fsi spikes/refused-acts/question.fsx blind                blind-lines.jsonl: mark 6, read once
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Item = { Id: int; Hero: string; Carried: string list; Story: string list; Line: string; Thing: string; Truth: string; Why: string }

let items =
    match fsi.CommandLineArgs[1] with
    | "blind" -> File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "blind-lines.jsonl")) |> Array.filter (String.IsNullOrWhiteSpace >> not) |> Array.map (Json.deserialize<Item> >> Result.defaultWith (fun error -> failwith $"{error}")) |> List.ofArray
    | _ ->
        File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "tune-claims.tsv"))
        |> List.ofArray
        |> List.mapi (fun index line ->
            match line.Split '\t' with
            | [| truth; run; name; number; who; thing |] ->
                let turn =
                    StoryJudge.readStories (Path.Combine(fsi.CommandLineArgs[2], run))
                    |> Result.defaultWith failwith
                    |> List.collect (fun story -> Saved.turns (run, story))
                    |> List.find (fun turn -> turn.Story = name && turn.Page.Number = int number)
                let hero = turn.Before.Characters[CharacterId who]
                { Id = index; Hero = hero.Name; Carried = World.itemsHeldBy hero.Id turn.Before |> List.map _.Name; Story = Claims.told turn.Earlier hero thing; Line = turn.Page.Input; Thing = thing; Truth = truth; Why = "" }
            | _ -> failwith line)

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

let answered =
    [ for item in items do
          let ask = OutcomePrompts.claimQuestion item.Hero item.Carried item.Story item.Line (Objects.bare item.Thing)
          let odds = [ for order in OutcomePrompts.claimOrders -> (Shared.askOdds engine "claimcheck" OutcomePrompts.claimRule (ask order) Claims.answers CancellationToken.None).Result |> fst ]
          let shown = odds |> List.map (function Some found -> found |> Map.toList |> List.map (fun (word, share) -> $"{word} {share:F2}") |> String.concat " " | None -> "none") |> String.concat " | "
          let said = Claims.isFalse odds
          printfn $"""{(if said = (item.Truth = "FALSE") then "  " else "X ")}{item.Truth, -5} {item.Id, 3} {item.Hero} [{item.Thing}] {shown}  {item.Why}"""
          item, said ]

let count truth said = answered |> List.filter (fun (item, answer) -> item.Truth = truth && answer = said) |> List.length
printfn $"""false found {count "FALSE" true} of {count "FALSE" true + count "FALSE" false}; true called false {count "TRUE" true} of {count "TRUE" true + count "TRUE" false}"""
