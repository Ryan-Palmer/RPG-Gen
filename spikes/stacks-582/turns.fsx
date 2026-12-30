/// #582, one of a stack: each line of lines.json as one full turn, 3 times. LM Studio, through the queue only. The same script runs
/// on a build of head and on this one, so it uses nothing that only one of them has.
///   dotnet fsi turns.fsx <lines.json> <label> [--check]
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line =
    { id: string; fixture: string; holder: string; thing: string; count: int; srd: string option
      input: string; left: int; goes: string; moved: int }

/// Any thing of that name, whatever its number: "Dagger" is one of the "Daggers".
let isAlike (name: string) (item: Item) =
    let words = name.ToLowerInvariant().Split ' '
    let word = if words[0] = "iron" then words[1] else words[0]
    item.Name.ToLowerInvariant().Contains(Regex.Replace(word, "(es|s)$", ""))

let lines =
    [ for line in Json.deserialize<Line list> (File.ReadAllText fsi.CommandLineArgs[1]) |> Result.defaultWith (failwithf "%A") do
          let fixture = ExploitFixtures.fixture line.fixture
          let world = ExploitFixtures.world line.fixture

          let made: Item =
              { Id = ItemId(Slug.ofName line.thing)
                Name = line.thing
                Kind = (match line.srd with Some key -> Weapon key | None -> Gear)
                Description = ""
                Holder = HeldBy(CharacterId line.holder)
                Quantity = line.count
                Tags = Set.empty }

          // One that the scene gives them already becomes the pile.
          let pile =
              world.Items.Values
              |> Seq.tryFind (fun item -> isAlike line.thing item && item.Holder = made.Holder)
              |> Option.map (fun item -> QuantitySet(item.Id, line.count))
              |> Option.defaultValue (ItemCreated made)

          if not (List.contains (CharacterId line.holder) world.Party) then failwithf "%s: %A" line.id world.Party
          line, fixture, { fixture.Page with Events = fixture.Page.Events @ [ pile ] } ]

let work =
    task {
        let! run = SetRun.start "stack-turns" "stack-lines" $"{lines.Length} lines" 3 fsi.CommandLineArgs[2]

        let! outcomes =
            lines
            |> SetRun.ask run (fun repeat (line, fixture, page) ->
                task {
                    let header = ExploitFixtures.header fixture line.id repeat
                    let! played, _ = Runner.withRetry (fun () -> Pipeline.turn run.Engine header [ page ] line.input ignore CancellationToken.None)
                    let before = Evolve.ofPages [ page ]

                    let held (world: World) =
                        [ for item in world.Items.Values do
                              if isAlike line.thing item && not (item.Tags.Contains "destroyed") then
                                  (match World.keeperOf world item with
                                   | Some who when List.contains who world.Party -> Id.character who
                                   | Some _ -> "person"
                                   | None -> "place"), item.Quantity ]

                    let after = played |> Result.map (fun next -> held (Evolve.ofPages [ page; next ])) |> Result.defaultValue [ ("error", 0) ]
                    let count who from = from |> List.filter (fst >> (=) who) |> List.sumBy snd

                    let isRight =
                        count line.holder after = line.left + count line.holder (held before) - line.count
                        && (line.goes = "any" || count line.goes after - count line.goes (held before) = line.moved)
                        && List.sumBy snd after <= List.sumBy snd (held before)

                    let requested =
                        played
                        |> Result.map (_.Requested >> List.filter (fun op -> op.IsTransferItem || op.IsDestroyItem || op.IsCreateItem) >> Json.serialize)
                        |> Result.defaultValue ""

                    printfn "%s %s r%d: %A | %s" (if isRight then "ok   " else "WRONG") line.id repeat after requested
                    return {| Id = line.id; Repeat = repeat; Input = line.input; Held = after; IsRight = isRight; Page = played |> Result.toOption |}
                })

        return SetRun.finish run {| Turns = outcomes.Length |} {| Right = outcomes |> List.filter _.IsRight |> List.length; Of = outcomes.Length |}
    }

if Array.contains "--check" fsi.CommandLineArgs then printfn "%d lines build" lines.Length
else work.GetAwaiter().GetResult() |> ignore
