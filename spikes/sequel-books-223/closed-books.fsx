// #223 offline (no model): every saved eval story with an arc: its pages, acts ended, whether anyone lives, whether it closed.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/sequel-books-223/closed-books.fsx
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval
for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
    let file = Path.Combine(folder, "pages.jsonl")
    if File.Exists file && not (folder.Contains "-223-") then
        match Images.readSet file with
        | Error _ -> ()
        | Ok stories ->
            for name, seed, pages in stories do
                match (Evolve.ofPages pages) with
                | world when world.Arc.IsSome ->
                    let arc = world.Arc.Value
                    let ended = arc.Acts |> List.filter _.Ended.IsSome |> List.length
                    let alive = not (World.partyDead world)
                    let dead = world.Party |> List.filter (fun id -> world.Characters[id].Life = Dead) |> List.length
                    printfn "%s|%s|%d pages|%d acts ended|alive %b|closed %b|%s|promises %d|dead %d|seed %d|fight %b" (name) (Path.GetFileName folder) pages.Length ended alive arc.Closed.IsSome world.Bible.Title world.Promises.Length dead seed world.Combat.IsSome
                | _ -> ()
