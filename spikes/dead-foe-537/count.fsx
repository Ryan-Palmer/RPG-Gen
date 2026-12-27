// #537: beaten foes who come back. No model. For every saved story: each foe dead or down (not of the party), and every later page
// that makes a namesake, raises them by an event, or names them in its text. Prints counts; writes the pages for readers.
// Usage, after a build of RPGGen.slnx: dotnet fsi spikes/dead-foe-537/count.fsx <out.json>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]
let runs = "I:/Repos/RPGGen/evals/runs"

type Row =
    {
        Run: string
        Scenario: string
        Seed: int
        Page: int
        Foe: string
        Id: string
        /// Dead, or Down.
        Life: string
        /// The page they fell on.
        Fell: int
        /// The body is with the party as the page begins: the slice then marks it.
        Here: bool
        Round: bool
        /// made: a namesake is created. raised: an event gives them life. named: the text has the name, nobody living shares it.
        How: string
        /// Of a namesake: its attitude, and whether a living one of that name was known before.
        Detail: string
        Before: string
        Input: string
        Beat: string
        Narration: string
    }

let file = System.IO.Directory.GetDirectories runs |> Array.map (fun folder -> Path.Combine(folder, "pages.jsonl")) |> Array.filter File.Exists |> Array.sort

let key (name: string) = Names.bodyKey name

let ofStory run (scenario, seed, pages: Page list) =
    let pages = pages |> List.sortBy _.Number

    let _, rows, falls =
        pages
        |> List.fold
            (fun (past: Page list, rows, falls: Map<CharacterId, int>) page ->
                let world = Evolve.ofPages past
                let after = Evolve.ofPages (past @ [ page ])

                let beaten =
                    if past.IsEmpty then
                        []
                    else
                        world.Characters.Values
                        |> Seq.filter (fun one -> one.Life <> Alive && not (List.contains one.Id world.Party) && one.Kind = NonPlayer)
                        |> Seq.toList

                let made =
                    page.Events
                    |> List.choose (fun event ->
                        match event with
                        | CharacterCreated one -> Some one
                        | _ -> None)

                let found =
                    [ for one in beaten do
                          let row how detail =
                              { Run = run; Scenario = scenario; Seed = seed; Page = page.Number; Foe = one.Name; Id = Id.character one.Id
                                Life = string one.Life; Fell = falls.TryFind one.Id |> Option.defaultValue -1
                                Here = (one.Location = world.PartyLocation); Round = page.Round.IsSome; How = how; Detail = detail
                                Before = (List.last past).Narration; Input = page.Input; Beat = page.Beat; Narration = page.Narration }

                          let others =
                              world.Characters.Values
                              |> Seq.filter (fun other -> other.Id <> one.Id && other.Life = Alive && key other.Name = key one.Name)
                              |> Seq.length

                          let twins = made |> List.filter (fun twin -> key twin.Name = key one.Name)
                          let raised = after.Characters.TryFind one.Id |> Option.exists (fun now -> now.Life = Alive)

                          if not twins.IsEmpty then
                              row "made" $"{twins.Head.Attitude}; living namesakes {others}; {twins.Head.Name}"
                          elif raised then
                              row "raised" ""
                          elif others = 0 && (PlayersView.named one.Name page.Narration || PlayersView.named one.Name page.Beat) then
                              row "named" "" ]

                let falls =
                    after.Characters.Values
                    |> Seq.filter (fun one -> one.Life <> Alive && not (falls.ContainsKey one.Id))
                    |> Seq.fold (fun (falls: Map<CharacterId, int>) one -> falls.Add(one.Id, page.Number)) falls

                past @ [ page ], rows @ found, falls)
            ([], [], Map.empty)

    let beaten = falls |> Map.toList |> List.filter (fun (id, _) -> not (List.contains id (Evolve.ofPages pages).Party))
    let last = (List.last pages).Number
    rows, beaten |> List.map (fun (id, fell) -> (List.find (fun (page: Page) -> page.Number = fell) pages).Narration, id, last > fell, run)

let read =
    file
    |> Array.Parallel.map (fun file ->
        let run = Path.GetFileName(Path.GetDirectoryName file)
        try
            match Images.readSet file with
            | Error _ -> Error run
            | Ok stories -> Ok(stories |> List.filter (fun (_, _, pages) -> not pages.IsEmpty) |> List.map (ofStory run))
        with _ -> Error run)

let good = read |> Array.toList |> List.collect (function Ok stories -> stories | Error _ -> [])
// A run that plays on from a saved page holds the pages before it: each page once.
let rows = good |> List.collect fst |> List.distinctBy (fun row -> row.Id, row.Narration, row.Before)
let beaten = good |> List.collect snd |> List.distinctBy (fun (text, id, _, _) -> text, id)

printfn $"runs {file.Length}, not readable {read |> Array.filter _.IsError |> Array.length}; stories {good.Length}"
printfn $"beaten foes {beaten.Length}, with a later page {beaten |> List.filter (fun (_, _, later, _) -> later) |> List.length}"

// #400 is in v2 since 25 December, 12:36: code writes "X is dead." on the page. Runs of other branches may lack it.
// Not counted: the two "before" builds, and runs (#334, the #421 hunts) that did not record their build.
let without = [ "521-before"; "-334-"; "421-hunt" ]
let since = beaten |> List.filter (fun (_, _, later, run) -> later && run >= "20261225-1237" && not (without |> List.exists (fun (part: string) -> run.Contains part)))
printfn $"of these in runs since #400: {since.Length}"

for (how, life, here, round), rows in rows |> List.groupBy (fun row -> row.How, row.Life, row.Here, row.Round) |> List.sortBy fst do
    printfn $"{how} {life} here {here} round {round}: {rows.Length} pages, {rows |> List.distinctBy (fun row -> row.Id, row.Fell, row.Run, row.Scenario, row.Seed) |> List.length} foes"

File.WriteAllText(out, RPGGen.Engine.Json.serialize rows)
