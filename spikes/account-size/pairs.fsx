/// #608, mark 3: 15 pairs of answers that both arms kept, for a blind reader, each with what the chronicler was sent and what the state held then.
/// The longest accounts beside them: the new line's answer alone. No model. The files hold story text: write them to .run.
///   dotnet fsi spikes/account-size/pairs.fsx <evals/runs> <answers> <pairs out> <key out> <long out>
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, answers, pairsOut, keyOut, longOut =
    match fsi.CommandLineArgs |> List.ofArray |> List.tail with
    | [ runs; answers; pairs; key; long ] -> runs, answers, pairs, key, long
    | _ -> failwith "usage: see above"

let limit = 1600
let atMost = 60

let words (text: string) =
    text.Split([| ' '; '\n' |], StringSplitOptions.RemoveEmptyEntries).Length

let ending = "Write the chronicle with these pages folded in."

/// The new request: the size of the account given, and what to do about it.
let told (account: string) (request: string) =
    if not (request.EndsWith ending) then
        failwith "the request ends otherwise"

    request
    + $"\nThe chronicle so far has {words account} words, which is too long. Your WholeStory has at most 200 words in all: tell each old event in a few words, and leave out what no later page needs."

let cases =
    Directory.GetDirectories runs
    |> Array.sortDescending
    |> Array.filter (fun run ->
        let name = Path.GetFileName run

        String.CompareOrdinal(name, "20261222") > 0
        && not (name.Contains "blind")
        && not (name.Contains "sheet")
        && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Seq.collect (fun run ->
        match
            (try
                StoryJudge.readStories run
             with error ->
                 Error error.Message)
        with
        | Error _ -> []
        | Ok stories ->
            [ for story in stories do
                  let pages = List.ofSeq story.Pages

                  for page in pages do
                      let before = pages |> List.filter (fun other -> other.Number <= page.Number)

                      // As it was asked: without the entry that came of it.
                      let asked =
                          before
                          |> List.map (fun other ->
                              if other.Number = page.Number then { other with Chronicle = None } else other)

                      match page.Chronicle, Slice.latestChronicle asked with
                      | Some _, Some(_, previous) when previous.WholeStory.Length > limit && TablePrompts.chronicleDue asked ->
                          let world = Evolve.ofPages asked
                          let party = world.Party |> List.map (fun id -> world.Characters[id].Name)
                          let request = TablePrompts.chronicleUser world.Bible.Title party asked
                          previous.WholeStory, asked, request
                      | _ -> () ])
    |> Seq.distinctBy (fun (_, _, request) -> request)
    |> List.ofSeq
    |> List.sortBy (fun (previous, _, _) -> previous.Length)


let whole (row: JsonElement) = row.GetProperty("Reply").GetProperty("Ok").GetProperty("WholeStory").GetString()

let asked =
    File.ReadLines answers
    |> Seq.map (fun line -> (JsonDocument.Parse line).RootElement)
    |> Seq.chunkBySize 2
    |> Seq.map (fun two -> two[0], two[1], two[0].GetProperty("Previous").GetString())
    |> List.ofSeq

/// Only an account that one case alone was given can be told.
let caseOf (previous: string) =
    match cases |> List.filter (fun (other, _, _) -> other = previous) with
    | [ found ] -> Some found
    | _ -> None

let state (pages: Page list) =
    let world = Evolve.ofPages pages
    [ yield "In the party now: " + (world.Party |> List.map (fun id -> $"{world.Characters[id].Name} ({world.Characters[id].Life})") |> String.concat ", ")
      for quest in world.Quests.Values do
          if quest.Status.IsActive then yield $"Open quest: {quest.Title}. {quest.Goal}"
      for promise in world.Promises do
          if promise.Open then
              let by = world.Characters.TryFind promise.From |> Option.map _.Name |> Option.defaultValue "somebody"
              yield $"Open promise by {by}: {promise.Amount} gold" ]
    |> String.concat "\n"

let isKept (row: JsonElement) = row.GetProperty("Kept").GetBoolean()
let both = asked |> List.filter (fun (head, fresh, previous) -> isKept head && isKept fresh && (caseOf previous).IsSome)
let pairs = both |> List.indexed |> List.filter (fun (index, _) -> index * 15 / both.Length <> (index - 1) * 15 / both.Length || index = 0) |> List.map snd |> List.truncate 15
let random = Random 608

let texts =
    [ for index, (head, fresh, previous) in List.indexed pairs do
          let _, pages, request = (caseOf previous).Value
          let isFirst = random.Next 2 = 0
          let one, two = if isFirst then head, fresh else fresh, head
          let first = if isFirst then "head" else "new"
          $"""##### CASE {index + 1}\n--- STATE NOW\n{state pages}\n--- WHAT THE WRITER WAS GIVEN\n{request}\n--- ANSWER A\n{whole one}\n--- ANSWER B\n{whole two}\n""", $"{index + 1} A={first}" ]

// A triple-quoted text keeps its backslashes.
let unescaped (text: string) = text.Replace("\\n", "\n")

File.WriteAllLines(pairsOut, texts |> List.map (fst >> unescaped))
File.WriteAllLines(keyOut, texts |> List.map snd)

let long =
    asked |> List.filter (fun (_, fresh, previous) -> previous.Length > 3100 && isKept fresh && (caseOf previous).IsSome)

File.WriteAllLines(
    longOut,
    [ for index, (_, fresh, previous) in long |> List.indexed do
          let _, pages, request = (caseOf previous).Value
          $"##### CASE {index + 1}\n--- STATE NOW\n{state pages}\n--- WHAT THE WRITER WAS GIVEN\n{request}\n--- ANSWER\n{whole fresh}\n" ])

printfn "%d both kept, %d pairs; %d long ones" both.Length pairs.Length long.Length
