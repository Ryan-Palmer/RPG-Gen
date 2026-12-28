/// The `ransom` command (#531, docs/design/robbers.md section 8): do the player's words give the robbers the gold they ask
/// for? Every line is asked as play asks it, of one scene: Rask and another robber ask Mira and Bram for 13 gold. Prints ids
/// and odds, never a line's text.
module RPGGen.Eval.RansomCommand

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

/// `Kind`: what sort of line. `Label`: PAYS or NOT.
type Item =
    { Id: string
      Kind: string
      Input: string
      Label: string }

type Outcome =
    { Item: Item
      Repeat: int
      Odds: Map<string, float> option list
      Pays: bool }

let problems (items: Item list) =
    [ for id, count in items |> List.countBy _.Id do
          if count > 1 then
              $"{id}: used {count} times"
      for item in items do
          if item.Label <> "PAYS" && item.Label <> "NOT" then
              $"{item.Id}: unknown label {item.Label}"

          if item.Input.Trim() = "" then
              $"{item.Id}: no words" ]

/// The fight in its second round, with the demand open.
let private scene =
    let start =
        Setup.opening Samples.compass
        |> Result.defaultWith (failwithf "opening: %A")
        |> Evolve.fold Evolve.empty

    let mira, bram = CharacterId "mira", CharacterId "bram"

    let robber name =
        { start.Characters[mira] with
            Id = CharacterId(name: string)
            Name = name.Substring(0, 1).ToUpperInvariant() + name.Substring 1
            Kind = NonPlayer
            Attitude = Hostile
            Concept = "a robber"
            StatBlock = Some "bandit" }

    let robbers = [ robber "rask"; robber "odo" ]

    let one id side zone initiative =
        { Id = id
          Side = side
          Initiative = initiative
          Zone = zone }

    let gold = 25 - start.Characters[bram].Purse

    Evolve.fold
        start
        ((robbers |> List.map CharacterCreated)
         @ [ GoldChanged(mira, -start.Characters[mira].Purse)
             GoldChanged(bram, gold)
             FightBegan
                 { Round = 2
                   Order =
                     [ one mira PartySide None 20; one bram PartySide None 19 ]
                     @ (robbers |> List.map (fun robber -> one robber.Id FoeSide (Some Close) 5))
                   Timers = []
                   StartedOnPage = 1
                   Fled = None
                   Edges = None } ]
         @ (robbers |> List.map (fun robber -> FoeAimed(robber.Id, FoeAim.Rob)))
         @ [ RansomAsked(robbers.Head.Id, 13) ])

/// Lines of each label and kind: how many, how many were read as paying in every repeat, how many in any.
let summary (outcomes: Outcome list) =
    outcomes
    |> List.groupBy (fun outcome -> outcome.Item.Label, outcome.Item.Kind)
    |> List.map (fun ((label, kind), own) ->
        let lines = own |> List.groupBy _.Item.Id |> List.map (snd >> List.map _.Pays)

        {| Label = label
           Kind = kind
           Lines = lines.Length
           Always = lines |> List.filter (List.forall id) |> List.length
           Ever = lines |> List.filter (List.exists id) |> List.length |})

/// `check`: the set's own checks and its counts, no model.
let run (set: string) (check: bool) (repeats: int) (label: string) =
    match
        Json.deserialize<Item list>(File.ReadAllText(Path.Combine(Context.repoRoot, "evals", "ransom", set + ".json")))
    with
    | Error error -> failwith $"{set}: {error}"
    | Ok items ->
        SetRun.whenSound (problems items) (fun () ->
            task {
                match check, Ransom.stands scene with
                | _, None -> return failwith "the scene has no open demand"
                | true, _ ->
                    for (label, kind), own in items |> List.countBy (fun item -> item.Label, item.Kind) |> List.sort do
                        printfn "%-5s %-14s %3d lines" label kind own

                    return 0
                | false, Some ransom ->
                    let! run = SetRun.start "ransom" set $"{items.Length} lines" repeats label

                    let! outcomes =
                        items
                        |> SetRun.ask run (fun repeat item ->
                            task {
                                let! pays, answers =
                                    Interpret.paysRansom run.Engine scene ransom item.Input CancellationToken.None

                                let odds = answers |> List.map fst
                                let mark = if pays <> (item.Label = "PAYS") then "MISS" else "ok  "

                                let shown =
                                    odds
                                    |> List.map (Option.map Json.serialize >> Option.defaultValue "no odds")
                                    |> String.concat " / "

                                printfn $"r{repeat} {mark} {item.Id} {item.Label} pays {pays} {shown}"

                                return
                                    { Item = item
                                      Repeat = repeat
                                      Odds = odds
                                      Pays = pays }
                            })

                    return SetRun.finish run (summary outcomes) (summary outcomes)
            })
