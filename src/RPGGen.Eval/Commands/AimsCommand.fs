/// The `aims` command (#399): what a kind of foe wants, asked as play asks it, at the start of saved fights. A set file holds
/// only where each fight is; the runs are not committed. The answers are judged by readers, from the run's `sheet.txt`.
module RPGGen.Eval.AimsCommand

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

/// The page that a fight follows, and the kind of foe asked about (its stat block; "none" without one).
type Item =
    { Run: string
      Scenario: string
      Seed: int
      Page: int
      Kind: string }

type Outcome =
    { Item: Item
      Repeat: int
      Orders: (FoeAim list * Map<string, float> option) list
      Clear: bool
      Given: FoeAim }

/// The world after the item's page, the foes of its kind there in the fight that the next page starts, and the pages so far.
let start (item: Item) =
    let file = Path.Combine(RunsRoot.find Context.repoRoot item.Run, "pages.jsonl")

    match Images.readSet file with
    | Error error -> failwith $"{file}: {error}"
    | Ok stories ->
        let _, _, pages =
            stories |> List.find (fun (scenario, seed, _) -> scenario = item.Scenario && seed = item.Seed)

        let before = pages |> List.filter (fun page -> page.Number <= item.Page)
        let world = Evolve.ofPages before

        let fight =
            world.Combat
            |> Option.orElse (
                pages
                |> List.tryFind (fun page -> page.Number = item.Page + 1)
                |> Option.bind (fun page ->
                    page.Events
                    |> List.tryPick (function
                        | FightBegan fight -> Some fight
                        | _ -> None))
            )

        let foes =
            fight
            |> Option.map (fun fight ->
                fight.Order
                |> List.filter (fun one -> one.Side = FoeSide)
                |> List.choose (fun one -> world.Characters.TryFind one.Id)
                |> List.filter (fun foe -> Option.defaultValue "none" foe.StatBlock = item.Kind))
            |> Option.defaultValue []

        world, foes, before

let private setFile (set: string) = Path.Combine(Context.repoRoot, "evals", "aims", set + ".json")

let load (set: string) : Item list =
    match Json.deserialize<Item list>(File.ReadAllText(setFile set)) with
    | Ok items -> items
    | Error error -> failwith $"{setFile set}: {error}"

/// `check`: every item is found and has a question; no model. Prints kinds and answers, never a story's text.
let run (set: string) (check: bool) (repeats: int) (label: string) =
    let items = load set |> List.map (fun item -> item, start item)

    let problems =
        [ for item, (_, foes, _) in items do
              match foes with
              | [] -> $"{item.Run} {item.Scenario} s{item.Seed} p{item.Page}: no {item.Kind}"
              | foe :: _ when (Aims.mayWant foe).Length < 2 -> $"{item.Kind}: no question"
              | _ -> () ]

    SetRun.whenSound problems (fun () ->
        task {
            if check then
                printfn "%d kinds of foe: %A" items.Length (items |> List.countBy (fun (item, _) -> item.Kind))
                return 0
            else
                let! run = SetRun.start "aims" set $"{items.Length} kinds of foe" repeats label

                let! outcomes =
                    items
                    |> SetRun.ask run (fun repeat (item, (world, foes, pages)) ->
                        task {
                            let! aim, orders, _ =
                                SideQuestions.askAim
                                    run.Engine
                                    world
                                    foes
                                    (AskPerson.aim world foes.Head.Id)
                                    (List.last pages).Narration
                                    CancellationToken.None

                            let firsts =
                                orders
                                |> List.map (fun order ->
                                    Creatures.shares [ order ] |> Option.map (List.maxBy snd >> fst))
                                |> List.distinct

                            let outcome =
                                { Item = item
                                  Repeat = repeat
                                  Orders = orders
                                  Clear = firsts.Length = 1 && firsts.Head.IsSome
                                  Given = aim }

                            printfn $"r{repeat} {item.Kind}: %A{aim} clear={outcome.Clear}"
                            return outcome
                        })

                // For the readers: the question as asked, and the answer given. Out of the repo, as the run is.
                let sheet =
                    List.zip (items |> List.map snd) (outcomes |> List.truncate items.Length)
                    |> List.mapi (fun index ((world, foes, pages), outcome) ->
                        let asked =
                            AimPrompts.question
                                world
                                foes
                                (AskPerson.aim world foes.Head.Id)
                                (List.last pages).Narration
                                (Aims.mayWant foes.Head)

                        $"===== {index + 1} =====\n{asked}\n\nGIVEN: {AimPrompts.told world (foes |> List.map (fun foe -> foe.Id, outcome.Given))}\n")
                    |> String.concat "\n"

                File.WriteAllText(Path.Combine(run.Folder, "sheet.txt"), sheet)

                let lines =
                    [ $"clear answers: {outcomes |> List.filter _.Clear |> List.length} of {outcomes.Length}"
                      for aim, given in outcomes |> List.countBy _.Given do
                          $"%A{aim}: {given}" ]

                lines |> List.iter (printfn "%s")
                return SetRun.finish run {| Outcomes = outcomes.Length |} lines
        })
