// #400: the pair made ready for the blind readers (reader.md), what code can count, and the score of their sheets (no model).
//   dotnet fsi spikes/won-tries-400/pair.fsx sheets <head run, or - for none> <new run> <out folder>
//   dotnet fsi spikes/won-tries-400/pair.fsx score <out folder>
// Files and sheets are split in three groups, A to C, each read by two. They hold stories' text: keep them out of the repo.
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Round = { Before: World; Page: Page; After: World }

let storiesOf arm run =
    if run = "-" then
        []
    else

    match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
    | Ok stories -> stories |> List.map (fun (scenario, seed, pages) -> arm, scenario, seed, pages)
    | Error error -> failwithf "%A" error

/// The rounds that the run played: those after the saved pages, by the scenario's own start.
let startOf =
    [ "rounds-3"; "rounds-4" ]
    |> List.collect (fun set -> Runner.loadScenarios (Path.Combine(Context.repoRoot, "evals", "scenarios", set)))
    |> List.map (fun scenario -> scenario.Name, scenario.From |> Option.map _.Page |> Option.defaultValue 0)
    |> Map.ofList

let rounds scenario (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    List.zip (List.pairwise worlds) pages
    |> List.filter (fun (_, page) -> page.Round.IsSome && page.Number > startOf[scenario])
    |> List.map (fun ((before, after), page) -> { Before = before; Page = page; After = after })

let fightOf round = round.Before.Combat |> Option.orElse round.After.Combat

let tries round =
    round.Before.Party
    |> List.choose (fun who ->
        TryLines.ofTurn
            round.Before
            { Id = TurnId(Id.character who)
              Who = who
              Orders = round.Page.Actions |> List.filter (fun act -> act.Actor = who)
              Rolls = round.Page.Rolls
              Said = None })

/// Who fell, died, gave up or ran, a hero's death too.
let losses round =
    let name id = Slice.name round.After id

    let left =
        round.Page.Events
        |> List.choose (function
            | CombatantLeft(who, how) -> Some(name who, $"{how}".ToLowerInvariant())
            | _ -> None)

    let felled =
        round.After.Characters.Values
        |> Seq.choose (fun one ->
            match round.Before.Characters.TryFind one.Id |> Option.map _.Life, one.Life with
            | was, Dead when was <> Some Dead -> Some(one.Name, "died")
            | was, Down when was <> Some Down && was <> Some Dead -> Some(one.Name, "fell unconscious")
            | _ -> None)
        |> List.ofSeq

    // A foe that the page's ops made no longer Hostile has given up too.
    let gaveUp =
        round.Page.Events
        |> List.choose (function
            | AttitudeChanged(who, how) when how <> Hostile && round.After.Characters[who].Life = Alive && round.After.Characters[who].Attitude <> Hostile ->
                fightOf round
                |> Option.filter (fun fight -> fight.Order |> List.exists (fun one -> one.Id = who && one.Side = FoeSide))
                |> Option.map (fun _ -> name who, "gave up")
            | _ -> None)
        |> List.filter (fun (who, _) -> left |> List.exists (fst >> (=) who) |> not)

    left @ gaveUp @ felled |> List.distinct

/// Whether code wrote the try's line: the beat holds the sentence that `TryLines.line` begins with.
let isCoded round (made: TryLines.Try) =
    // The wording goes by the round: every one of them is tried.
    [ 0..5 ]
    |> List.exists (fun number ->
        let world = { round.After with Combat = fightOf round |> Option.map (fun fight -> { fight with Round = number }) }
        let line = TryLines.line world made "x" []
        round.Page.Beat.Contains(line.Substring(0, line.LastIndexOf " X.").TrimEnd('.')))

let words (text: string) = Regex.Matches(text, @"[\w'’-]+").Count
let median (values: float list) = if values.IsEmpty then nan else (List.sort values)[values.Length / 2]

let text round =
    let health (id: CharacterId) =
        let one = round.After.Characters[id]
        $"{one.Name} {one.Hp.Current}/{one.Hp.Max} {one.Life}"

    [ $"=== Page {round.Page.Number}, round {round.Page.Round.Value}"
      $"PLAYER WROTE: {round.Page.Input}"
      "ORDERS PLAYED:"
      yield! round.Page.Actions |> List.map (fun act -> $"  {Slice.name round.After act.Actor}: {act.Intent}")
      "DICE:"
      Slice.rolls round.After round.Page.Rolls
      yield! losses round |> List.map (fun (who, what) -> $"CHANGE: {who} {what}")
      if round.Page.Events |> List.exists _.IsFightEnded then
          "CHANGE: the fight ended"
      "PARTY AFTER: " + (round.After.Party |> List.map health |> String.concat ", ")
      "THE PAGE:"
      round.Page.Narration
      "" ]

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "sheets"; head; fresh; out ] ->
    let random = Random 400
    let stories = storiesOf "head" head @ storiesOf "new" fresh |> List.map (fun (arm, scenario, seed, pages) -> arm, scenario, seed, pages, rounds scenario pages)
    let mixed = stories |> List.filter (fun (_, _, _, _, own) -> not own.IsEmpty) |> List.sortBy (fun _ -> random.Next())

    let files =
        mixed
        |> List.mapi (fun index (arm, scenario, seed, pages, own) ->
            let group, file = string ("ABC"[index % 3]), $"p{index + 1:D3}"
            let folder = Path.Combine(out, group)
            Directory.CreateDirectory folder |> ignore
            let before = pages |> List.tryFind (fun page -> page.Number = own.Head.Page.Number - 1)

            let lines =
                [ match before with
                  | Some page -> yield! [ $"=== Page {page.Number}: THE PAGE BEFORE"; page.Narration; "" ]
                  | None -> ()
                  yield! own |> List.collect text ]

            File.WriteAllText(Path.Combine(folder, file + ".txt"), String.concat "\n" lines)

            let rows =
                own
                |> List.mapi (fun index round ->
                    let row kind who (what: string) = String.concat "\t" [ file; string round.Page.Number; kind; who; what.Replace('\t', ' '); ""; "" ]

                    [ for made in tries round do
                          row "try" (Slice.name round.After made.Order.Actor) ((if made.IsWon then "WON: " else "LOST: ") + made.Order.Intent)
                      for who, what in losses round do
                          row "loss" who what
                      row "page" "-" "-"
                      if index > 0 then
                          row "alike" "-" "-" ])
                |> List.concat

            // Whether the beat holds the end of code's line, which no Resolver writes: "Mira tries this and fails: ...".
            let coded =
                [ if arm = "new" then
                      for round in own do
                          for made in tries round do
                              if isCoded round made then
                                  $"{file}\t{round.Page.Number}\t{Slice.name round.After made.Order.Actor}" ]

            group, rows, $"{file}\t{arm}\t{scenario}\t{seed}", coded)

    for group, own in files |> List.groupBy (fun (group, _, _, _) -> group) do
        for reader in [ "1"; "2" ] do
            File.WriteAllLines(Path.Combine(out, $"{group}{reader}.tsv"), own |> List.collect (fun (_, rows, _, _) -> rows))

    File.WriteAllLines(Path.Combine(out, "key.tsv"), files |> List.map (fun (_, _, key, _) -> key))
    File.WriteAllLines(Path.Combine(out, "coded.tsv"), files |> List.collect (fun (_, _, _, coded) -> coded))

    for arm in [ "head"; "new" ] do
        let own = stories |> List.filter (fun (one, _, _, _, _) -> one = arm)
        let played = own |> List.collect (fun (_, _, _, _, rounds) -> rounds)
        let made = played |> List.collect tries
        let timing (name: string) round = round.Page.Timings |> Map.tryFind name |> Option.defaultValue 0.0
        let sum name = played |> List.sumBy (timing name)
        printfn $"{arm}: {own.Length} stories, {played.Length} round pages, tries won {made |> List.filter _.IsWon |> List.length} lost {made |> List.filter (_.IsWon >> not) |> List.length}, losses {played |> List.collect losses |> List.length}"
        printfn "   median words %.0f; seconds p50 %.2f" (played |> List.map (fun round -> float (words round.Page.Narration)) |> median) (played |> List.map (timing "total") |> median)
        printfn "   question asked %.0f, answered %.0f; lines missing %.0f, extra %.0f" (sum "wontryasked") (sum "wontrytold") (sum "turnmissing") (sum "turnextra")
        printfn "   lines doubled %.0f; pages with a line missing or doubled %d" (sum "turndoubled") (played |> List.filter (fun round -> timing "turnmissing" round + timing "turndoubled" round > 0.0) |> List.length)

    // The list of nine: a won try whose words name a friend that was cut off its end.
    let cut =
        stories
        |> List.filter (fun (arm, _, _, _, _) -> arm = "new")
        |> List.collect (fun (_, scenario, seed, _, own) ->
            own
            |> List.collect (fun round ->
                tries round
                |> List.filter (fun made -> made.IsWon && (TryLines.known round.After round.Page.Events None made).IsNone)
                |> List.map (fun made -> WonTries.possible round.After (fightOf round |> Option.bind (fun fight -> Edges.aimedAt round.After (Edges.foes round.After fight) made.Order)) made.Order)
                |> List.filter (fun all -> all.Length > 9)
                |> List.map (fun all -> scenario, seed, round.Page.Number, all |> List.skip 9)))

    printfn "won tries with more than nine offers: %d %A" cut.Length cut
