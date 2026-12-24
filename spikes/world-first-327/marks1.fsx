// #327 run 1: makes the readers' file from the drafts, and scores the readers' answers. Committed before the run.
// Usage: dotnet fsi spikes/world-first-327/marks1.fsx pack <run folder> <readers' folder>
//        dotnet fsi spikes/world-first-327/marks1.fsx score <run folder> <answers.json> <answers.json>
// The key stays in the run folder. No model. After run 1 only the worlds of worlds2.json were added; no count changed.
#load "../refs.fsx"
#load "tables.fsx"

open System
open System.IO
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

type Draft =
    { World: string; Repeat: int; Arm: string; Seconds: float; Rolled: string list; Arc: Arc option; Error: string option }

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let run = args[1]

let drafts =
    File.ReadAllLines(Path.Combine(run, "drafts.jsonl"))
    |> Array.toList
    |> List.map (Json.deserialize<Draft> >> Result.defaultWith failwith)

let isBrief (draft: Draft) = draft.World.StartsWith "t-"

/// Every draft with its blind number: a world's plans, both arms, in a seeded order.
let numbered =
    drafts
    |> List.groupBy _.World
    |> List.collect (fun (world, plans) ->
        let order = List.toArray plans
        Random(Tables.seedOf ("order" + world)).Shuffle order
        order |> Array.toList |> List.mapi (fun index draft -> $"{world}-{index + 1:D2}", draft))

let words (text: string) = [ for found in Regex.Matches(text, @"\p{L}+") -> found.Value ]

let linesOf (arc: Arc) =
    let name (key: CastKey) =
        arc.Cast |> List.tryFind (fun entry -> entry.Key = key) |> Option.map _.Name |> Option.defaultValue "nobody"
    [ $"Throughline: {arc.Throughline}"
      $"Ending question: {arc.Ending}"
      $"Opening: {arc.Opening.Situation}"
      for act in arc.Acts do
          let owner = act.Front.Owner |> Option.map name |> Option.defaultValue "nobody"
          $"Act {act.Number}: {act.Question} Danger: {act.Front.Name}, owned by {owner}. Wants: {act.Front.Wants}"
          for beat in arc.Beats |> List.filter (fun beat -> beat.Act = act.Number && beat.Turn) do
              $"  Turning point: {beat.What}"
      for entry in arc.Cast do
          let wants = entry.Wants |> Option.map (fun wants -> $" Wants: {wants}") |> Option.defaultValue ""
          $"Cast: {entry.Name}: {entry.Role}{wants}" ]

/// Words some plan writes in small letters are ordinary; the rest of a name is invented.
let ordinary =
    drafts
    |> List.collect (fun draft -> draft.Arc |> Option.map linesOf |> Option.defaultValue [] |> List.collect words)
    |> List.filter (fun word -> Char.IsLower word[0])
    |> Set.ofList

/// People, creatures and places other than the start become "Person 1", "Place 2": the whole name, then its invented words.
let masked (arc: Arc) (keep: Set<string>) =
    let hidden =
        arc.Cast
        |> List.filter (fun entry -> entry.Kind <> CastThing && not (keep.Contains entry.Name))
        |> List.mapi (fun index entry -> entry.Name, (if entry.Kind = CastPlace then $"Place {index + 1}" else $"Person {index + 1}"))
    let parts =
        [ for name, mask in hidden do
              (if name.StartsWith "The " then name.Substring 4 else name), mask
              for word in words name do
                  if word.Length > 2 && Char.IsUpper word[0] && not (ordinary.Contains(word.ToLowerInvariant())) then
                      word, mask ]
        |> List.sortByDescending (fst >> _.Length)
    linesOf arc
    |> List.map (fun line ->
        parts |> List.fold (fun (line: string) (name, mask) -> Regex.Replace(line, $@"\b{Regex.Escape name}\b", mask)) line)

let folderWrite (folder: string) (file: string) (lines: string list) =
    Directory.CreateDirectory folder |> ignore
    File.WriteAllLines(Path.Combine(folder, file), lines)

