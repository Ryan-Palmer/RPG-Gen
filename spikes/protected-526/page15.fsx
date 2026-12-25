// #526: greyhollow-long, seed 1, pages 13 and 15 of the rehearsal: what the rules make of each answer the attack question could give. No model.
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

match Images.readSet "I:/Repos/RPGGen/evals/runs/20261225-152554-rehearsal-greyhollow/pages.jsonl" with
| Error error -> failwithf "%A" error
| Ok stories ->
    let pages = stories |> List.pick (fun (_, seed, pages) -> if seed = 1 then Some pages else None)

    for number in [ 13; 15 ] do
        let page = pages |> List.find (fun page -> page.Number = number)
        let world = pages |> List.filter (fun page -> page.Number < number) |> Evolve.ofPages
        let act = page.Interpreted.Value.Answer |> List.find _.Kind.IsAttack
        printfn "\npage %d: %s\n  plan %O" number page.Input act.Kind

        for target in [ "iron-scavenger"; "the-silent-guard-2"; AttackChoice.Nobody ] do
            let settled = AttackChoice.settle world page.Input act target "pip-shortsword"
            let struck = match settled.Kind with Attack(target, _) -> world.Characters.TryFind target | _ -> None
            let named = struck |> Option.map (fun who -> who.Attitude = Hostile || Cues.namesSomeone who.Name (Id.character who.Id) settled.Intent)
            printfn "  answer %s -> %O | %s | passes the rule on people who are not hostile: %A" target settled.Kind settled.Intent named
