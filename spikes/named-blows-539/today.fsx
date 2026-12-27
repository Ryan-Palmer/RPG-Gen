// #539, no model: the blows of count.fsx under today's name rules (#477, #478, #526), and the narrow rule on them.
// The one the game struck is taken as the attack question's answer, and the Interpreter's own act as saved (since 21 December; before, the act played).
//   bash spikes/harmless-clubs-429/build.sh <build> ../named-blows-539/today.fsx <runs> <key.jsonl>
#load "words.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "today.fsx")) |> Array.tail

for line in File.ReadLines args[1] do
    let row = JsonDocument.Parse(line).RootElement
    let text (name: string) = row.GetProperty(name).GetString()

    match StoryJudge.readStories (Path.Combine(args[0], text "run")) with
    | Error error -> printfn "%s unreadable" (text "id")
    | Ok stories ->
        let story = stories |> List.find (fun one -> $"{one.Scenario}/{one.Seed}" = text "story")
        let number = row.GetProperty("page").GetInt32()
        let page = story.Pages |> List.find (fun page -> page.Number = number)
        let world = story.Pages |> List.takeWhile (fun page -> page.Number < number) |> Evolve.ofPages
        let mine (acts: PlannedAction list) = acts |> List.tryFind (fun act -> act.Kind.IsAttack && world.Characters[act.Actor].Name = text "hero")
        let plan = page.Interpreted |> Option.bind (fun saved -> mine saved.Answer)
        let act = plan |> Option.orElse (mine page.Actions) |> Option.get
        let who = world.Characters.Values |> Seq.find (fun one -> one.Name = text "who" && one.Location = world.Characters[act.Actor].Location)
        let settled = AttackChoice.settle world page.Input act (Id.character who.Id) AttackChoice.Unarmed

        let lands, at =
            match settled.Kind with
            | Attack(target, _) ->
                let at = world.Characters[target]
                at.Attitude = Hostile || Cues.namesSomeone at.Name (Id.character target) settled.Intent, at.Name
            | _ -> false, "-"

        let others =
            World.present world
            |> List.filter (fun one -> one.Kind = NonPlayer && not (List.contains one.Id world.Party) && one.Life <> Dead && not (one.Tags.Contains "hidden") && one.Id <> who.Id)

        printfn "%s | plan saved %b | today %s%s | others here %d | alike %b, with no list %b" (text "id") plan.IsSome (if lands then "struck" else "REFUSED") (if at = who.Name then "" else $" ({at})")
            others.Length (Words.alike Words.told page.Input who others) (Words.alike Words.toldPlain page.Input who others)