/// Plans of one world and repeat, one of each arm, in a seeded order: task 3.
let pairs =
    [ for (world, repeat), both in numbered |> List.filter (snd >> isBrief >> not) |> List.groupBy (fun (_, draft) -> draft.World, draft.Repeat) do
          let order = both |> List.map fst |> List.sort |> List.toArray
          Random(Tables.seedOf $"pair{world}{repeat}").Shuffle order
          order[0], order[1] ]

if args[0] = "pack" then
    let samples = [ "compass", Samples.compass; "bell", Samples.drownedBell; "greyhollow", Samples.greyhollow ]
    let written =
        [ for file in [ "worlds.json"; "worlds2.json" ] do
              let node = nonNull (JsonNode.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, file))))
              yield! node.AsArray() |> Seq.choose Option.ofObj ]
    let text (name: string) (node: JsonNode) = (nonNull node[name]).ToString()
    let typed = nonNull (JsonNode.Parse(File.ReadAllText "evals/briefs/typed.json"))
    let about =
        [ for id, spec in samples do
              id, spec.StartName,
              [ yield $"{spec.Bible.Title}. {spec.Bible.Genre}. Tone: {spec.Bible.Tone}. Magic: {spec.Bible.Magic}. Never: {spec.Bible.Limits}."
                yield $"Starts at {spec.StartName}: {spec.StartDescription}"
                for hero in spec.Party do yield $"Hero: {hero.Name}, {hero.Concept}" ]
          for world in written do
              text "Id" world, text "StartName" world,
              [ yield $"""{text "Title" world}. {text "Genre" world}. Tone: {text "Tone" world}. Magic: {text "Magic" world}. Never: {text "Limits" world}."""
                yield $"""Starts at {text "StartName" world}: {text "StartDescription" world}"""
                for hero in (nonNull world["Party"]).AsArray() |> Seq.choose Option.ofObj do yield $"""Hero: {text "Name" hero}, {text "Concept" hero}""" ] ]
    let find (id: string) = about |> List.find (fun (other, _, _) -> other = id)
    let show (keep: Set<string>) (mask: bool) (number: string, draft: Draft) =
        [ yield $"---- {number}"
          match draft.Arc with
          | Some arc -> yield! (if mask then masked arc keep else linesOf arc)
          | None -> yield "NO PLAN"
          yield "" ]
    [ for world, plans in numbered |> List.filter (snd >> isBrief >> not) |> List.groupBy (snd >> _.World) do
          let _, start, lines = find world
          yield $"######## WORLD {world}"
          yield! lines
          yield ""
          yield! plans |> List.collect (show (Set.singleton start) true) ]
    |> folderWrite args[2] "plans.txt"
    pairs |> List.mapi (fun index (left, right) -> $"{index + 1}: {left} or {right}") |> folderWrite args[2] "pairs.txt"
    [ for item in typed.AsArray() |> Seq.choose Option.ofObj do
          let _, _, lines = find (text "Opening" item)
          yield $"""######## WORLD {text "Id" item}"""
          yield! lines
          yield "The player asked for:"
          yield (nonNull item["Brief"]).ToJsonString()
          yield ""
          yield! numbered |> List.filter (fun (_, draft) -> draft.World = text "Id" item) |> List.collect (show Set.empty false) ]
    |> folderWrite args[2] "asked.txt"
    numbered |> List.map (fun (number, draft) -> $"{number} {draft.Arm} {draft.Repeat}") |> folderWrite run "key.txt"
    printfn $"{numbered.Length} plans, {pairs.Length} pairs, {drafts |> List.filter _.Arc.IsNone |> List.length} without a plan"
