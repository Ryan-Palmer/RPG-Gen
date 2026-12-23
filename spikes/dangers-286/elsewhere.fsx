// #286 offline (no model): Hostile creatures that the pages tell of (their full name, any case) while the world has them in
// another place and none in the party's. Runs of 3 or more turn pages, no fight. Usage: dotnet fsi elsewhere.fsx <fewest>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = int fsi.CommandLineArgs[1]

for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
    let file = Path.Combine(folder, "pages.jsonl")
    if File.Exists file && not (folder.Contains "-223-" || folder.Contains "crashed") then
        match Images.readSet file with
        | Error _ -> ()
        | Ok set ->
            for name, seed, pages in set do
                if pages.Length > fewest && pages |> List.exists _.Plotted.IsSome then
                    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                    let told (world: World, page: Page) =
                        if page.Number = 0 || page.Round.IsSome || world.Combat.IsSome || page.Events |> List.exists _.IsFightBegan
                           || not (Encounter.foesAt world world.PartyLocation).IsEmpty then None
                        else
                            let text = $"{page.Narration} {page.Summary}".ToLowerInvariant()
                            world.Characters.Values
                            |> Seq.tryFind (fun who -> who.Kind = NonPlayer && who.Attitude = Hostile && who.Life = Alive && text.Contains(who.Name.ToLowerInvariant()))
                            |> Option.map (fun who -> page.Number, who, world.Locations[who.Location].Exits |> List.exists (fun exit -> exit.To = world.PartyLocation), page.Summary)

                    let runs =
                        (List.zip (List.truncate pages.Length worlds) pages, [ [] ])
                        ||> List.foldBack (fun step runs ->
                            match told step, runs with
                            | Some hit, run :: rest -> (hit :: run) :: rest
                            | Some hit, [] -> [ [ hit ] ]
                            | None, [] :: _ -> runs
                            | None, _ -> [] :: runs)

                    for run in runs |> List.filter (fun run -> run.Length >= 3) do
                        let page, who, near, summary = run.Head
                        printfn "%s/%s-s%d p%d x%d %s next door=%b | %s" (Path.GetFileName folder) name seed page run.Length who.Name near summary
