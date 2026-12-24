// #327, the roll with places (docs/design/world-first.md section 14): makes the readers' files, and scores their answers.
// Committed before the run. No model. The key stays in the run folder. The masking is marks1.fsx's.
// Usage: dotnet fsi spikes/world-first-327/marks2.fsx pack <run folder> <folder A> <folder B>
//          A: H and P. plans.txt, pairs.txt, asked.txt (P on the briefs), places.txt.   B: H and N. plans.txt
//        dotnet fsi spikes/world-first-327/marks2.fsx score <run folder> <A1.json> <A2.json> <B1.json> <B2.json>
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

type Given = { Name: string; Pronouns: Pronouns }
type PlaceWords = { Name: string; Line: string; Trade: string }

type Draft =
    { World: string; Repeat: int; Arm: string; Seconds: float; Wording: float; Rolled: Given list; Places: PlaceWords list
      Trouble: string option; Arc: Arc option; Error: string option }

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let run = args[1]

let drafts =
    File.ReadAllLines(Path.Combine(run, "drafts.jsonl"))
    |> Array.toList
    |> List.map (Json.deserialize<Draft> >> Result.defaultWith failwith)

let isBrief (draft: Draft) = draft.World.StartsWith "t-"

/// A stable seed, as places.fsx has it.
let seedOf (id: string) = id |> Seq.fold (fun total letter -> (total * 31 + int letter) % 1_000_003) 3270

