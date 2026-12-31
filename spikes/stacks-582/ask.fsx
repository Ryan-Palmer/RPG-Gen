/// #611: the pile question on the saved answers whose gold is left out now. LM Studio, through the queue only.
///   dotnet fsi ask.fsx <lines.json> <run folder>
#load "../refs.fsx"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line = { id: string; fixture: string; holder: string; thing: string; count: int; left: int; moved: int }
type Outcome = { Id: string; Repeat: int; Page: Page option }

let read text = Json.deserialize text |> Result.defaultWith (failwithf "%A")
let lines: Line list = read (File.ReadAllText fsi.CommandLineArgs[1])

let work () =
    task {
        let! run = SetRun.start "stack-ask" "blind answers without the gold" "saved" 1 "611-ask"

        for text in File.ReadLines(Path.Combine(fsi.CommandLineArgs[2], "outcomes.jsonl")) |> Seq.filter ((<>) "") do
            let outcome: Outcome = read text
            let line = lines |> List.find (fun line -> line.id = outcome.Id)

            let world =
                Evolve.fold
                    (ExploitFixtures.world line.fixture)
                    [ ItemCreated
                          { Id = ItemId(Slug.ofName line.thing)
                            Name = line.thing
                            Kind = Gear
                            Description = ""
                            Holder = HeldBy(CharacterId line.holder)
                            Quantity = line.count
                            Tags = Set.empty } ]

            match outcome.Page with
            | Some page ->
                let ops, counted = CountAsGold.drop world "" page.Input $"{page.Beat}\n{page.Summary}" page.Requested

                if not counted.IsEmpty then
                    let resolution: Resolution =
                        { Beat = page.Beat; Ops = ops; Summary = ""; Reply = None; Time = Unchecked.defaultof<_>; Illustration = Unchecked.defaultof<_> }

                    let! _, parts, _ = ManyStep.settle run.Engine world page.Input resolution.Ops resolution CancellationToken.None
                    printfn "%s r%d: wanted %d, moves %d orders, parts %A" outcome.Id outcome.Repeat line.moved (ops |> List.filter (fun op -> (OneOfMany.asked world op).IsSome) |> List.length) (parts |> List.map _.Pieces)
            | None -> ()
    }

if Array.contains "--check" fsi.CommandLineArgs then printfn "%d lines" lines.Length
else (work ()).GetAwaiter().GetResult()
