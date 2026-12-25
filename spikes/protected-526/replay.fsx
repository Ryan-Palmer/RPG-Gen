// #526, #478: today's rule on the saved blows at somebody not hostile (outside a fight), taking the one the game kept as the attack question's answer.
// No model. Usage, after a build: dotnet fsi replay.fsx <key.json of sheets.cjs>. Prints ids and what becomes of each, never a play story's text.
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let key = JsonDocument.Parse(File.ReadAllText fsi.CommandLineArgs[1])

for row in key.RootElement.EnumerateArray() do
    let text (name: string) = row.GetProperty(name).GetString()

    if text "run" <> "PLAY" && not (row.GetProperty("fight").GetBoolean()) && not ((text "struck").EndsWith "Hostile]") then
        match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", text "run", "pages.jsonl")) with
        | Error _ -> ()
        | Ok stories ->
            let pages = stories |> List.pick (fun (story, seed, pages) -> if $"{story}/{seed}" = text "story" then Some pages else None)
            let number = row.GetProperty("page").GetInt32()
            let page = pages |> List.find (fun page -> page.Number = number)
            let world = pages |> List.takeWhile (fun page -> page.Number < number) |> Evolve.ofPages
            let act = page.Interpreted.Value.Answer |> List.find (fun act -> act.Intent = text "intent" && act.Kind.IsAttack && world.Characters[act.Actor].Name = text "hero")
            let settled = AttackChoice.settle world page.Input act (text "struckId") AttackChoice.Unarmed

            let lands =
                match settled.Kind with
                | Attack(target, _) ->
                    let who = world.Characters[target]
                    who.Attitude = Hostile || Cues.namesSomeone who.Name (Id.character target) settled.Intent
                | _ -> false

            let was = if (text "refused").Contains "not hostile" then "refused" elif text "refused" <> "" then "other refusal" else "struck"
            printfn "%s was %s, now %s%s" (text "id") was (if lands then "struck" else "refused") (if settled.Intent <> act.Intent then " (by the name in the line)" else "")
