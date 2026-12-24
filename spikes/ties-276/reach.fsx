// #276, offline: who could be tied to whom. No model. For every person outside the party, the turn page where the party
// first has them beside it, and the people it had met before, elsewhere, who have never stood on one page with them.
// Usage, after `dotnet build src/RPGGen.Eval`: dotnet fsi spikes/ties-276/reach.fsx [--show] <run folder> ...
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let arguments = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
let show = List.contains "--show" arguments
let strict = List.contains "--named" arguments

for run in arguments |> List.filter (fun argument -> not (argument.StartsWith "--")) do
    match Images.readSet (System.IO.Path.Combine(run, "pages.jsonl")) with
    | Error error -> printfn $"{run}: {error}"
    | Ok stories ->
        let rows =
            [ for name, seed, pages in stories do
                  let after =
                      pages
                      |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                      |> List.tail

                  let beside (world: World) =
                      World.present world
                      |> List.filter (fun person -> person.Kind = NonPlayer && person.Life = Alive)
                      |> List.map _.Id
                      |> Set.ofList

                  // A person counts as met on the first page they are beside the party and the page names them.
                  let met =
                      List.zip pages after
                      |> List.map (fun (page, world) ->
                          beside world
                          |> Set.filter (fun id -> not strict || PlayersView.named world.Characters[id].Name page.Narration))

                  let world = List.last after

                  let first id = met |> List.tryFindIndex (Set.contains id)

                  let people =
                      met |> Set.unionMany |> Set.toList |> List.choose (fun id -> first id |> Option.map (fun page -> page, id)) |> List.sort

                  let pairs =
                      [ for page, id in people do
                            for earlier, other in people do
                                if earlier < page
                                   && world.Characters[id].Location <> world.Characters[other].Location
                                   && not (after |> List.exists (fun world -> let here = beside world in here.Contains id && here.Contains other)) then
                                    page, id, other ]

                  yield name, seed, pages.Length, world, people, pairs ]

        let withPair = rows |> List.filter (fun (_, _, _, _, _, pairs) -> not pairs.IsEmpty)
        printfn $"{System.IO.Path.GetFileName run}: stories {rows.Length}, people met {rows |> List.sumBy (fun (_, _, _, _, people, _) -> people.Length)}, stories with a pair {withPair.Length}, people with an earlier one elsewhere {withPair |> List.sumBy (fun (_, _, _, _, _, pairs) -> pairs |> List.distinctBy (fun (_, id, _) -> id) |> List.length)}"

        if show then
            for name, seed, count, world, people, pairs in rows do
                printfn $"\n## {name}/{seed} ({count} pages)"

                for page, id in people do
                    let person = world.Characters[id]
                    let others = pairs |> List.filter (fun (_, who, _) -> who = id) |> List.map (fun (_, _, other) -> Id.character other) |> String.concat ", "
                    printfn $"  p{page} {person.Name} | {person.Concept} | {person.Visual} | {person.Attitude} {person.StatBlock} @{person.Location} | earlier: {others}"
