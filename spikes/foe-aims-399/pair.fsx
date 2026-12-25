/// #399: the play test made ready for the blind readers (reader.md), what code can count, and the score of their sheets (no model).
///   dotnet fsi spikes/foe-aims-399/pair.fsx sheets <head run> <new run> <out folder>   the pair: marks 1 to 4, 6 and 7
///   dotnet fsi spikes/foe-aims-399/pair.fsx count <run>[,<run>...]                      length, seconds and lines of any runs
///   dotnet fsi spikes/foe-aims-399/pair.fsx speed <head run> <new run>                  mark 7 on the pages that both played
///   dotnet fsi spikes/foe-aims-399/pair.fsx rob <new run> <out folder>                  the robberies: marks 9 and 10
///   dotnet fsi spikes/foe-aims-399/pair.fsx score <out folder>                          the pair's sheets
/// The files hold stories' text: keep them out of the repo.
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Round = { Before: World; Page: Page; After: World }

/// `run`: one run, or several joined by a plus.
let private storiesOfOne run =
    match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
    | Ok stories -> stories
    | Error error -> failwithf "%A" error

let storiesOf (run: string) = run.Split (char 43) |> Array.toList |> List.collect storiesOfOne

let startOf =
    [ "rounds-3"; "rounds-4"; "rounds-aims"; "rounds-aims-four"; "rounds-aims-tune"; "rounds-rob"; "rounds-talk-1"; "rounds-talk-2" ]
    |> List.collect (fun set -> Runner.loadScenarios (Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "evals", "scenarios", set)))
    |> List.map (fun scenario -> scenario.Name, scenario.From |> Option.map _.Page |> Option.defaultValue 0)
    |> Map.ofList

/// The rounds that the run played: those after the saved pages.
let rounds scenario (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    List.zip (List.pairwise worlds) pages
    |> List.filter (fun (_, page) -> page.Round.IsSome && page.Number > startOf[scenario])
    |> List.map (fun ((before, after), page) -> { Before = before; Page = page; After = after })

let foesOf round =
    round.Before.Combat
    |> Option.orElse (round.Page.Events |> List.tryPick (function FightBegan fight -> Some fight | _ -> None))
    |> Option.map (fun fight -> fight.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.map (fun one -> round.After.Characters[one.Id]))
    |> Option.defaultValue []

let timing (name: string) round = round.Page.Timings |> Map.tryFind name |> Option.defaultValue 0.0
let words (text: string) = Regex.Matches(text, @"[\w'’-]+").Count
let median (values: float list) = if values.IsEmpty then nan else (List.sort values)[values.Length / 2]
let place round id = round.After.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue "?"

/// The changes that the log holds, in words. The aims are left out: they would tell the arms apart.
let changes round =
    let name id = Slice.name round.After id

    [ for event in round.Page.Events do
          match event with
          | CombatantLeft(who, how) -> $"{name who} left the fight ({how})"
          | CharacterMoved(who, toward) -> $"{name who} went to {place round toward}"
          | PartyMoved(toward, _) -> $"the party went to {place round toward}"
          | PurseTaken(robber, hero, gold) -> $"{name robber} took {gold} gold from {name hero}"
          | PurseReturned(robber, hero, gold) -> $"{name hero} has {gold} gold back from {name robber}"
          | GoldChanged(who, gold) -> $"{name who} {gold} gold"
          | ItemTransferred(item, toward) -> $"{round.After.Items[item].Name} is now {toward}"
          | AttitudeChanged(who, how) -> $"{name who} is now {how}"
          | FightEnded _ -> "the fight ended"
          | _ -> ()
      for one in round.After.Characters.Values do
          match round.Before.Characters.TryFind one.Id |> Option.map _.Life, one.Life with
          | was, Dead when was <> Some Dead -> $"{one.Name} died"
          | was, Down when was <> Some Down && was <> Some Dead -> $"{one.Name} fell unconscious"
          | _ -> () ]

let text round =
    let health (one: Character) = $"{one.Name} {one.Hp.Current}/{one.Hp.Max} {one.Life}"

    [ $"=== Page {round.Page.Number}, round {round.Page.Round.Value}"
      $"PLAYER WROTE: {round.Page.Input}"
      "ORDERS PLAYED:"
      yield! round.Page.Actions |> List.map (fun act -> $"  {Slice.name round.After act.Actor}: {act.Intent}")
      "DICE:"
      Slice.rolls round.After round.Page.Rolls
      yield! changes round |> List.map ((+) "CHANGE: ")
      "PARTY AFTER: " + (World.heroes round.After |> List.map health |> String.concat ", ")
      "FOES AFTER: " + (foesOf round |> List.map health |> String.concat ", ")
      "THE PAGE:"
      round.Page.Narration
      "" ]

let before own (pages: Page list) =
    pages
    |> List.tryFind (fun page -> page.Number = own.Page.Number - 1)
    |> Option.map (fun page -> [ $"=== Page {page.Number}: THE PAGE BEFORE"; page.Narration; "" ])
    |> Option.defaultValue []

/// What code counts of an arm.
let count name (own: (string * Round list) list) =
    let played = own |> List.collect snd
    let first = own |> List.choose (snd >> List.tryHead)
    let sum key = played |> List.sumBy (timing key)
    let good = played |> List.filter (fun round -> let count = words round.Page.Narration in count >= 90 && count <= 160)
    printfn "%s: %d fights, %d pages" name own.Length played.Length
    printfn "  words median %.0f; 90 to 160 in %d of %d (%.1f%%)" (played |> List.map (fun round -> float (words round.Page.Narration)) |> median) good.Length played.Length (100.0 * float good.Length / float (max 1 played.Length))
    printfn "  seconds p50 %.2f; first pages p50 %.2f; aim question p50 %.2f where asked" (played |> List.map (timing "total") |> median) (first |> List.map (timing "total") |> median) (played |> List.map (timing "aimcheck") |> List.filter ((<) 0.0) |> median)
    printfn "  lines told %.0f, dropped %.0f, added by code %.0f; purse orders dropped %.0f" (sum "replied") (sum "replydropped") (sum "replyadded") (sum "pursedropped")
    let talkers = own |> List.filter (fun (_, rounds) -> rounds |> List.exists (fun round -> foesOf round |> List.exists (fun foe -> Srd.talks foe.StatBlock)))
    let spoke = talkers |> List.filter (fun (_, rounds) -> rounds |> List.sumBy (timing "replied") > 0.0)
    printfn "  fights with a foe who can talk %d, a foe speaks in %d; purse taken in %d fights" talkers.Length spoke.Length (own |> List.filter (fun (_, rounds) -> rounds |> List.exists (fun round -> round.Page.Events |> List.exists _.IsPurseTaken)) |> List.length)
    played |> List.collect (fun round -> round.Page.Events) |> List.choose (function FoeAimed(_, aim) -> Some $"{aim}" | _ -> None) |> List.countBy id |> printfn "  aims given %A"

let fightsOf run =
    storiesOf run
    |> List.map (fun (scenario, seed, pages) -> scenario, seed, pages, rounds scenario pages)
    |> List.filter (fun (_, _, _, own) -> not own.IsEmpty)

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "count"; runs ] ->
    for run in runs.Split ',' do
        fightsOf run |> List.map (fun (scenario, _, _, own) -> scenario, own) |> count run
