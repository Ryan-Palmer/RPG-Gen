#load "../refs.fsx"
open RPGGen.Core
open RPGGen.Eval
for run in fsi.CommandLineArgs |> Array.skip 1 do
    match Images.readSet (System.IO.Path.Combine(run, "pages.jsonl")) with
    | Error error -> printfn $"{error}"
    | Ok stories ->
        for name, seed, pages in stories do
            let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
            for page, world in List.zip pages (List.truncate pages.Length worlds) do
                let here =
                    World.present world
                    |> List.filter (fun person -> person.Kind = NonPlayer && person.Life = Alive && person.Attitude <> Hostile && (person.StatBlock.IsNone || person.StatBlock = Some "commoner"))
                if page.Number > 0 && page.Round.IsNone && not here.IsEmpty then
                    let names = here |> List.map (fun p -> (if PlayersView.named p.Name page.Input then "+" else "") + p.Name + (if PlayersView.named p.Name page.Beat then "!" else "")) |> String.concat ", "
                    printfn "%s/%d p%d [%s] %s" name seed page.Number names page.Input
