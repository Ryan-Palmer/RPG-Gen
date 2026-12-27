// #400: the tuning set's acts, from the second pair of round-pages.md: each won try that gave no edge, hold or knock-down,
// with what `WonTries.offered` allows (no model): the things as they were before the page, for the Resolver has not run yet
// when play asks. Labels and lines 31 to 40 were added by hand, so
// do not write over the committed set. Usage, after a build:
//   dotnet fsi spikes/won-tries-400/tune.fsx <run>[,<run>] <out.json>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs, out =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ runs; out ] -> runs.Split ',' |> Array.toList, out
    | _ -> failwith "runs, out"

/// The rounds of a story's last fight: the page's world before it, the page, the world after it.
let played (pages: Page list) =
    let rounds =
        pages
        |> List.scan (fun (_, world, _) page -> world, Evolve.fold world (Evolve.pageEvents page), Some page) (Evolve.empty, Evolve.empty, None)
        |> List.choose (fun (before, after, page) -> page |> Option.filter _.Round.IsSome |> Option.map (fun page -> before, page, after))

    rounds |> List.skip (rounds |> List.tryFindIndexBack (fun (_, page, _) -> page.Round = Some 1) |> Option.defaultValue 0)

let gave (page: Page) (who: CharacterId) (against: CharacterId option) =
    page.Events
    |> List.exists (function
        | EdgeWon edge -> edge.By = who
        | ConditionAdded(foe, (Prone | Grappled | Restrained), _) -> Some foe = against
        | _ -> false)

let tries =
    runs
    |> List.collect (fun run ->
        match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
        | Error error -> failwithf "%A" error
        | Ok stories ->
            stories
            |> List.collect (fun (scenario, _, pages) ->
                played pages
                |> List.collect (fun (before, page, after) ->
                    page.Rolls
                    |> List.choose (function
                        | Checked(_, SavingThrow _, _, _, _) -> None
                        | Checked(who, check, _, _, true) when List.contains who before.Party -> Some(who, check, None)
                        | Contested(who, _, foe, _, true) when List.contains who before.Party -> Some(who, AbilityCheck Strength, Some foe)
                        | _ -> None)
                    |> List.choose (fun (who, check, against) ->
                        page.Actions
                        |> List.tryFind (fun act -> act.Actor = who && (act.Kind.IsCheck || act.Kind.IsContest))
                        |> Option.filter (fun _ -> not (gave page who against))
                        |> Option.map (fun act ->
                            let name id = after.Characters[id].Name

                            let foes =
                                before.Combat |> Option.orElse after.Combat |> Option.map (Edges.foes before) |> Option.defaultValue []

                            let check = match act.Kind with Contest(kind, _, _) -> kind | _ -> check

                            let rolled =
                                match check with
                                | SkillCheck skill -> string skill
                                | AbilityCheck ability
                                | SavingThrow ability -> string ability

                            let named =
                                WonTries.offered { after with Items = before.Items } (Edges.aimedAt before foes act) act
                                |> List.map (function
                                    | WonTries.Sees foe -> $"SEES {name foe}"
                                    | WonTries.Breath -> "BREATH"
                                    | WonTries.Footing -> "FOOTING"
                                    | WonTries.Bound one -> $"BOUND {name one}"
                                    | WonTries.Beside one -> $"BESIDE {name one}"
                                    | WonTries.InHand thing -> $"HAND {before.Items[thing].Name}")

                            $"{scenario} p{page.Number}", name who, rolled, act.Intent, named)))))

let items: WonTriesSet.Item list =
    tries
    |> List.distinctBy (fun (_, actor, _, intent, _) -> actor, intent)
    |> List.mapi (fun index (where, actor, rolled, intent, offers) ->
        printfn "%02d %s | %s | %s | %s | %A" (index + 1) where actor rolled intent offers

        { Id = $"tune-{index + 1:D2}"
          Actor = actor
          Rolled = rolled
          Intent = intent
          Offers = offers
          Labels = [] })

File.WriteAllText(out, Text.Json.JsonSerializer.Serialize(items, Text.Json.JsonSerializerOptions(WriteIndented = true, Encoder = Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)).Replace("\r", "") + "\n")