else
    let main = numbered |> List.filter (snd >> isBrief >> not)
    let byNumber = Map numbered
    let ofArm arm = main |> List.filter (fun (_, draft) -> draft.Arm = arm)
    let share part whole = if whole = 0 then 0.0 else 100.0 * float part / float whole
    let twos (list: 'a list) = [ for index, first in List.indexed list do for second in List.skip (index + 1) list -> first, second ]
    let readers = [ for file in args[2..] -> nonNull (JsonNode.Parse(File.ReadAllText file)) ]
    let yes (reader: JsonNode) (task: string) (number: string) =
        byNumber[number].Arc.IsSome && (let marks = nonNull reader[task] in (nonNull marks[number]).GetValue<bool>())

    // Mark 1: the share of a world's pairs of plans, inside one arm, that a reader put in one group; mean over worlds.
    let groupOf (reader: JsonNode) =
        [ for world in (nonNull reader["groups"]).AsObject() do
              for index, group in (nonNull world.Value).AsArray() |> Seq.choose Option.ofObj |> Seq.indexed do
                  for number in group.AsArray() |> Seq.choose Option.ofObj -> number.ToString(), (world.Key, index) ]
        |> Map
    let same (groups: Map<string, string * int>) arm =
        ofArm arm
        |> List.filter (snd >> _.Arc.IsSome)
        |> List.groupBy (snd >> _.World)
        |> List.map (fun (world, plans) ->
            let all = plans |> List.map fst |> twos
            world, share (all |> List.filter (fun (a, b) -> groups[a] = groups[b]) |> List.length) all.Length)
    let means =
        [ for index, reader in List.indexed readers do
              let groups = groupOf reader
              let h, s = same groups "H", same groups "S"
              for (world, before), (_, after) in List.zip h s do printfn $"  reader {index + 1} {world}: H {before:F0}%% S {after:F0}%%"
              let mean = List.map snd >> List.average
              printfn $"mark 1, reader {index + 1}: same story H {mean h:F1}%% S {mean s:F1}%%"
              mean h - mean s ]
    printfn $"MARK 1 fall {List.average means:F1} points (pass: 20)"

    // Marks 2 and 3: a plan passes when both readers pass it; no plan is a fail.
    let both task number = readers |> List.forall (fun reader -> yes reader task number)
    for mark, task, need in [ 2, "hangs", 42; 3, "suits", 44 ] do
        let count arm = ofArm arm |> List.filter (fst >> both task) |> List.length
        printfn "MARK %d %s: H %d S %d of 48 (pass: S %d, and at most 3 under H for mark 2)" mark task (count "H") (count "S") need
    let asked = numbered |> List.filter (snd >> isBrief) |> List.filter (fst >> both "keeps") |> List.length
    printfn $"MARK 3 keeps what was asked: {asked} of 6 (pass: 6)"

    // Mark 4: a pair with a missing plan goes to the other arm.
    for index, reader in List.indexed readers do
        let won =
            pairs
            |> List.indexed
            |> List.filter (fun (at, (left, right)) ->
                let choice =
                    if byNumber[left].Arc.IsNone then right
                    elif byNumber[right].Arc.IsNone then left
                    else (let chosen = nonNull reader["pairs"] in (nonNull chosen[string (at + 1)]).ToString())
                byNumber[choice].Arm = "S")
            |> List.length
        printfn $"MARK 4 reader {index + 1}: rather S {won} of 48 (pass: 31)"

    // Mark 5: the plan's owner is in the cast and every person in the cast is one code rolled.
    let people (draft: Draft) = draft.Arc |> Option.map _.Cast |> Option.defaultValue [] |> List.filter (fun entry -> entry.Kind = CastPerson) |> List.map _.Name
    let exact = ofArm "S" |> List.filter (fun (_, draft) -> let cast = people draft in List.contains draft.Rolled.Head cast && cast |> List.forall (fun name -> List.contains name draft.Rolled))
    printfn $"MARK 5 exact names: {exact.Length} of 48 (pass: 42)"
    printfn "  people in a plan of S, mean: %.1f; rolled 6" (ofArm "S" |> List.averageBy (snd >> people >> List.length >> float))

    // Mark 6: two plans of one world share an invented word of a person's name.
    let sharing arm =
        let all = ofArm arm |> List.groupBy (snd >> _.World) |> List.collect (fun (_, plans) -> plans |> List.map (snd >> people >> List.collect words >> List.filter (fun word -> word.Length > 2 && not (ordinary.Contains(word.ToLowerInvariant()))) >> Set.ofList) |> twos)
        share (all |> List.filter (fun (a, b) -> not (Set.intersect a b).IsEmpty) |> List.length) all.Length
    printfn $"""MARK 6 pairs sharing a person's name word: H {sharing "H":F1}%% S {sharing "S":F1}%% (pass: S 10)"""
    for arm in [ "H"; "S" ] do
        printfn $"{arm}: {ofArm arm |> List.averageBy (snd >> _.Seconds):F1} s a plan, {ofArm arm |> List.filter (snd >> _.Arc.IsNone) |> List.length} without a plan"
