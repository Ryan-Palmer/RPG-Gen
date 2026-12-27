// #510, offline (no model): how far a quest's end is from its start on saved stories, how long the pages' own accounts are,
// and how many of them have to do with the quest. Raw JSON, so that runs of every build are read.
//   dotnet fsi spikes/quest-lies-510/count.fsx <folder of runs>
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let get (name: string) (element: JsonElement) =
    if element.ValueKind = JsonValueKind.Object then
        match element.TryGetProperty name with
        | true, found when found.ValueKind <> JsonValueKind.Null -> Some found
        | _ -> None
    else
        None

let text name element = get name element |> Option.filter (fun found -> found.ValueKind = JsonValueKind.String) |> Option.map _.GetString() |> Option.defaultValue ""
let list name element = get name element |> Option.filter (fun found -> found.ValueKind = JsonValueKind.Array) |> Option.map (_.EnumerateArray() >> List.ofSeq) |> Option.defaultValue []
let events page = [ "Events"; "Arced" ] |> List.collect (fun name -> list name page)
let number (page: JsonElement) = get "Number" page |> Option.map _.GetInt32() |> Option.defaultValue 0

let timing (name: string) page =
    get "Timings" page |> Option.bind (get name) |> Option.map _.GetDouble() |> Option.defaultValue 0.0

let stories =
    [ for file in Directory.GetFiles(fsi.CommandLineArgs[1], "pages.jsonl", SearchOption.AllDirectories) do
          let lines =
              File.ReadLines file
              |> Seq.choose (fun line -> try Some (JsonDocument.Parse line).RootElement with :? JsonException -> None)
              |> List.ofSeq
          yield!
              lines
              |> List.groupBy (fun line -> [ "Scenario"; "Seed"; "Key"; "Story"; "Repeat" ] |> List.map (fun name -> get name line |> Option.map string))
              |> List.map (fun (key, group) ->
                  file, key, group |> List.map (fun line -> get "Page" line |> Option.defaultValue line) |> List.distinctBy number |> List.sortBy number) ]
    |> List.filter (fun (_, _, pages) -> pages.Length > 1 && number pages.Head = 0)
    // A story kept in the run's file and in its own folder is one story.
    |> List.distinctBy (fun (_, _, pages) -> pages |> List.map (text "Narration"))

let quantiles (values: int list) =
    let sorted = List.sort values |> Array.ofList
    if sorted.Length = 0 then "none" else
    let at share = sorted[min (sorted.Length - 1) (int (share * float sorted.Length))]
    $"{sorted.Length}: median {at 0.5}, p90 {at 0.9}, most {sorted[sorted.Length - 1]}"

let idOf (element: JsonElement) = text "quest" element

let quests =
    [ for file, key, pages in stories do
          let started =
              [ for page in pages do
                    for event in events page do
                        match get "QuestStarted" event with
                        | Some quest ->
                            let quest = get "quest" quest |> Option.defaultValue quest
                            text "Id" quest, text "Goal" quest, number page
                        | None -> () ]
          let jobs =
              pages |> List.collect events |> List.choose (get "HookTaken") |> List.map (text "quest") |> Set.ofList
          for id, goal, start in started do
              let ended =
                  pages
                  |> List.tryPick (fun page ->
                      events page
                      |> List.tryPick (get "QuestEnded")
                      |> Option.filter (fun ended -> idOf ended = id)
                      |> Option.map (fun ended -> number page, get "status" ended |> Option.exists (fun status -> status.ToString().Contains "Completed")))
              // Names in the goal: a word with a capital that does not open a sentence.
              let names = Regex.Matches(goal, @"(?<=[a-z,;] )(?:the )?([A-Z][\w'’-]{2,})") |> Seq.map _.Groups[1].Value |> Seq.distinct |> List.ofSeq
              let since = pages |> List.filter (fun page -> number page > start && (ended |> Option.forall (fun (last, _) -> number page < last)))
              let touches page =
                  events page |> List.exists (fun event -> get "QuestNoted" event |> Option.exists (fun noted -> idOf noted = id))
                  || names |> List.exists (fun name -> (text "Summary" page).Contains name)
              {| Key = file, key; Goal = goal; Start = start; IsJob = jobs.Contains id; Ended = ended; Names = names.Length
                 Pages = pages.Length; Since = since.Length; Touching = since |> List.filter touches |> List.length |} ]

let pages = stories |> List.collect (fun (_, _, pages) -> pages)
printfn "stories %d, pages %d; of 20 pages and more %d" stories.Length pages.Length (stories |> List.filter (fun (_, _, pages) -> pages.Length >= 20) |> List.length)
printfn "a page's account, characters: %s" (pages |> List.map (text "Summary" >> _.Length) |> quantiles)
printfn "the quest check: asked on %d pages, held on %d" (pages |> List.filter (fun page -> timing "questasked" page > 0) |> List.length) (pages |> List.filter (fun page -> timing "questheld" page > 0) |> List.length)
let ordinary = quests |> List.filter (_.IsJob >> not)
for name, group in [ "opening", ordinary |> List.filter (fun quest -> quest.Start = 0); "later", ordinary |> List.filter (fun quest -> quest.Start > 0) ] do
    let ended = group |> List.filter (fun quest -> quest.Ended |> Option.exists snd)
    printfn "%s quests %d, completed %d; pages between start and end: %s" name group.Length ended.Length (ended |> List.map _.Since |> quantiles)
    printfn "   goal, characters: %s; with no name in it %d" (group |> List.map _.Goal.Length |> quantiles) (group |> List.filter (fun quest -> quest.Names = 0) |> List.length)
let long = ordinary |> List.filter (fun quest -> quest.Since >= 15)
printfn "quests open for 15 pages and more %d: pages %s" long.Length (long |> List.map _.Since |> quantiles)
printfn "   of 100 pages, those that note the quest or name somebody or something of its goal: %s" (long |> List.map (fun quest -> 100 * quest.Touching / quest.Since) |> quantiles)

// Did a quest that was held end later in the same story?
let held =
    [ for _, _, pages in stories do
          for page in pages do
              if timing "questheld" page > 0 then
                  let later = pages |> List.filter (fun other -> number other > number page)
                  later.Length, later |> List.exists (events >> List.exists (fun event -> (get "QuestEnded" event).IsSome)) ]
printfn "held pages with a page after them %d; a quest ended later on %d" (held |> List.filter (fun (left, _) -> left > 0) |> List.length) (held |> List.filter snd |> List.length)
