// #380, for the next test: each saved story cut after the page that earned its first secret. Is that secret still offered,
// who is there, and who in the story could know it? No model.
//   dotnet fsi spikes/first-mystery-380/askable.fsx <arm>=<run folder>...     (after `dotnet build RPGGen.slnx`)
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let isPerson (world: World) (person: Character) =
    person.Kind = NonPlayer && person.Life <> Dead && not (List.contains person.Id world.Party)

for arg in fsi.CommandLineArgs |> Array.skip 1 do
    let at = arg.IndexOf '='
    let arm = arg.Substring(0, at)

    for scenario, seed, pages in
        Images.readSet (Path.Combine(arg.Substring(at + 1), "pages.jsonl")) |> Result.defaultWith failwith do
        let worlds =
            pages
            |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
            |> List.tail

        let first = worlds |> List.tryPick (fun world -> List.tryHead world.Notebook.Secrets)

        let earned =
            first
            |> Option.bind (fun first ->
                List.zip pages worlds
                |> List.tryFind (fun (_, world) ->
                    world.Notebook.Secrets
                    |> List.exists (fun secret -> secret.Truth = first.Truth && secret.EarnedOn.IsSome)))

        match first, earned with
        | Some first, Some(page, world) ->
            let told = pages |> List.takeWhile (fun other -> other.Number <= page.Number)
            let text = told |> List.map _.Narration |> String.concat "\n"
            let players = PlayersView.world told world
            let here = World.present players |> List.filter (isPerson world)
            let elsewhere =
                world.Characters.Values
                |> Seq.filter (fun person ->
                    isPerson world person && not (here |> List.exists (fun other -> other.Id = person.Id)))
                |> List.ofSeq

            let cast = world.Arc |> Option.map _.Cast |> Option.defaultValue []
            let beat = world.Arc |> Option.bind (fun arc -> arc.Beats |> List.tryFind (fun beat -> World.secretTruth beat = first.Truth))
            let nameOf key = cast |> List.tryFind (fun entry -> entry.Key = key) |> Option.map _.Name |> Option.defaultValue "?"

            let show (person: Character) =
                let isTold = Cues.namesSomeone person.Name (Id.character person.Id) text
                let role = cast |> List.tryFind (fun entry -> entry.Name = person.Name) |> Option.map _.Role |> Option.defaultValue person.Concept
                $"""      {person.Name} [{(if isTold then "on a page" else "never on a page")}; {world.Locations[person.Location].Name}] {role}"""

            let isOffered = Notebook.waiting world |> List.contains first.Truth
            let state =
                match beat with
                | Some beat when beat.Reached.IsSome -> "reached"
                | Some _ -> "ahead"
                | None -> "none"

            let offered = if isOffered then "OFFERED" else "NOT OFFERED"
            let what = beat |> Option.map (fun beat -> beat.What) |> Option.defaultValue "-"
            let needs = beat |> Option.map (fun beat -> beat.Needs |> List.map nameOf |> String.concat ", ") |> Option.defaultValue "-"
            let isCause = beat |> Option.exists (fun beat -> beat.Truth.IsSome)

            printfn $"""
== {arm} {scenario}-s{seed} page {page.Number} of {(List.last pages).Number}: {offered}; fight {world.Combat.IsSome}; beat {state}; own truth {isCause}
   TRUTH {first.Truth}
   BEAT  {what} (needs: {needs})
   HERE {here.Length}"""
            here |> List.iter (show >> printfn "%s")
            printfn $"   ELSEWHERE {elsewhere.Length}"
            elsewhere |> List.iter (show >> printfn "%s")
            printfn "   CAST NOT MADE YET"
            for entry in cast do
                if entry.Bound.IsNone && entry.Kind = CastPerson then
                    printfn $"      {entry.Name}: {entry.Role}"
        | _ -> printfn $"\n== {arm} {scenario}-s{seed}: never earned"
