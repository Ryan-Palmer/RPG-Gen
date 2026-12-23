// #400: the pair of runs made ready for two blind readers, and what code can count on them (no model). Usage:
//   dotnet fsi spikes/round-pages-400/pair.fsx <head run>[,<head run>] <new run>[,<new run>] <out folder>
// Each fight of each run becomes one file with a number that does not tell the arm (key.tsv does). The files hold stories'
// text, so they stay out of the repo.
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let get result = match result with Ok value -> value | Error error -> failwithf "%A" error

let storiesOf arm (runs: string) =
    runs.Split ','
    |> Array.toList
    |> List.collect (fun run ->
        get (Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")))
        |> List.map (fun (scenario, seed, pages) -> arm, run, scenario, seed, pages))

/// Each round page with the world before it and after it.
let rounds (pages: Page list) =
    pages
    |> List.fold
        (fun (world: World, told) (page: Page) ->
            let after = Evolve.fold world (Evolve.pageEvents page)
            after, (if page.Round.IsSome then told @ [ world, page, after ] else told))
        (Evolve.empty, [])
    |> snd

/// The pages played by the run, not the saved ones before them: the last fight's rounds, from its first.
let played (pages: Page list) =
    rounds pages |> List.rev |> List.fold (fun (kept, over) (world, page, after) ->
        if over then kept, over else (world, page, after) :: kept, page.Round = Some 1) ([], false) |> fst

let words (text: string) = Regex.Matches(text, @"[\w'’-]+").Count

let sentences (text: string) =
    Regex.Split(text, @"(?<=[.!?])\s+") |> Array.map _.Trim() |> Array.filter (fun sentence -> words sentence >= 4) |> Array.toList

let text (before: Page option) (world: World, page: Page, after: World) =
    let health (id: CharacterId) =
        let one = after.Characters[id]
        $"{one.Name} {one.Hp.Current}/{one.Hp.Max} {one.Life}" + (if one.Conditions.IsEmpty then "" else $""" [{one.Conditions |> Map.toList |> List.map (fst >> string) |> String.concat ", "}]""")

    let changes =
        page.Events
        |> List.choose (function
            | FightEnded how -> Some $"THE FIGHT ENDED: {how}"
            | LifeChanged(who, life) -> Some $"{Id.character who} is now {life}"
            | CombatantLeft(who, how) -> Some $"{Id.character who} left the fight: {how}"
            | AttitudeChanged(who, how) -> Some $"{Id.character who} is now {how} (a foe no longer Hostile has given up)"
            | _ -> None)

    let orders = page.Actions |> List.map (fun act -> $"  {Id.character act.Actor}: {act.Intent}")

    [ $"=== Page {page.Number}, round {page.Round.Value}"
      $"PLAYER WROTE: {page.Input}"
      "ORDERS PLAYED:"
      yield! orders
      "DICE:"
      Slice.rolls after page.Rolls
      yield! changes
      "PARTY AFTER: " + (after.Party |> List.map health |> String.concat ", ")
      "THE PAGE:"
      page.Narration
      "" ]

match args with
| [ head; fresh; out ] ->
    Directory.CreateDirectory out |> ignore
    let stories = storiesOf "head" head @ storiesOf "new" fresh
    let random = Random 400
    let mixed = stories |> List.sortBy (fun _ -> random.Next())

    let key =
        mixed
        |> List.mapi (fun index (arm, run, scenario, seed, pages) ->
            let own = played pages
            let number = $"p{index + 1:D3}"
            let first = own |> List.tryHead |> Option.map (fun (_, page, _) -> page.Number) |> Option.defaultValue 0
            let before = pages |> List.tryFind (fun page -> page.Number = first - 1)

            let lines =
                [ match before with
                  | Some page -> yield! [ $"=== Page {page.Number}: THE PAGE BEFORE THE FIGHT"; page.Narration; "" ]
                  | None -> ()
                  yield! own |> List.collect (text before) ]

            File.WriteAllText(Path.Combine(out, number + ".txt"), String.concat "\n" lines)
            $"{number}\t{arm}\t{run}\t{scenario}\t{seed}\t{own.Length}")

    File.WriteAllLines(Path.Combine(out, "key.tsv"), key)

    for arm in [ "head"; "new" ] do
        let own = stories |> List.filter (fun (one, _, _, _, _) -> one = arm) |> List.collect (fun (_, _, _, _, pages) -> played pages)
        let timing (name: string) = own |> List.sumBy (fun (_, page, _) -> page.Timings |> Map.tryFind name |> Option.defaultValue 0.0)
        let pagesWith (name: string) = own |> List.filter (fun (_, page, _) -> (page.Timings |> Map.tryFind name |> Option.defaultValue 0.0) > 0.0) |> List.length
        let median (values: float list) = if values.IsEmpty then nan else (List.sort values)[values.Length / 2]
        let copied =
            own
            |> List.sumBy (fun (_, page, _) -> sentences page.Beat |> List.filter (fun sentence -> page.Narration.Contains(sentence, StringComparison.OrdinalIgnoreCase)) |> List.length)
        printfn "%s: %d fights, %d round pages; median words %.0f; seconds p50 %.2f; pages asked again %d, with code's sentence %d; beat sentences on the page word for word %d"
            arm (stories |> List.filter (fun (one, _, _, _, _) -> one = arm) |> List.length) own.Length
            (own |> List.map (fun (_, page, _) -> float (words page.Narration)) |> median)
            (own |> List.map (fun (_, page, _) -> page.Timings |> Map.tryFind "total" |> Option.defaultValue 0.0) |> median)
            (pagesWith "lossmissed") (pagesWith "losscoded") copied
        printfn "   resolve %.1f s, narrate %.1f s, closing %.1f s in all" (timing "resolve") (timing "narrate") (timing "closing")
| _ -> printfn "usage: pair.fsx <head runs> <new runs> <out folder>"
