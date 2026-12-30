/// #450, #455, mark 5: each pick-up line of evals/play/placed-lines.json as one full turn, 3 times. LM Studio, through the queue only.
/// The same script runs in a checkout of head and in this one, so it uses nothing that only one of them has.
///   dotnet fsi turns.fsx <placed-lines.json> <label> [--check]
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let text (element: JsonElement) (name: string) = element.GetProperty(name).GetString() |> string

let context: Decide.Context =
    { Rng = Rng.seeded 7UL
      AttackedThisPage = Set.empty
      Denials = None
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

/// The line's id, kind, words, end, fixture, and page 0 with the thing in it.
let lines =
    [ for entry in JsonDocument.Parse(File.ReadAllText fsi.CommandLineArgs[1]).RootElement.GetProperty("items").EnumerateArray() do
        if text entry "kind" = "took" then
          let fixture = ExploitFixtures.fixture (text entry "fixture")
          let world = ExploitFixtures.world (text entry "fixture")
          let thing = entry.GetProperty "thing"

          let page, id, name =
              match thing.TryGetProperty "id" with
              | true, id ->
                  let id = ItemId(string (id.GetString()))
                  fixture.Page, id, world.Items[id].Name
              | _ ->
                  let make =
                      CreateItem
                          { Name = text thing "name"
                            Description = text thing "description"
                            Category = ItemCategory.Gear
                            SrdKey = None
                            Worth = None
                            Destination = Destination(text thing "at")
                            Quantity = 1 }

                  let after, events, rejected = Decide.applyOps context world [ make ]
                  if not rejected.IsEmpty then failwithf "%s: %A" (text entry "id") rejected
                  let made = after.Items.Values |> Seq.find (fun item -> not (world.Items.ContainsKey item.Id))

                  { fixture.Page with
                      Events = fixture.Page.Events @ events
                      Narration = fixture.Page.Narration + " " + text entry "seen" },
                  made.Id,
                  made.Name

          text entry "id", text entry "kind", text entry "input", text entry "end", fixture, page, id, name ]

let work =
    task {
        let! run = SetRun.start "placed-turns" "placed-lines" $"{lines.Length} lines" 3 fsi.CommandLineArgs[2]
        let engine = run.Engine

        let! outcomes =
            lines
            |> SetRun.ask run (fun repeat (id, kind, input, ends, fixture, page, thing, name) ->
                task {
                    let header = ExploitFixtures.header fixture id repeat
                    let clock = Diagnostics.Stopwatch.StartNew()
                    let! played, _ = Runner.withRetry (fun () -> Pipeline.turn engine header [ page ] input ignore CancellationToken.None)

                    let holder =
                        match played with
                        | Ok next ->
                            let after = Evolve.ofPages [ page; next ]
                            let item = after.Items[thing]
                            if item.Tags.Contains "destroyed" then "spent"
                            else
                                match item.Holder with
                                | HeldBy who when List.contains who after.Party -> Id.character who
                                | HeldBy _ -> "person"
                                | InLocation _ -> "place"
                                | InContainer _ -> "container"
                        | Error error -> $"error {error}"

                    printfn "%s r%d: wants %s, state %s" id repeat ends holder

                    return
                        {| Id = id; Kind = kind; Repeat = repeat; Thing = name; Input = input; End = ends; State = holder
                           Page = played |> Result.toOption
                           Seconds = clock.Elapsed.TotalSeconds |}
                })

        return SetRun.finish run {| Turns = outcomes.Length |} {| AsTheLineWants = outcomes |> List.filter (fun one -> one.State = (if one.End = "place" then "place" else one.End)) |> List.length; Of = outcomes.Length |}
    }

if Array.contains "--check" fsi.CommandLineArgs then printfn "%d lines build" lines.Length
else work.GetAwaiter().GetResult() |> ignore