let shuffled (seed: string) (items: 'a list) =
    let order = List.toArray items
    Random(seedOf seed).Shuffle order
    List.ofArray order

/// A pack's drafts with their blind numbers: a world's plans of these arms, in a seeded order.
let number (pack: string) (arms: string list) =
    drafts
    |> List.filter (fun draft -> List.contains draft.Arm arms && (pack = "A" || not (isBrief draft)))
    |> List.groupBy _.World
    |> List.collect (fun (world, plans) -> shuffled (pack + world) plans |> List.mapi (fun index draft -> $"{world}-{index + 1:D2}", draft))

let packA, packB = number "A" [ "H"; "P" ], number "B" [ "H"; "N" ]
let main pack = pack |> List.filter (snd >> isBrief >> not)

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

/// One plan of H and one of P, of one world and repeat, in a seeded order.
let pairs =
    [ for (world, repeat), both in main packA |> List.groupBy (fun (_, draft) -> draft.World, draft.Repeat) do
          let order = both |> List.map fst |> List.sort |> shuffled $"pair{world}{repeat}"
          order[0], order[1] ]

/// Every place of H and P besides the start, as the players would hear of it: P's seven, and the places in H's cast.
let places =
    [ for world, plans in main packA |> List.groupBy (snd >> _.World) do
          let all =
              [ for _, draft in plans do
                    let start = draft.Arc |> Option.bind (_.Cast >> List.tryHead) |> Option.map _.Name
                    let told =
                        if draft.Arm = "P" then draft.Places |> List.map (fun place -> place.Name, place.Line)
                        else
                            draft.Arc |> Option.map _.Cast |> Option.defaultValue []
                            |> List.filter (fun entry -> entry.Kind = CastPlace && Some entry.Name <> start)
                            |> List.map (fun entry -> entry.Name, entry.Role)
                    for place in told -> draft.Arm, draft.Repeat, place ]
          yield! shuffled $"places{world}" all |> List.mapi (fun index (arm, repeat, place) -> $"{world}-p{index + 1:D3}", world, arm, repeat, place) ]

let text (name: string) (node: JsonNode) = (nonNull node[name]).ToString()
let nodes (file: string) = (nonNull (JsonNode.Parse(File.ReadAllText file))).AsArray() |> Seq.choose Option.ofObj |> List.ofSeq

if args[0] = "pack" then
    let samples = [ "compass", Samples.compass; "bell", Samples.drownedBell; "greyhollow", Samples.greyhollow ]
    let about =
        [ for id, spec in samples do
              id, spec.StartName,
              [ yield $"{spec.Bible.Title}. {spec.Bible.Genre}. Tone: {spec.Bible.Tone}. Magic: {spec.Bible.Magic}. Never: {spec.Bible.Limits}."
                yield $"Starts at {spec.StartName}: {spec.StartDescription}"
                for hero in spec.Party do yield $"Hero: {hero.Name}, {hero.Concept}" ]
          for file in [ "worlds.json"; "worlds2.json" ] do
              for world in nodes (Path.Combine(__SOURCE_DIRECTORY__, file)) do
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
    for pack, folder in [ packA, args[2]; packB, args[3] ] do
        [ for world, plans in main pack |> List.groupBy (snd >> _.World) do
              let _, start, lines = find world
              yield $"######## WORLD {world}"
              yield! lines
              yield ""
              yield! plans |> List.collect (show (Set.singleton start) true) ]
        |> folderWrite folder "plans.txt"
    pairs |> List.mapi (fun index (left, right) -> $"{index + 1}: {left} or {right}") |> folderWrite args[2] "pairs.txt"
    [ for item in nodes "evals/briefs/typed.json" do
          let _, _, lines = find (text "Opening" item)
          yield $"""######## WORLD {text "Id" item}"""
          yield! lines
          yield "The player asked for:"
          yield (nonNull item["Brief"]).ToJsonString()
          yield ""
          yield! packA |> List.filter (fun (_, draft) -> draft.World = text "Id" item) |> List.collect (show Set.empty false) ]
    |> folderWrite args[2] "asked.txt"
    [ for world, all in places |> List.groupBy (fun (_, world, _, _, _) -> world) do
          let _, _, lines = find world
          yield $"######## WORLD {world}"
          yield! lines
          for number, _, _, _, (name, line) in all -> $"{number}: {name}. {line}" ]
    |> folderWrite args[2] "places.txt"
    [ for name, pack in [ "A", packA; "B", packB ] do
          for number, draft in pack -> $"{name} {number} {draft.Arm} {draft.Repeat}" ]
    |> folderWrite run "key.txt"
    printfn $"A {packA.Length} plans, {pairs.Length} pairs, {places.Length} places; B {packB.Length} plans; {drafts |> List.filter _.Arc.IsNone |> List.length} without a plan"
else
    let readers = [ for file in args[2..] -> nonNull (JsonNode.Parse(File.ReadAllText file)) ]
    let readA, readB = readers[0..1], readers[2..3]
    let share part whole = if whole = 0 then 0.0 else 100.0 * float part / float whole
    let twos (list: 'a list) = [ for index, first in List.indexed list do for second in List.skip (index + 1) list -> first, second ]
    let said (task: string) (number: string) (reader: JsonNode) = (let marks = nonNull reader[task] in (nonNull marks[number]).GetValue<bool>())
    let passes readers task (number, draft: Draft) = draft.Arc.IsSome && readers |> List.forall (said task number)
    let count readers pack task arm = main pack |> List.filter (fun (_, draft) -> draft.Arm = arm) |> List.filter (passes readers task) |> List.length

    // 1. Pairs of plans of one world and arm that are the same story.
    let means =
        [ for index, reader in List.indexed readA do
              let groups =
                  [ for world in (nonNull reader["groups"]).AsObject() do
                        for at, group in (nonNull world.Value).AsArray() |> Seq.choose Option.ofObj |> Seq.indexed do
                            for number in group.AsArray() |> Seq.choose Option.ofObj -> number.ToString(), (world.Key, at) ]
                  |> Map
              let same arm =
                  main packA |> List.filter (fun (_, draft) -> draft.Arm = arm && draft.Arc.IsSome) |> List.groupBy (snd >> _.World)
                  |> List.averageBy (fun (_, plans) ->
                      let all = plans |> List.map fst |> twos
                      share (all |> List.filter (fun (a, b) -> groups[a] = groups[b]) |> List.length) all.Length)
              printfn $"""1 same story, reader {index + 1}: H {same "H":F1}%% P {same "P":F1}%%"""
              same "H" - same "P" ]
    printfn $"MARK 1 fall {List.average means:F1} points (pass: 20)"

    // 2, 3. Both readers pass it; no plan is a fail.
    printfn $"""MARK 2 hangs: H {count readA packA "hangs" "H"} P {count readA packA "hangs" "P"} of 48 (pass: at most 3 fewer than H)"""
    printfn $"""MARK 3 suits: H {count readA packA "suits" "H"} P {count readA packA "suits" "P"} of 48 (pass: at most 3 fewer than H)"""
    let asked = packA |> List.filter (snd >> isBrief) |> List.filter (passes readA "keeps") |> List.length
    printfn $"MARK 3 keeps what was asked: {asked} of 6 (pass: 6)"

    // 4. A pair with a missing plan goes to the other arm.
    let byNumber = Map packA
    for index, reader in List.indexed readA do
        let won =
            pairs |> List.indexed
            |> List.filter (fun (at, (left, right)) ->
                let choice =
                    if byNumber[left].Arc.IsNone then right
                    elif byNumber[right].Arc.IsNone then left
                    else (let chosen = nonNull reader["pairs"] in (nonNull chosen[string (at + 1)]).ToString())
                byNumber[choice].Arm = "P")
            |> List.length
        printfn $"MARK 4 reader {index + 1}: rather P {won} of 48 (pass: 31)"

    // 5, 6. Names and pronouns, by code. No plan is a fail.
    let ofArm arm = drafts |> List.filter (fun draft -> draft.Arm = arm && not (isBrief draft))
    let people (draft: Draft) = draft.Arc |> Option.map _.Cast |> Option.defaultValue [] |> List.filter (fun entry -> entry.Kind = CastPerson)
    let placesOf (draft: Draft) = draft.Arc |> Option.map _.Cast |> Option.defaultValue [] |> List.filter (fun entry -> entry.Kind = CastPlace) |> List.length |> fun all -> max 0 (all - 1)
    let sharing arm =
        let all =
            ofArm arm |> List.groupBy _.World
            |> List.collect (fun (_, plans) -> plans |> List.map (people >> List.collect (_.Name >> words) >> List.filter (fun word -> word.Length > 2 && not (ordinary.Contains(word.ToLowerInvariant()))) >> Set.ofList) |> twos)
        share (all |> List.filter (fun (a, b) -> not (Set.intersect a b).IsEmpty) |> List.length) all.Length
    for arm in [ "P"; "N" ] do
        let exact (draft: Draft) =
            let names = draft.Rolled |> List.map _.Name
            draft.Arc.IsSome && people draft |> List.forall (fun entry -> List.contains entry.Name names) && (arm = "N" || people draft |> List.exists (fun entry -> entry.Name = names.Head))
        let given = [ for draft in ofArm arm do for entry in people draft do for who in draft.Rolled do if who.Name = entry.Name then entry.Pronouns = Some who.Pronouns ]
        printfn $"MARK 5 {arm} exact names: {ofArm arm |> List.filter exact |> List.length} of 48 (pass: 42); right pronouns {given |> List.filter id |> List.length} of {given.Length} (pass: 95%%)"
    printfn $"""MARK 6 pairs sharing a person's name word: H {sharing "H":F1}%% P {sharing "P":F1}%% N {sharing "N":F1}%% (pass: 10)"""

    // 7. Places.
    let inCast arm = ofArm arm |> List.averageBy (placesOf >> float)
    let good arm =
        let all = places |> List.filter (fun (_, _, its, _, _) -> its = arm)
        let yes = all |> List.filter (fun (number, _, _, _, _) -> readA |> List.forall (said "reason" number)) |> List.length
        float yes / 48.0, share yes all.Length
    let perPlan, portion = good "P"
    let perPlanH, portionH = good "H"
    printfn $"MARK 7 places with a reason to go, a plan: H {perPlanH:F1} ({portionH:F0}%% of its places) P {perPlan:F1} ({portion:F0}%%) (pass: P 5 of 7)"
    printfn $"""MARK 7 places the story itself uses, a plan: H {inCast "H":F2} P {inCast "P":F2} (pass: no fewer than H)"""

    // N, from pack B.
    printfn $"""N hangs: H {count readB packB "hangs" "H"} N {count readB packB "hangs" "N"} of 48 (pass: at most 3 fewer than H)"""
    printfn $"""N places a plan: H {inCast "H":F2} N {inCast "N":F2} (pass: at most 0.3 fewer than H)"""

    for arm in [ "H"; "P"; "N" ] do
        let all = ofArm arm
        let she = all |> List.collect people |> List.countBy _.Pronouns |> List.map (fun (pronouns, count) -> $"""{pronouns |> Option.map Pronouns.subject |> Option.defaultValue "none"} {count}""") |> String.concat ", "
        printfn $"{arm}: people a plan {all |> List.averageBy (people >> List.length >> float):F1} ({she}); {all |> List.averageBy _.Seconds:F1} s a plan, of it words {all |> List.averageBy _.Wording:F1}; {all |> List.filter _.Arc.IsNone |> List.length} without a plan"
