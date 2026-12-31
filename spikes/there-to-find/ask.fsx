// The question of Core/ThereToFind.fs as play asks it, on lines from acts.fsx or a writer. Gemma.
//   bash I:/Repos/RPGGen/.run/gpu.sh there dotnet fsi spikes/there-to-find/ask.fsx <lines.json> <times> <answers.tsv>
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line =
    { id: string
      place: string
      thing: string
      about: string
      last: string
      said: string
      actor: string
      act: string }

let args = fsi.CommandLineArgs

let lines =
    match Json.deserialize<Line list> (File.ReadAllText args[1]) with
    | Ok lines -> lines
    | Error error -> failwith error

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let world = Setup.opening Samples.compass |> Result.map (Evolve.fold Evolve.empty) |> Result.defaultWith (failwithf "%A")

let ask (line: Line) =
    let place = { world.Locations[world.PartyLocation] with Name = line.place }
    let actor = { world.Characters[world.Party.Head] with Name = line.actor }

    let item: Item =
        { Id = ItemId "thing"
          Name = line.thing
          Kind = Gear
          Description = line.about
          Holder = InLocation world.PartyLocation
          Quantity = 1
          Tags = Set.empty }

    let action =
        { Actor = actor.Id
          Intent = line.act
          Kind = NoRoll "" }

    (Shared.askClosed
        engine
        "spike"
        QuestionPrompts.thereRule
        ThereToFind.answers
        Shared.everyOrder
        (QuestionPrompts.thereQuestion place item line.last line.said actor action)
        QuestionPrompts.yesNoOrders
        CancellationToken.None)
        .Result
    |> List.map fst

let rows =
    [ for time in 1 .. int args[2] do
          for index, line in List.indexed lines do
              let odds = ask line

              let shares =
                  odds
                  |> List.map (Option.bind (Map.tryFind "YES") >> Option.map (sprintf "%.3f") >> Option.defaultValue "none")
                  |> String.concat " "

              $"{time}\t{index}\t{ThereToFind.isFound odds}\t{shares}\t{line.id}" ]

File.WriteAllLines(args[3], rows)
printfn "asked %d, clear YES %d" rows.Length (rows |> List.filter _.Contains("\tTrue\t") |> List.length)
