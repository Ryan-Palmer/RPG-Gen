// #527: how often there are people beside the party, and how often the log moves one of them away. No model.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let storyKey (root: JsonElement) =
    match root.TryGetProperty "Scenario" with
    | true, scenario -> $"""{scenario}/{root.GetProperty "Seed"}"""
    | _ ->
        match root.TryGetProperty "Key" with
        | true, id -> string id
        | _ -> "story"

for run in runs do
    let rows =
        File.ReadAllLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
        |> Array.filter (String.IsNullOrWhiteSpace >> not)
        |> Array.filter (fun line -> line.Contains "\"Page\":{")
        |> Array.choose (fun line ->
            let root = (JsonDocument.Parse line).RootElement
            try
                Some(storyKey root, Json.deserialize<Page>((root.GetProperty "Page").GetRawText()) |> Result.defaultWith failwith)
            with problem ->
                eprintfn "unread: %s %s: %s" run (storyKey root) problem.Message
                None)
        |> Array.toList

    for story, pages in rows |> List.groupBy fst do
        let pages = pages |> List.map snd |> List.sortBy _.Number

        let counted =
            [ for index in 1 .. pages.Length - 1 do
                  let page = pages[index]
                  let before = Evolve.ofPages (List.truncate index pages)
                  let after = Evolve.ofPages (List.truncate (index + 1) pages)

                  let people =
                      after.Characters.Values
                      |> Seq.filter (fun person ->
                          person.Kind = NonPlayer && person.Joined.IsNone && person.Life = Alive && person.Location = after.PartyLocation)
                      |> Seq.length

                  let away =
                      page.Events
                      |> List.filter (function
                          | CharacterMoved(who, place) -> place <> before.PartyLocation && before.Characters.TryFind who |> Option.exists (fun p -> p.Location = before.PartyLocation)
                          | _ -> false)
                      |> List.length

                  let toHere =
                      page.Requested
                      |> List.filter (function
                          | MoveCharacter(who, Place place) ->
                              (place = "here" || place = Id.location before.PartyLocation)
                              && before.Characters.TryFind who |> Option.exists (fun p -> p.Kind = NonPlayer && p.Location = before.PartyLocation)
                          | _ -> false)
                      |> List.length

                  if page.Round.IsNone then people, away, toHere ]

        let withPeople = counted |> List.filter (fun (people, _, _) -> people > 0) |> List.length
        printfn "%-44s %-24s pages %3d  with people %3d  moved away %2d  'moved' to here %2d" run story counted.Length withPeople (counted |> List.sumBy (fun (_, a, _) -> a)) (counted |> List.sumBy (fun (_, _, h) -> h))
