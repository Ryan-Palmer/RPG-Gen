// The skill question (#351) on a set of skill-351: the Interpreter's own check for each line, then the question about it. Lines that
// need no roll are left out. Prints labels and answers, never a line. GPU, about 3 minutes.
// Usage: dotnet fsi spikes/lost-skill-351/blind.fsx seen|blind
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.)) Llm.defaults

let storiesOf =
    let read = Collections.Generic.Dictionary<string, _>()

    fun run ->
        if not (read.ContainsKey run) then
            read[run] <- Images.readSet $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl" |> Result.defaultWith failwith

        read[run]

let lines =
    [ for text in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, $"../skill-351/{fsi.CommandLineArgs[1]}.tsv")) do
          match text.Split '\t' with
          | [| label; _; _; _; _; _ |] when label <> "force" && not (label.Contains "Athletics" || label.Contains "Acrobatics") -> ()
          | [| label; "fixture"; fixture; _; actor; input |] -> label, actor, input, Fixtures.world fixture, Fixtures.pages fixture
          | [| label; run; story; number; actor; _ |] ->
              let _, _, all = storiesOf run |> List.find (fun (name, seed, _) -> $"{name}/{seed}" = story)
              let before = all |> List.filter (fun page -> page.Number < int number)
              label, actor, (all |> List.find (fun page -> page.Number = int number)).Input, Evolve.ofPages before, before
          | _ -> failwith "a line of another shape" ]

let rows =
    [ for label, actor, input, world, pages in lines do
          let schema, prompt = Interpret.interpretRequest world (Interpret.view world pages) input
          let answer, _, _ = (Llm.runJson<Interpretation> engine.Interpreter "Interpretation" schema prompt CancellationToken.None).Result

          let mine =
              answer
              |> Result.map _.Actions
              |> Result.defaultValue []
              |> List.filter (fun action -> Id.character action.Actor = actor)
              |> List.tryPick (fun action ->
                  match action.Kind with
                  | Check(reason, check, _, _, _) -> Some(action.Intent, reason, check)
                  | Contest(check, _, _) -> Some(action.Intent, action.Intent, check)
                  | _ -> None)

          match mine with
          | None -> label, "no check", false
          | Some(intent, reason, check) ->
              let skill = if label.Contains "Acrobatics" && not (label.Contains "Athletics") then Acrobatics else Athletics
              let asked = (SideQuestions.askSkill engine skill world.Characters[CharacterId actor].Name intent reason CancellationToken.None).Result
              label, $"{check}", Mechanics.isSkill (List.map fst asked) ]

for label, group in rows |> List.groupBy (fun (label, _, _) -> label) do
    printfn "%s: %d lines" label group.Length

    for (check, isYes), group in group |> List.countBy (fun (_, check, isYes) -> check, isYes) |> List.sort |> List.map (fun (key, count) -> key, count) do
        printfn "    written %s, the question says %s: %d" check (if isYes then "YES" else "no") group