| [ "score"; out ] ->
    let cells path = File.ReadAllLines path |> Array.map _.Split('\t') |> Array.toList
    let arms = cells (Path.Combine(out, "key.tsv")) |> List.map (fun row -> row[0], row[1]) |> Map.ofList

    let coded = cells (Path.Combine(out, "coded.tsv")) |> List.map (fun row -> row[0], row[1], row[2]) |> Set.ofList

    let judged =
        [ for group in [ "A"; "B"; "C" ] do
              let first, second = cells (Path.Combine(out, group + "1.tsv")), cells (Path.Combine(out, group + "2.tsv"))

              if List.map (Array.truncate 5) first <> List.map (Array.truncate 5) second then
                  failwith $"group {group}: the rows differ"

              yield! List.zip first second ]

    for one, two in judged do
        for row in [ one; two ] do
            let allowed =
                match row[2] with
                | "try" -> [ "told"; "wrong"; "absent" ]
                | "loss" -> [ "told"; "untold" ]
                | "page" -> [ "ok"; "fault" ]
                | _ -> [ "yes"; "no" ]

            if not (List.contains row[5] allowed) then
                failwith $"{row[0]} page {row[1]} {row[2]}: '{row[5]}'"

    let bad = set [ "wrong"; "absent"; "untold"; "fault"; "yes" ]

    for arm in [ "head"; "new" ] do
        let own = judged |> List.filter (fun (row, _) -> arms[row[0]] = arm)

        // Tries whose line code wrote, apart from those left to the Resolver.
        if arm = "new" then
            let rows = own |> List.filter (fun (row, _) -> row[2] = "try")

            for name, belongs in [ "code's line", coded.Contains; "Resolver's", coded.Contains >> not ] do
                let these = rows |> List.filter (fun (row, _) -> belongs (row[0], row[1], row[3]))
                let against = these |> List.filter (fun (one, two) -> bad.Contains one[5] && bad.Contains two[5])
                printfn $"new   {name}: {against.Length} of {these.Length} told wrongly or left out, by both"

                for one, two in against do
                    printfn $"        {one[0]} p{one[1]} {one[3]} | {one[4]} | {one[6]} | {two[6]}"

        let count name (belongs: string array -> bool) =
            let rows = own |> List.filter (fst >> belongs)
            let first = rows |> List.filter (fun (one, _) -> bad.Contains one[5])
            let second = rows |> List.filter (fun (_, two) -> bad.Contains two[5])
            let both = rows |> List.filter (fun (one, two) -> bad.Contains one[5] && bad.Contains two[5])
            let fights = both |> List.map (fun (one, _) -> one[0]) |> List.distinct |> List.length
            printfn $"{arm, -5} {name, -12} both {both.Length} of {rows.Length} ({100.0 * float both.Length / float (max 1 rows.Length):F1}%%), in {fights} fights; one reader {first.Length}, the other {second.Length}"

        count "won tries" (fun row -> row[2] = "try" && row[4].StartsWith "WON")
        count "lost tries" (fun row -> row[2] = "try" && row[4].StartsWith "LOST")
        // Mark 4 is this one: told as won, or as another act.
        let lost = own |> List.filter (fun (row, _) -> row[2] = "try" && row[4].StartsWith "LOST")
        let wrong = lost |> List.filter (fun (one, two) -> one[5] = "wrong" && two[5] = "wrong")
        printfn $"{arm, -5} lost tries told wrongly, both {wrong.Length} of {lost.Length}"
        count "losses" (fun row -> row[2] = "loss")
        count "pages" (fun row -> row[2] = "page")
        count "alike" (fun row -> row[2] = "alike")

        // A party of four is untold until now: its own count.
        let four = cells (Path.Combine(out, "key.tsv")) |> List.filter (fun row -> row[2].StartsWith "a-four") |> List.map Array.head |> Set.ofList
        count "won, four" (fun row -> four.Contains row[0] && row[2] = "try" && row[4].StartsWith "WON")
        count "pages, four" (fun row -> four.Contains row[0] && row[2] = "page")
        printfn $"{arm, -5} fights {own |> List.map (fun (row, _) -> row[0]) |> List.distinct |> List.length}"
| _ -> printfn "usage: pair.fsx sheets <head run> <new run> <out folder> | score <out folder>"
