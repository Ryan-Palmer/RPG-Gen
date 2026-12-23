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
| [ "count"; folder; from ] ->
    // What code can count, on every round page of the stories that are not scripted fights.
    let runs =
        Directory.GetDirectories folder
        |> Array.filter (fun path -> let name = Path.GetFileName path in name.Length > 8 && System.String.CompareOrdinal(name.Substring(0, 8), from) >= 0 && File.Exists(Path.Combine(path, "pages.jsonl")))
        |> Array.Parallel.collect (fun path -> match Images.readSet (Path.Combine(path, "pages.jsonl")) with Ok set -> List.toArray set | Error _ -> [||])
        |> Array.distinctBy (fun (_, _, pages) -> pages |> List.filter _.Round.IsSome |> List.map _.Narration)

    for title, stories in [ "scripted fights", runs |> Array.filter (fun (name, _, _) -> scripted.Contains name); "other stories", runs |> Array.filter (fun (name, _, _) -> not (scripted.Contains name)) ] do
        let rounds =
            stories
            |> Array.toList
            |> List.collect (fun (_, _, pages) ->
                let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                List.zip (worlds |> List.take pages.Length) pages |> List.filter (fun (_, page) -> page.Round.IsSome))

        let isHero (world: World) id = List.contains id world.Party
        let share ups downs = $"{ups} of {downs} ({100.0 * float ups / float (max 1 downs):F0}%%)"
        let quiet event = (match event with Damaged(_, amount, _, _, _) -> amount = 0 | RoundBegan _ | ZoneChanged _ | TimeAdvanced _ | DeathSaveRolled _ | RoundTimerSet _ | RoundTimerCleared _ -> true | _ -> false)
        printfn $"\n== {title}: {rounds.Length} round pages"
        printfn $"nobody hurt and nothing changed: {share (rounds |> List.filter (fun (_, page) -> page.Events |> List.forall quiet) |> List.length) rounds.Length}"
        let kinds = rounds |> List.collect (fun (_, page) -> page.Events |> List.map (fun event -> event.ToString().Split([| ' '; '\n' |])[0]) |> List.distinct) |> List.countBy id |> List.sortByDescending snd
        printfn "events, by pages: %A" kinds
        let attacks side = rounds |> List.collect (fun (world, page) -> page.Rolls |> List.choose (function Attacked(who, _, _, roll, _, hit, _, _) when isHero world who = side -> Some(roll.Advantage, hit) | _ -> None))
        for name, side in [ "heroes", true; "foes", false ] do
            let all = attacks side
            printfn $"{name}: {all.Length} attacks, hit {share (all |> List.filter snd |> List.length) all.Length}, Disadvantage {share (all |> List.filter (fst >> (=) Disadvantage) |> List.length) all.Length}, Advantage {share (all |> List.filter (fst >> (=) Advantage) |> List.length) all.Length}"
        let conditions =
            rounds |> List.collect (fun (world, page) -> let after = Evolve.fold world (Evolve.pageEvents page) in after.Party |> List.collect (fun id -> after.Characters[id].Conditions |> Map.toList |> List.map fst)) |> List.countBy id |> List.sortByDescending snd
        printfn "heroes' conditions, by hero and page: %A of %d" conditions (rounds |> List.sumBy (fun (world, _) -> world.Party.Length))
        let turns = rounds |> List.sumBy (fun (world, page) -> page.Rolls |> List.filter (function Skipped(who, _) | DeathSave(who, _, _) -> isHero world who | _ -> false) |> List.length)
        printfn $"hero turns lost to being down: {share turns (rounds |> List.sumBy (fun (world, _) -> world.Party.Length))}"
        let orders = rounds |> List.collect (fun (world, page) -> page.Actions |> List.filter (fun act -> isHero world act.Actor) |> List.map (fun act -> kindOf act.Kind)) |> List.countBy id |> List.sortByDescending snd
        printfn "hero orders: %A" orders

        // Why a hero's order was refused, with the names taken out.
        let reasons =
            rounds
            |> List.collect (fun (world, page) ->
                let after = Evolve.fold world (Evolve.pageEvents page)
                let plain (reason: string) =
                    let names = [ for one in after.Characters.Values -> one.Name ] @ [ for item in after.Items.Values -> item.Name ]
                    names |> List.sortByDescending _.Length |> List.fold (fun (text: string) name -> if name = "" then text else text.Replace(name, "X")) reason
                page.Rolls |> List.choose (function Refused(who, reason) when isHero world who -> Some(plain reason) | _ -> None))
        printfn $"refused hero orders: {reasons.Length}"
        for reason, count in reasons |> List.countBy id |> List.sortByDescending snd |> List.truncate 14 do printfn $"  {count} {reason}"

        // A hero who fell in the first round before their own turn.
        let firsts = rounds |> List.filter (fun (_, page) -> page.Round = Some 1)
        let early =
            firsts
            |> List.filter (fun (world, page) ->
                world.Party |> List.exists (fun id ->
                    world.Characters[id].Life = Alive
                    && page.Rolls |> List.exists (function DeathSave(who, _, _) -> who = id | Skipped(who, reason) -> who = id && (reason = "down" || reason = "dead" || reason = "stable") | _ -> false)))
        printfn $"fights in which a hero fell before their first turn: {share early.Length firsts.Length}"

        // A won check or contest that was not about a companion's wounds: did any event but the blows' follow on the page?
        let won =
            rounds
            |> List.choose (fun (world, page) ->
                let wins = page.Rolls |> List.filter (function Checked(who, SkillCheck _, _, _, true) | Contested(who, _, _, _, true) | Checked(who, AbilityCheck _, _, _, true) -> isHero world who | _ -> false)
                if wins.IsEmpty then None
                else
                    let blows event = quiet event || (match event with Damaged _ | LifeChanged _ | FightBegan _ | ConditionAdded(_, (Prone | Unconscious), _) | ConditionRemoved(_, Prone) | XpGained _ | LevelGained _ -> true | _ -> false)
                    Some(page.Events |> List.exists (blows >> not)))
        printfn $"pages with a won check or contest: {won.Length}; something other than the blows changed on {share (won |> List.filter id |> List.length) won.Length}"
| _ -> failwith "list, write or count"
