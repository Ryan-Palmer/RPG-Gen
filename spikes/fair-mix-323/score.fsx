// #323 (docs/design/fair-mix.md section 5): the hand code deals each line of the people set, and who a run made. Build first.
//   dotnet fsi spikes/fair-mix-323/score.fsx [<run folder of resolver-labelled --set people>]
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let load path = ResolverSet.load path
let items = load (Path.Combine(__SOURCE_DIRECTORY__, "../../evals/labelled/resolver-people-blind.json"))
let undescribed (item: ResolverSet.Item) = item.Labels.Length = 1

/// The first of the hand the line's request offers (Resolve.requestFor).
let first (item: ResolverSet.Item) =
    let world = (Mechanics.run (Rng.fixedRolls item.Dice) (Fixtures.world item.Fixture) item.Actions).World
    let state = Slice.resolversState world (item.Told |> Option.map Fixtures.told |> Option.toList)
    let words = Commands.turnSaid (Fixtures.world item.Fixture) (Mechanics.run (Rng.fixedRolls item.Dice) (Fixtures.world item.Fixture) item.Actions) item.Actions item.Input
    let stranger = ArcPrompts.newcomers world (state + words) "" |> List.last
    stranger.Substring(stranger.IndexOf ", " + 2)

let counted words = words |> List.countBy id |> List.sortDescending |> List.map (fun (word, count) -> $"{word} {count}") |> String.concat ", "

match fsi.CommandLineArgs |> List.ofArray |> List.tail with
| [] -> printfn "offered first, undescribed lines: %s" (items |> List.filter undescribed |> List.map first |> counted)
| folder :: _ ->
    let outcomes =
        File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
        |> List.ofArray
        |> List.map (fun line ->
            match Json.deserialize<ResolverSet.Outcome> line with
            | Ok outcome -> outcome
            | Error error -> failwith error)

    let made (outcome: ResolverSet.Outcome) =
        outcome.Ops
        |> List.choose (function
            | CreateCharacter spec -> Some(spec.Name, spec.Pronouns |> Option.map Pronouns.subject |> Option.defaultValue "none")
            | _ -> None)

    let free = outcomes |> List.filter (fun outcome -> undescribed outcome.Item)
    let people = free |> List.collect made
    printfn "undescribed: %d lines made %d: %s" free.Length people.Length (people |> List.map snd |> counted)
    let one = free |> List.filter (fun outcome -> (made outcome).Length > 0)
    let followed = one |> List.filter (fun outcome -> snd (made outcome).Head = first outcome.Item)
    printfn "the first one made has the first pronoun of the hand: %d of %d (%d lines made nobody)" followed.Length one.Length (free.Length - one.Length)

    for word in [ "she"; "he"; "they" ] do
        let dealt = one |> List.filter (fun outcome -> first outcome.Item = word)
        printfn "  dealt %s: %d of %d" word (dealt |> List.filter (fun outcome -> snd (made outcome).Head = word) |> List.length) dealt.Length

    let described = outcomes |> List.filter (fun outcome -> not (undescribed outcome.Item))
    let missed (start: string) = described |> List.filter (fun outcome -> outcome.Results |> List.exists (fun (label, right) -> label.StartsWith start && not right))
    let nobody = missed "create:" |> List.length
    printfn "described: %d answers, %d made nobody, %d made somebody with other pronouns" described.Length nobody ((missed "made:").Length - nobody)
    printfn "made on all lines: %d" (outcomes |> List.collect made |> List.length)

    for outcome in outcomes do
        let wrong = outcome.Results |> List.filter (snd >> not) |> List.map fst
        printfn "%s r%d %A offered %s%s | %s | %s" (if wrong.IsEmpty then "ok  " else "MISS") outcome.Repeat (made outcome) (first outcome.Item) (if wrong.IsEmpty then "" else $" missed {wrong}") outcome.Item.Input outcome.Beat