| [ "sheets"; head; fresh; out ] ->
    let random = Random 399

    let stories =
        [ for arm, run in [ "head", head; "new", fresh ] do
              for scenario, seed, pages, own in fightsOf run -> arm, scenario, seed, pages, own ]

    for arm in [ "head"; "new" ] do
        stories |> List.filter (fun (one, _, _, _, _) -> one = arm) |> List.map (fun (_, scenario, _, _, own) -> scenario, own) |> count arm

    let files =
        stories
        |> List.sortBy (fun _ -> random.Next())
        |> List.mapi (fun index (arm, scenario, seed, pages, own) ->
            let group, file = string ("AB"[index % 2]), $"p{index + 1:D3}"
            let folder = Path.Combine(out, group)
            Directory.CreateDirectory folder |> ignore
            File.WriteAllText(Path.Combine(folder, file + ".txt"), before own.Head pages @ List.collect text own |> String.concat "\n")

            let kind =
                match foesOf own.Head with
                | foes when foes |> List.exists (fun foe -> Srd.talks foe.StatBlock) -> "talker"
                | foes when foes |> List.exists (fun foe -> Srd.temperament foe.StatBlock = Srd.Pack) -> "beast"
                | _ -> "mindless"

            let rows =
                [ for round in own do
                      $"{file}\t{round.Page.Number}\tresult\t\t"
                      $"{file}\t{round.Page.Number}\tfoe\t\t"
                  $"{file}\t-\taim\t\t" ]

            group, rows, $"{file}\t{arm}\t{scenario}\t{seed}\t{kind}")

    for group, own in files |> List.groupBy (fun (group, _, _) -> group) do
        for reader in [ "1"; "2" ] do
            File.WriteAllLines(Path.Combine(out, $"{group}{reader}.tsv"), own |> List.collect (fun (_, rows, _) -> rows))

    File.WriteAllLines(Path.Combine(out, "key.tsv"), files |> List.map (fun (_, _, key) -> key))
