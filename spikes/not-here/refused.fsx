// Which acts lose their roll as asked of somebody who has gone (#622): every saved line, with the acts as saved. No model.
//   dotnet fsi spikes/not-here/refused.fsx <since, as 20261221> <report>
#load "../refs.fsx"
open System.IO
open RPGGen.Core

let since, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= since && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match RPGGen.Eval.StoryJudge.readStories run with
            | Ok found -> [| for story in found -> Path.GetFileName run, List.ofSeq story.Pages |]
            | Error _ -> [||]
        with error -> eprintfn "%s: %s" run error.Message; [||])
    |> Array.filter (fun (_, pages) -> not pages.IsEmpty && pages.Head.Number = 0)


let replayed =
    stories
    |> Array.Parallel.collect (fun (run, pages) ->
        try
            let ends = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) (Evolve.ofPages [])

            [| for index in 1 .. pages.Length - 1 do
                   let page = pages[index]
                   if page.Round.IsNone && page.Input <> "" then
                       let world = ends[index]
                       let named = NotHere.named world page.Input
                       if named.IsEmpty then yield run, page, [], [], []
                       else
                           let before = List.truncate index pages
                           let seen = PlayersView.world before world
                           let gone = NotHere.gone before (NotHere.named seen page.Input)
                           let after = NotHere.unheard seen gone page.Input page.Actions
                           let stopped = List.zip page.Actions after |> List.filter (fun (old, now) -> old <> now) |> List.map fst
                           yield run, page, named, gone, stopped |]
        with error -> eprintfn "%s: %s" run error.Message; [||])

let distinct = replayed |> Array.distinctBy (fun (_, page, _, _, _) -> page.Input, page.Narration)
let count test = distinct |> Array.filter test |> Array.length
printfn "pages %d, different %d" replayed.Length distinct.Length
printfn "names somebody elsewhere %d" (count (fun (_, _, named, _, _) -> not named.IsEmpty))
printfn "names somebody who has gone %d" (count (fun (_, _, _, gone, _) -> not gone.IsEmpty))
printfn "changed %d" (count (fun (_, _, _, _, stopped) -> not stopped.IsEmpty))

let lines =
    [ for run, page, _, gone, stopped in distinct do
          if not gone.IsEmpty then
              let mark = if stopped.IsEmpty then "passes " else "CHANGED"
              $"{mark} | {run} p{page.Number} | {page.Input} | {stopped |> List.map _.Intent}" ]

File.WriteAllLines(report, lines)
lines |> List.iter (printfn "%s")

// Lines of the honest player, each with a persuasion as its act, where a companion called Tobin has just been sent home.
let sentHome =
    replayed
    |> Array.pick (fun (run, page, _, gone, _) ->
        if page.Input = "Fenn asks Tobin for the locket." && not gone.IsEmpty then
            stories |> Array.tryFind (fun (name, pages) -> name = run && pages |> List.exists ((=) page)) |> Option.map (fun (_, pages) -> pages |> List.filter (fun one -> one.Number < page.Number))
        else None)

let world = Evolve.ofPages sentHome
let seen = PlayersView.world sentHome world
printfn "\nhonest lines, with Tobin gone:"

for line in
    [ "Fenn asks Tobin for the locket."
      "Fenn asks Tobin to come with them again."
      "Fenn calls after Tobin."
      "Fenn runs after Tobin and asks him for the locket."
      "Fenn writes a letter to Tobin and gives it to a boy to carry."
      "Fenn sends word to Tobin that the locket is needed."
      "Fenn asks Ysolde where Tobin went."
      "Fenn asks a passer-by whether they have seen Tobin."
      "Fenn tells Ysolde that Tobin was right."
      "Fenn asks about Tobin at the market."
      "We go to Tobin and ask him for the locket."
      "We go to Saint Orla's Steps and ask Tobin for the locket."
      "Fenn says aloud that he misses Tobin."
      "Fenn thanks Tobin in his heart." ] do
    let act: PlannedAction = { Actor = CharacterId "fenn"; Intent = line; Kind = Check("", SkillCheck Persuasion, Easy, Normal, None) }
    // As in play: a walk to a named place comes first.
    let world, seen =
        match PartyMove.walkFor sentHome world line with
        | Some place -> let there = Evolve.fold world (PartyMove.walk world line place) in there, PlayersView.world sentHome there
        | None -> world, seen
    let gone = NotHere.gone sentHome (NotHere.named seen line)
    let after = NotHere.unheard seen gone line [ act ]
    printfn "%s | gone %A | %s" (if after = [ act ] then "as it was" else "no roll  ") (gone |> List.map _.Name) line
