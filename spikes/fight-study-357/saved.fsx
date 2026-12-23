// #357: the fights in saved runs (no model). Usage:
//   dotnet fsi spikes/fight-study-357/saved.fsx list <runs folder> <from yyyymmdd>          one line for each fight, as TSV
//   dotnet fsi spikes/fight-study-357/saved.fsx write <chosen.tsv> <out folder>              one readable file for each chosen fight
// The written files hold the stories' text, so they stay out of the repo.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let scripted = set [ "bell-bandits"; "compass-wolves"; "greyhollow-goblins" ]

type Saved =
    { Run: string
      Scenario: string
      Seed: int
      First: int // the first round's page
      Last: int
      Foes: string list
      Level: int
      Health: float // the party's at the start
      Heroes: int
      Rounds: int
      End: string
      Downs: int
      Defaulted: int
      Orders: string list }

let get' result = match result with Ok value -> value | Error error -> failwithf "%A" error

let kindOf (kind: ActionKind) = (kind.ToString().Split([| ' '; '\n'; '(' |])[0])

let fightsOf run (scenario, seed, pages: Page list) =
    let step (world: World, current: Saved option, finished: Saved list) (page: Page) =
        let onEvent (world: World, current: Saved option, finished) event =
            let after = Evolve.evolve world event
            let isHero id = world.Party |> List.contains id

            match event with
            | FightBegan combat ->
                let party = world.Party |> List.map (fun id -> world.Characters[id])

                let fight =
                    { Run = run; Scenario = scenario; Seed = seed; First = page.Number; Last = page.Number
                      Foes =
                        combat.Order
                        |> List.filter (fun one -> one.Side = FoeSide)
                        |> List.map (fun one -> after.Characters[one.Id].StatBlock |> Option.defaultValue "none")
                      Level = Harm.partyLevel after
                      Health = float (party |> List.sumBy _.Hp.Current) / float (party |> List.sumBy _.Hp.Max)
                      Heroes = party.Length; Rounds = 0; End = "running"; Downs = 0; Defaulted = 0; Orders = [] }

                after, Some fight, Option.toList current @ finished
            | LifeChanged(who, life) when isHero who && life <> Alive -> after, current |> Option.map (fun fight -> { fight with Downs = fight.Downs + 1 }), finished
            | FightEnded how -> after, None, (current |> Option.map (fun fight -> { fight with End = string how; Last = page.Number }) |> Option.toList) @ finished
            | _ -> after, current, finished

        let current =
            current

        let world', current', finished' = Evolve.pageEvents page |> List.fold onEvent (world, current, finished)

        let note (fight: Saved) =
            if page.Round.IsSome && page.Number >= fight.First then
                { fight with
                    Rounds = fight.Rounds + 1
                    Last = page.Number
                    Defaulted = fight.Defaulted + (page.Defaulted |> Option.defaultValue []).Length
                    Orders = fight.Orders @ (page.Actions |> List.filter (fun act -> world'.Party |> List.contains act.Actor) |> List.map (_.Kind >> kindOf)) }
            else
                fight

        match current', finished' with
        | Some fight, _ -> world', Some(note fight), finished'
        | None, ended :: rest when ended.Last = page.Number && finished'.Length > finished.Length -> world', None, note ended :: rest
        | _ -> world', None, finished'

    let _, current, finished = pages |> List.fold step (Evolve.empty, None, [])
    Option.toList current @ finished |> List.rev

let line (fight: Saved) =
    [ fight.Run; fight.Scenario; string fight.Seed; string fight.First; string fight.Last; string fight.Heroes; string fight.Level
      $"{fight.Health:F2}"; String.concat "+" fight.Foes; string fight.Rounds; fight.End; string fight.Downs; string fight.Defaulted
      fight.Orders |> List.countBy id |> List.map (fun (kind, count) -> $"{kind} {count}") |> String.concat ", " ]
    |> String.concat "\t"

let health (world: World) (id: CharacterId) =
    let one = world.Characters[id]
    let conditions = one.Conditions |> Map.toList |> List.map (fst >> string)
    $"{one.Name} {one.Hp.Current}/{one.Hp.Max}" + (if conditions.IsEmpty then "" else $""" [{String.concat ", " conditions}]""")

let written (pages: Page list) first last =
    let folder (world: World, out: string list) (page: Page) =
        let after = Evolve.fold world (Evolve.pageEvents page)

        if page.Number < first - 1 || page.Number > last + 1 then
            after, out
        else
            let foes (world: World) =
                match world.Combat with
                | Some fight -> fight.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.map (fun one -> health world one.Id + $" ({world.Characters[one.Id].Life}, {world.Characters[one.Id].Attitude})")
                | None -> []

            let role =
                if page.Number < first then "THE PAGE BEFORE THE FIGHT"
                elif page.Number > last then "THE PAGE AFTER THE FIGHT"
                else "A FIGHT PAGE"

            let rolls = if page.Round.IsSome then Slice.rolls after page.Rolls else ""

            let text =
                [ $"=== Page {page.Number}: {role}" + (page.Round |> Option.map (fun round -> $", round {round}") |> Option.defaultValue "")
                  $"PLAYER WROTE: {page.Input}"
                  if page.Round.IsSome then
                      let given = page.Defaulted |> Option.defaultValue []
                      let orders =
                          page.Actions
                          |> List.map (fun act -> $"  {Id.character act.Actor}: {act.Intent}" + (if List.contains act.Actor given then " [no order given: code's]" else ""))
                      "ORDERS PLAYED:"
                      yield! orders
                      "DICE:"
                      rolls
                  let changed = page.Events |> List.choose (function FightEnded how -> Some $"THE FIGHT ENDED: {how}" | FightBegan _ -> Some "THE FIGHT BEGAN" | LifeChanged(who, life) -> Some $"{Id.character who} is now {life}" | CombatantLeft(who, how) -> Some $"{Id.character who} left the fight: {how}" | AttitudeChanged(who, how) -> Some $"{Id.character who} is now {how}" | _ -> None)
                  yield! changed
                  "PARTY AFTER: " + (after.Party |> List.map (health after) |> String.concat ", ")
                  if not (foes after).IsEmpty then "FOES AFTER: " + String.concat ", " (foes after)
                  "THE PAGE:"
                  page.Narration
                  "" ]

            after, out @ text

    pages |> List.fold folder (Evolve.empty, []) |> snd |> String.concat "\n"

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "list"; folder; from ] ->
    Directory.GetDirectories folder
    |> Array.filter (fun path -> let name = Path.GetFileName path in name.Length > 8 && System.String.CompareOrdinal(name.Substring(0, 8), from) >= 0 && File.Exists(Path.Combine(path, "pages.jsonl")))
    |> Array.sort
    |> Array.Parallel.collect (fun path ->
        match Images.readSet (Path.Combine(path, "pages.jsonl")) with
        | Error _ -> [| "unreadable\t" + path |]
        | Ok set -> set |> List.collect (fun story -> try fightsOf (Path.GetFileName path) story with _ -> []) |> List.map line |> List.toArray)
    |> Array.iter (printfn "%s")
| [ "write"; chosen; out ] ->
    Directory.CreateDirectory out |> ignore
    let runs = "I:/Repos/RPGGen/evals/runs"

    File.ReadAllLines chosen
    |> Array.filter (fun row -> row <> "" && not (row.StartsWith "#"))
    |> Array.Parallel.iter (fun row ->
        let cells = row.Split '\t'
        let name, run, scenario, seed, first, last = cells[0], cells[1], cells[2], int cells[3], int cells[4], int cells[5]
        let _, _, pages = get' (Images.readSet (Path.Combine(runs, run, "pages.jsonl"))) |> List.find (fun (which, number, _) -> which = scenario && number = seed)
        File.WriteAllText(Path.Combine(out, name + ".txt"), written pages first last))
| _ -> failwith "list or write"
