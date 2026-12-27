// #541, the cause: for each foe that a page made next door, every page from its making on: the place the Resolver asked for (first and
// final answer), the beat, the fact the page's writer was given, and the page. No model.
//   dotnet fsi spikes/outside-foes-541/pages.fsx <want.json> <out.json>
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Want = { N: int; Run: string; Story: string; Foe: string; Made: int; To: int }

let orFail result = result |> Result.defaultWith (fun error -> failwith $"{error}")

let turnsOf =
    let cache = System.Collections.Concurrent.ConcurrentDictionary<string, Saved.Turn list>()
    let read (run: string) =
        RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" |> orFail |> List.collect (fun story -> Saved.turns (run, story) |> List.ofSeq)
    fun run -> cache.GetOrAdd(run, read)

let found =
    [ for want in File.ReadAllText fsi.CommandLineArgs[1] |> Json.deserialize<Want list> |> orFail do
          let story = turnsOf want.Run |> List.filter (fun turn -> turn.Story = want.Story)
          let makes (page: Page) = page.Events |> List.exists (function CharacterCreated foe -> foe.Name = want.Foe | _ -> false)
          let made = story |> List.filter (fun turn -> makes turn.Page && turn.Page.Number <= max want.Made want.To) |> List.tryLast
          match made with
          | None -> printfn $"{want.N}: not made on a page"
          | Some made ->
              let placeIn (ops: Op list) =
                  ops |> List.tryPick (function CreateCharacter spec when Names.nameKey spec.Name = Names.nameKey want.Foe -> Some $"{spec.Attitude} {spec.Place}" | _ -> None)
              for turn in story |> List.filter (fun turn -> turn.Page.Number >= made.Page.Number && turn.Page.Number <= max want.To made.Page.Number) do
                  let world = turn.After
                  let foe = world.Characters.Values |> Seq.tryFind (fun one -> one.Name = want.Foe)
                  {| N = want.N; Page = turn.Page.Number; First = turn.Page.Number = made.Page.Number
                     FirstAsk = turn.Page.FirstOps |> Option.bind placeIn; Asked = placeIn turn.Page.Requested
                     Errors = turn.Page.FirstRejected |> Option.defaultValue [] |> List.filter (fun no -> (placeIn [ no.Op ]).IsSome) |> List.collect _.Errors
                     At = foe |> Option.bind (fun foe -> world.Locations.TryFind foe.Location) |> Option.map _.Name
                     Began = turn.Before.Locations[turn.Before.PartyLocation].Name; Party = world.Locations[world.PartyLocation].Name
                     Moved = turn.Page.Requested |> List.exists (function MoveParty _ -> true | CreateLocation place -> place.PartyEntersNow | _ -> false)
                     NewPlace = turn.Page.Requested |> List.exists _.IsCreateLocation
                     Look = foe |> Option.map _.Description
                     Input = turn.Page.Input; Before = (if turn.Earlier.IsEmpty then "" else (List.last turn.Earlier).Narration); Beat = turn.Page.Beat; Told = turn.Page.Narration |} ]

File.WriteAllText(fsi.CommandLineArgs[2], Json.serialize found)
printfn $"{found.Length} pages"
