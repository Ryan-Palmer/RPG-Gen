// #504, marks.md: what code makes of the author's lines, and what the model says of those it is asked about.
//   dotnet fsi spikes/absent-named-504/check.fsx          (no model: which lines are asked about)
//   dotnet fsi spikes/absent-named-504/check.fsx <label>  (Gemma, once)
#load "../story-bugs/saved.fsx"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// lines.tsv: run, story, page, "to" (spoken to) or "of" (only spoken of), the line.
let lines =
    [ for row in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "lines.tsv")) do
          match row.Split '\t' with
          | [| run; story; page; kind; text |] -> run, story, int page, kind, text
          | _ -> failwith $"not five columns: {row}" ]

let items =
    [ for (run, story), rows in lines |> List.groupBy (fun (run, story, _, _, _) -> run, story) do
          let saved =
              StoryJudge.readStories (Path.Combine("I:/Repos/RPGGen/evals/runs", run))
              |> Result.defaultWith failwith
              |> List.collect (fun one -> Saved.turns (run, one))
              |> List.filter (fun turn -> turn.Story = story)

          for _, _, page, kind, text in rows do
              let turn = saved |> List.find (fun turn -> turn.Page.Number = page)
              let world = PlayersView.world turn.Earlier turn.Before
              kind, text, turn, Addressed.answerers world (Asked.company world) text ]

let names (people: Character list) = people |> List.map _.Name |> String.concat ", "

for kind, text, _, answerers in items do
    let read =
        match answerers with
        | Addressed.Only [] -> "nobody"
        | Addressed.Only people -> $"only {names people}"
        | Addressed.Perhaps people -> $"asked about {names people}"
        | Addressed.AnyoneHere -> "anyone"

    printfn $"{kind}\t{read}\t{text}"

let asked kind =
    items
    |> List.choose (fun (one, text, turn, answerers) ->
        match answerers with
        | Addressed.Perhaps people when one = kind -> Some(kind, text, turn, people)
        | _ -> None)
    |> List.truncate 10

let chosen = asked "to" @ asked "of"
printfn "\nin the set: %A" (chosen |> List.countBy (fun (kind, _, _, _) -> kind))

match fsi.CommandLineArgs |> Array.toList with
| [ _; label ] ->
    let work =
        task {
            let! run = SetRun.start "absentnamed" "blind" $"{chosen.Length} lines" 1 label

            let! outcomes =
                chosen
                |> SetRun.ask run (fun _ (kind, text, turn, people) ->
                    task {
                        let odds = Shared.askOdds run.Engine "spokencheck"

                        let! repliers, answered, _ =
                            SideQuestions.spokenTo true odds turn.Before turn.Earlier text people CancellationToken.None

                        return
                            {| Kind = kind
                               Line = text
                               Answers = not repliers.IsEmpty
                               Yes = answered |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue nan) |}
                    })

            for one in outcomes do
                let odds = one.Yes |> List.map (sprintf "%.2f") |> String.concat " "
                printfn $"{one.Kind}\tanswers {one.Answers}\t{odds}\t{one.Line}"

            let count kind answers = outcomes |> List.filter (fun one -> one.Kind = kind && one.Answers = answers) |> List.length
            printfn $"""spoken to and silent: {count "to" false} (at most 1); only spoken of and answers: {count "of" true} (at most 2)"""
        }

    work.GetAwaiter().GetResult()
| _ -> ()
