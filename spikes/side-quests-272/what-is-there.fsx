// #272 offline (no model). What a job could be made of in saved stories, at the end of a turn page: people, places and
// things that are in the world and not with the party, and secrets not yet earned.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/side-quests-272/what-is-there.fsx <turn page> <run folder>...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let at = int fsi.CommandLineArgs[1]
let folders = fsi.CommandLineArgs |> Array.skip 2 |> List.ofArray

type Row =
    { People: int
      Named: int
      FarPeople: int
      Unvisited: int
      Loose: int
      Held: int
      Secrets: int }

let read (pages: Page list) =
    let turns = pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone)

    if turns.Length < at then
        None
    else
        let upTo = turns[at - 1].Number
        let pages = pages |> List.filter (fun page -> page.Number <= upTo)
        let world = Evolve.ofPages pages
        let visited = Evolve.visited (pages |> List.collect Evolve.pageEvents)
        let isParty id = List.contains id world.Party

        let people =
            world.Characters.Values
            |> Seq.filter (fun who -> not (isParty who.Id) && who.Life = Alive && who.Attitude <> Hostile)
            |> Seq.toList

        let far = people |> List.filter (fun who -> who.Location <> world.PartyLocation)
        let items = world.Items.Values |> Seq.toList

        Some
            { People = people.Length
              Named = people |> List.filter (fun who -> world.Notebook.Agendas.ContainsKey who.Id) |> List.length
              FarPeople = far.Length
              Unvisited =
                world.Locations.Keys
                |> Seq.filter (fun place -> not (visited.Contains place))
                |> Seq.length
              Loose =
                items
                |> List.filter (fun item ->
                    match item.Holder with
                    | InLocation place -> place <> world.PartyLocation
                    | _ -> false)
                |> List.length
              Held =
                items
                |> List.filter (fun item ->
                    match item.Holder with
                    | HeldBy who -> not (isParty who)
                    | _ -> false)
                |> List.length
              Secrets = world.Notebook.Secrets |> List.filter _.EarnedOn.IsNone |> List.length }

let rows =
    folders
    |> List.collect (fun folder ->
        match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
        | Error problem -> failwith $"{folder}: {problem}"
        | Ok found -> found |> List.choose (fun (_, _, pages) -> read pages))

let line (name: string) (count: Row -> int) =
    let counts = rows |> List.map count |> List.sort
    let none = counts |> List.filter ((=) 0) |> List.length
    printfn $"{name, -42} middle {counts[counts.Length / 2]}, none in {none} of {counts.Length}"

printfn $"after turn page {at}: {rows.Length} stories"
line "people and creatures outside, not Hostile" _.People
line "  of them with a want (an agenda)" _.Named
line "  of them not where the party is" _.FarPeople
line "places in the world never visited" _.Unvisited
line "things lying somewhere else" _.Loose
line "things held by somebody outside the party" _.Held
line "secrets not yet earned" _.Secrets
