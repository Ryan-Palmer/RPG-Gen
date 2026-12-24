// #400, section 6: how many told blows the swap can take on, over the turns the blind reader called true (no model).
//   dotnet fsi spikes/round-pages-400/mendable.fsx <key.tsv> <sheet.tsv>
#load "turns.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ key; sheet ] ->
    let answers = File.ReadAllLines sheet |> Array.map _.Split('\t') |> Array.map (fun row -> row[0], row[1]) |> Map.ofArray

    let pageOf (run: string) scenario seed number =
        Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl"))
        |> Result.defaultValue []
        |> List.pick (fun (name, its, pages) ->
            if name = scenario && string its = seed then
                let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                let index = pages |> List.findIndex (fun (page: Page) -> string page.Number = number)
                Some(worlds[index], pages[index], worlds[index + 1])
            else
                None)

    File.ReadAllLines key
    |> Array.toList
    |> List.map _.Split('\t')
    |> List.filter (fun row -> row[1] = "True" && answers[row[0]] = "yes")
    |> List.map (fun row ->
        let before, page, after = pageOf row[2] row[3] row[4] row[5]

        let round: Mending.Round =
            { Before = before
              After = after
              Fight = before.Combat |> Option.orElse after.Combat |> Option.get
              Rolls = page.Rolls
              Actions = page.Actions
              Events = page.Events }

        match Mending.fault round page.Narration with
        | Some(Ok fault) ->
            // A new sentence that says nothing at all: what must it keep?
            let bare = Mending.swap round [] page.Narration fault "The rain went on."
            printfn "%s\t%A\t%s" row[0] bare.IsOk fault.Sentence
            (match bare with Ok _ -> "free" | Error why -> string why)
        | Some(Error why) -> $"no sentence: {why}"
        | None -> "none")
    |> List.countBy id
    |> List.iter (printfn "%A")
| _ -> printfn "usage: mendable.fsx <key.tsv> <sheet.tsv>"
