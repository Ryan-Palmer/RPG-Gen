/// The `stays` command (#582, docs/design/companions-wait.md): who waits here, and who comes along, once the player has
/// written a line? Every line is read as play reads it: code's plain cases, then the question about whoever is left. One scene:
/// Magnus and Hilde are companions of Mira and Bram. Prints ids and odds, never a line's text.
module RPGGen.Eval.StaysCommand

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

/// `Waiting`: who was told to wait here before the line. `Stays`: who is to wait here after it.
type Item =
    { Id: string
      Kind: string
      Input: string
      Waiting: string list
      Stays: string list }

type Outcome =
    {
        Item: Item
        Repeat: int
        /// How many people were asked about.
        Asked: int
        Odds: Map<string, float> option list
        Stay: string list
    }

let private names = [ "Hilde"; "Magnus" ]

let problems (items: Item list) =
    [ for id, count in items |> List.countBy _.Id do
          if count > 1 then
              $"{id}: used {count} times"
      for item in items do
          for name in item.Waiting @ item.Stays do
              if not (List.contains name names) then
                  $"{item.Id}: nobody is called {name}" ]

let private idOf (name: string) = CharacterId(name.ToLowerInvariant())

let private scene (waiting: string list) =
    let start =
        Setup.opening Samples.compass
        |> Result.defaultWith (failwithf "opening: %A")
        |> Evolve.fold Evolve.empty

    let companion name pronouns =
        CompanionJoined
            { start.Characters[CharacterId "bram"] with
                Id = idOf name
                Name = name
                Pronouns = Some pronouns
                Joined = Some start.Clock }

    Evolve.fold
        start
        [ companion "Hilde" Pronouns.She
          companion "Magnus" Pronouns.He
          for name in waiting do
              WaitSet(idOf name, Some start.PartyLocation) ]

/// Who waits after the line, given what the answers about it brought.
let private stay (world: World) (item: Item) asked =
    let after = Evolve.fold world (Escorted.waiting [] world item.Input asked)

    names |> List.filter (fun name -> Escorted.isWaiting after after.Characters[idOf name])

/// Left behind though nobody said so; taken along though told to wait.
let leftBehind (outcome: Outcome) = List.except outcome.Item.Stays outcome.Stay
let takenAlong (outcome: Outcome) = List.except outcome.Stay outcome.Item.Stays

/// Lines of each kind: how many, right in every repeat, somebody wrongly left or taken along in any.
let summary (outcomes: Outcome list) =
    outcomes
    |> List.groupBy _.Item.Kind
    |> List.map (fun (kind, own) ->
        let lines = own |> List.groupBy _.Item.Id |> List.map snd
        let count test = lines |> List.filter test |> List.length

        {| Kind = kind
           Lines = lines.Length
           Right = count (List.forall (fun one -> (leftBehind one).IsEmpty && (takenAlong one).IsEmpty))
           LeftBehind = count (List.exists (leftBehind >> List.isEmpty >> not))
           TakenAlong = count (List.exists (takenAlong >> List.isEmpty >> not))
           Asked = lines |> List.sumBy (fun line -> line.Head.Asked) |})

let private shown (outcome: Outcome) =
    let isRight = (leftBehind outcome).IsEmpty && (takenAlong outcome).IsEmpty

    let odds =
        outcome.Odds
        |> List.map (Option.map Json.serialize >> Option.defaultValue "no odds")
        |> String.concat " / "

    let mark = if isRight then "ok  " else "MISS"
    $"r{outcome.Repeat} {mark} {outcome.Item.Id} {outcome.Item.Kind} stays %A{outcome.Stay} asked {outcome.Asked} {odds}"

/// `check`: code alone, with no question; no model.
let run (set: string) (check: bool) (repeats: int) (label: string) =
    match
        Json.deserialize<Item list>(File.ReadAllText(Path.Combine(Context.repoRoot, "evals", "stays", set + ".json")))
    with
    | Error error -> failwith $"{set}: {error}"
    | Ok items ->
        let outcome item repeat odds asked =
            let world = scene item.Waiting

            { Item = item
              Repeat = repeat
              Asked = (Escorted.unsure world item.Input).Length
              Odds = odds
              Stay = stay world item asked }

        SetRun.whenSound (problems items) (fun () ->
            task {
                if check then
                    let outcomes = items |> List.map (fun item -> outcome item 1 [] [])
                    outcomes |> List.iter (shown >> printfn "%s")
                    summary outcomes |> List.iter (printfn "%A")
                    return 0
                else
                    let! run = SetRun.start "stays" set $"{items.Length} lines" repeats label

                    let! outcomes =
                        items
                        |> SetRun.ask run (fun repeat item ->
                            task {
                                let! events, answers =
                                    Interpret.staysHere
                                        run.Engine
                                        []
                                        (scene item.Waiting)
                                        item.Input
                                        CancellationToken.None

                                let found = outcome item repeat (answers |> List.map fst) events
                                printfn "%s" (shown found)
                                return found
                            })

                    return SetRun.finish run (summary outcomes) (summary outcomes)
            })
