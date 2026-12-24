// #400: does a round's line ever say that somebody is out cold, or dead, whom Core has up all round, or the other way about? No model. Usage:
//   dotnet fsi spikes/round-pages-400/awake.fsx <runs folder> <out file>
// Every saved round is played again by this build from its saved orders. The output holds stories' text, so it stays out of the repo.
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let folder, out = args[0], args[1]

let outCold =
    Regex(
        @"\b(?:unconscious\w*|consciousness|unresponsive|senseless|asleep|dead|dies|dying|knocked out|out cold|passed out|between life and death|killed)\b",
        RegexOptions.IgnoreCase
    )

let isUp (world: World) id =
    world.Characters.TryFind id
    |> Option.exists (fun one -> one.Life = Alive && not (one.Conditions.ContainsKey Unconscious))

let check (scenario: string, seed: int, pages: Page list) =
    pages
    |> List.fold
        (fun (world: World, last: Page option, found, rounds) (page: Page) ->
            let after = Evolve.fold world (Evolve.pageEvents page)

            if page.Round.IsNone then
                after, Some page, found, rounds
            else
                let defaulted = page.Defaulted |> Option.defaultValue []

                let orders =
                    page.Actions
                    |> List.filter (fun act -> List.contains act.Actor world.Party && not (List.contains act.Actor defaulted))

                let lastRound =
                    match world.Combat, last with
                    | Some _, Some last when last.Round.IsSome -> last.Actions
                    | _ -> []

                let dice = uint64 (page.Number * 31 + seed)

                let foes =
                    if world.Combat.IsSome then
                        []
                    else
                        Combat.partyAttacks dice page.Number world orders |> Combat.startingFoes world

                match Combat.playRoundWith None dice page.Number world foes lastRound orders with
                | None -> after, Some page, found, rounds
                | Some play ->
                    let touched id =
                        play.Outcome.Events
                        |> List.exists (function
                            | LifeChanged(who, _) -> who = id
                            | _ -> false)

                    // Whom Core has in one state all round; the words can then be held against it.
                    let steady = world.Party |> List.filter (touched >> not)
                    let up, notUp = steady |> List.partition (isUp world)
                    let allUp = up.Length = world.Party.Length

                    let first id = Regex.Escape(world.Characters[id].Name.Split(' ')[0])

                    let callsOut id (sentence: string) =
                        Regex.IsMatch(
                            sentence,
                            $@"\b(?:unconscious|unresponsive|senseless|dead|dying|fallen) {first id}\b|\b{first id}(?:'s| is| lies| remains) (?:\w+ ){{0,2}}(?:unconscious|unresponsive|senseless|dead|dying|awake)\b",
                            RegexOptions.IgnoreCase
                        )

                    let wrong =
                        RoundBeat.lines world play.Outcome
                        |> List.collect (fun line -> Regex.Split(line, @"(?<=[.!?])\s+") |> Array.toList)
                        |> List.filter (fun sentence ->
                            // A foe's death is Core's own news.
                            (allUp && outCold.IsMatch sentence && not (sentence.EndsWith " is killed."))
                            || up |> List.exists (fun id -> callsOut id sentence && not (sentence.Contains "is awake"))
                            || notUp
                               |> List.exists (fun id ->
                                   callsOut id sentence
                                   && (sentence.Contains "is awake"
                                       || (world.Characters[id].Life = Dead && not (sentence.Contains "dead")))))
                        |> List.map (fun sentence -> $"{scenario} {seed} p{page.Number}: {sentence}")

                    after, Some page, found @ wrong, rounds + 1)
        (Evolve.empty, None, [], 0)
    |> fun (_, _, found, rounds) -> found, rounds

let results =
    Directory.GetFiles(folder, "pages.jsonl", SearchOption.AllDirectories)
    |> Array.Parallel.collect (fun path ->
        let run = Path.GetFileName(Path.GetDirectoryName path)

        match (try Images.readSet path with error -> Error error.Message) with
        | Error _ -> [||]
        | Ok stories ->
            stories
            |> List.map (fun story ->
                try
                    let found, rounds = check story
                    found |> List.map (fun line -> $"{run} {line}"), rounds
                with error -> [ $"{run} FAILED {error.Message}" ], 0)
            |> List.toArray)

File.WriteAllLines(out, results |> Seq.collect fst)
printfn "%d rounds, %d lines to read" (results |> Array.sumBy snd) (results |> Array.sumBy (fst >> List.length))