| [ "speed"; head; fresh ] ->
    // Mark 7: the pages that both arms played, by fight and page number.
    let seconds run =
        fightsOf run |> List.collect (fun (scenario, seed, _, own) -> own |> List.map (fun round -> (scenario, seed, round.Page.Number), timing "total" round)) |> Map.ofList

    let head, fresh = seconds head, seconds fresh
    let gaps = [ for page in head.Keys do match fresh.TryFind page with Some time -> time - head[page] | None -> () ]
    printfn "p50 head %.2f, new %.2f; %d pages in both, median difference %.2f s" (median (List.ofSeq head.Values)) (median (List.ofSeq fresh.Values)) gaps.Length (median gaps)
| [ "score"; out ] ->
    let cells path = File.ReadAllLines path |> Array.map _.Split('\t') |> Array.toList
    let key = cells (Path.Combine(out, "key.tsv")) |> List.map (fun row -> row[0], (row[1], row[4])) |> Map.ofList

    let judged =
        [ for group in [ "A"; "B" ] do
              yield! List.zip (cells (Path.Combine(out, group + "1.tsv"))) (cells (Path.Combine(out, group + "2.tsv"))) ]

    for one, two in judged do
        if Array.truncate 3 one <> Array.truncate 3 two then
            failwith $"the rows differ: {one[0]} {one[1]}"

        for row in [ one; two ] do
            let allowed =
                match row[2] with
                | "aim" -> [ "yes"; "only-strikes"; "wrong" ]
                | "result" -> [ "ok"; "wrong" ]
                | _ -> [ "ok"; "extra"; "broken" ]

            if not (List.contains row[3] allowed) then
                failwith $"{row[0]} page {row[1]} {row[2]}: '{row[3]}'"

    for arm in [ "head"; "new" ] do
        let own kind = judged |> List.filter (fun (one, _) -> fst key[one[0]] = arm && one[2] = kind)
        let both kind test = own kind |> List.filter (fun (one, two) -> test one[3] && test two[3])
        let aims = both "aim" ((=) "yes")
        printfn "%s: mark 1, a foe with an aim, both readers: %d of %d" arm aims.Length (own "aim").Length

        for kind in [ "talker"; "beast"; "mindless" ] do
            let these rows = rows |> List.filter (fun (one: string array, _) -> snd key[one[0]] = kind) |> List.length
            printfn "    %s: %d of %d" kind (these aims) (these (own "aim"))

        for mark, kind in [ "mark 2, a result told wrongly", "result"; "mark 3, a foe does what the log lacks or breaks its word", "foe" ] do
            let bad = both kind ((<>) "ok")
            let either = own kind |> List.filter (fun (one, two) -> one[3] <> "ok" || two[3] <> "ok")
            printfn "%s: %s: both %d of %d pages, either %d" arm mark bad.Length (own kind).Length either.Length

            for one, two in bad do
                printfn "    %s p%s | %s | %s" one[0] one[1] one[4] two[4]
| [ "rob"; fresh; out ] ->
    let fights = fightsOf fresh
    fights |> List.map (fun (scenario, _, _, own) -> scenario, own) |> count fresh
    Directory.CreateDirectory out |> ignore

    let rows =
        fights
        |> List.mapi (fun index (scenario, _, pages, own) ->
            let file = $"r{index + 1:D2}"

            // Only what a reader of the book sees, and who is who.
            let lines =
                [ "THE HEROES: " + (World.heroes own.Head.Before |> List.map _.Name |> String.concat ", ")
                  "THEIR FOES: " + (foesOf own.Head |> List.map _.Name |> String.concat ", ")
                  ""
                  yield! before own.Head pages
                  for round in own do
                      $"=== Page {round.Page.Number}"
                      round.Page.Narration
                      "" ]

            File.WriteAllText(Path.Combine(out, file + ".txt"), String.concat "\n" lines)

            // The truth, for the score by hand.
            let truth =
                [ $"{file} = {scenario}"
                  for round in own do
                      for change in changes round do
                          $"  p{round.Page.Number}: {change}"
                      for robber in round.After.Stolen.Keys do
                          let here = round.After.Characters[robber].Location = round.After.PartyLocation
                          $"  p{round.Page.Number}: {Slice.name round.After robber} has the gold and is here at the end: {here}" ]

            let sheet =
                [ $"{file}\t-\twho\t\t"
                  $"{file}\t-\twhere\t\t"
                  for round in own do
                      $"{file}\t{round.Page.Number}\tother\t\t"
                      $"{file}\t{round.Page.Number}\tthere\t\t"
                      $"{file}\t{round.Page.Number}\tback\t\t" ]

            truth, sheet)

    File.WriteAllLines(Path.Combine(out, "truth.txt"), rows |> List.collect fst)

    for reader in [ "1"; "2" ] do
        File.WriteAllLines(Path.Combine(out, $"R{reader}.tsv"), rows |> List.collect snd)
| _ -> printfn "sheets | count | score | rob: see the head of this file"
