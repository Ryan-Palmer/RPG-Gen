/// The `aims` command (#399): what a kind of foe wants, by code or asked as play asks it, at the start of saved fights. A set file holds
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
    {
        Item: Item
        Repeat: int
        Orders: (FoeAim list * Map<string, float> option) list
        Clear: bool
        /// The block it was given today.
        Block: string option
        Given: FoeAim
        Told: string
    }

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

/// The foes with the stat block that play gives such a creature today (#406): a foe made on a page from before the creature
/// question is asked about now, by play's own steps, and those alike get the answer of the first. The party's budget is left
/// out: a creature gets its own block, however strong.
let private asToday (engine: Shared.Engine) (world: World) (foes: Character list) (pages: Page list) ct =
    task {
        let first = foes.Head

        let isJudged =
            pages
            |> List.exists (fun page ->
                (page.Number = 0 || page.Timings.ContainsKey "creatureasked")
                && page.Events
                   |> List.exists (function
                       | CharacterCreated foe -> foe.Id = first.Id
                       | _ -> false))

        let spec: NewCharacter =
            { Name = first.Name
              Pronouns = first.Pronouns
              Concept = first.Concept
              Visual = first.Visual
              Description = first.Description
              StatBlock = first.StatBlock
              Attitude = first.Attitude
              Place = Place(Id.location first.Location)
              Carrying = [] }

        let before =
            { world with
                Characters = world.Characters.Remove first.Id }

        match (if isJudged then None else Creatures.asked before spec) with
        | None -> return world, foes
        | Some spec ->
            let ask: CreatureStep.Ask<Llm.CallRecord> =
                fun agent rule question answers -> Shared.askOdds engine agent rule question answers ct

            match! CreatureStep.creature ask spec.Name spec.Concept spec.Visual with
            | Some creature, _ ->
                let foes =
                    foes
                    |> List.map (fun foe ->
                        { foe with
                            StatBlock = Some creature.Blocks.Head })

                let characters =
                    foes |> List.fold (fun (known: Map<_, _>) foe -> known.Add(foe.Id, foe)) world.Characters

                return { world with Characters = characters }, foes
            | None, _ -> return world, foes
    }

let private setFile (set: string) = Path.Combine(Context.repoRoot, "evals", "aims", set + ".json")

let load (set: string) : Item list =
    match Json.deserialize<Item list>(File.ReadAllText(setFile set)) with
    | Ok items -> items
    | Error error -> failwith $"{setFile set}: {error}"

/// `check`: every item is found; no model. Prints kinds and answers, never a story's text.
let run (set: string) (check: bool) (repeats: int) (label: string) =
    let items = load set |> List.map (fun item -> item, start item)

    let problems =
        [ for item, (_, foes, _) in items do
              match foes with
              | [] -> $"{item.Run} {item.Scenario} s{item.Seed} p{item.Page}: no {item.Kind}"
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
                            let! world, foes = asToday run.Engine world foes pages CancellationToken.None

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
                                  Clear = orders.IsEmpty || firsts.Length = 1 && firsts.Head.IsSome
                                  Block = foes.Head.StatBlock
                                  Given = aim
                                  Told = AimPrompts.told world (foes |> List.map (fun foe -> foe.Id, aim)) }

                            let block = Option.defaultValue "none" outcome.Block
                            printfn $"r{repeat} {item.Kind} as {block}: %A{aim} clear={outcome.Clear}"
                            return outcome
                        })

                // For the readers: every foe with the same list, and the aim given. Out of the repo, as the run is.
                let sheet =
                    List.zip (items |> List.map snd) (outcomes |> List.truncate items.Length)
                    |> List.mapi (fun index ((world, foes, pages), outcome) ->
                        let story =
                            AimPrompts.scene world foes (AskPerson.aim world foes.Head.Id) (List.last pages).Narration

                        let list =
                            "WHAT AN ENEMY MAY WANT: the party's money; the party gone, kept out or stopped; to eat, or to have at the living; the party dead, wherever it goes."

                        $"===== {index + 1} =====\n{story}\n\n{list}\n\nGIVEN: {outcome.Told}\n")
                    |> String.concat "\n"

                File.WriteAllText(Path.Combine(run.Folder, "sheet.txt"), sheet)

                let lines =
                    [ $"clear answers: {outcomes |> List.filter _.Clear |> List.length} of {outcomes.Length}"
                      for aim, given in outcomes |> List.countBy _.Given do
                          $"%A{aim}: {given}" ]

                lines |> List.iter (printfn "%s")
                return SetRun.finish run {| Outcomes = outcomes.Length |} lines
        })
