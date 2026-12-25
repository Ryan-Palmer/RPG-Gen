// #482: makes the readers' file and scores their answers (docs/design/another-story.md § 4). Committed before the run. No model.
// The key stays in the run folder. The masking and the readers' questions are #327's (marks2.fsx).
// Usage: dotnet fsi spikes/another-story-482/marks.fsx <runs folder> <pack1 | pack2 | score1 | score2> <run folder> <folder for the reader, or the answers: one file, or two>
#load "common.fsx"

open System
open System.IO
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Common

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let runs, mode, run = args[0], args[1], args[2]
let first = mode.EndsWith "1"
let drafts = readLines<Draft> (Path.Combine(run, "drafts.jsonl"))
let worlds = if first then usedWorlds else newWorlds

let shuffled (seed: string) (items: 'a list) =
    let order = List.toArray items
    Random(seedOf seed).Shuffle order
    List.ofArray order

/// A world's plans in a seeded order, with blind numbers.
let numbered =
    drafts
    |> List.groupBy _.World
    |> List.collect (fun (world, plans) -> shuffled $"pack{world}" plans |> List.mapi (fun index draft -> $"{world}-{index + 1:D2}", draft))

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

/// Step 1's told stories, which its reader sees too.
let told = if first then worlds |> List.map (fun (world, _) -> world, savedPlans runs world) else []
let arcs = (drafts |> List.choose _.Arc) @ (told |> List.collect snd)

/// Words some plan writes in small letters are ordinary; the rest of a name is invented.
let ordinary = arcs |> List.collect (linesOf >> List.collect words) |> List.filter (fun word -> Char.IsLower word[0]) |> Set.ofList

/// People, creatures and places other than the start become "Person 1", "Place 2": the whole name, then its invented words.
let masked (start: string) (arc: Arc) =
    let hidden =
        arc.Cast
        |> List.filter (fun entry -> entry.Kind <> CastThing && entry.Name <> start)
        |> List.mapi (fun index entry -> entry.Name, (if entry.Kind = CastPlace then $"Place {index + 1}" else $"Person {index + 1}"))
    let parts =
        [ for name, mask in hidden do
              (if name.StartsWith "The " then name.Substring 4 else name), mask
              for word in words name do
                  if word.Length > 2 && Char.IsUpper word[0] && not (ordinary.Contains(word.ToLowerInvariant())) then word, mask ]
        |> List.sortByDescending (fst >> _.Length)
    linesOf arc
    |> List.map (fun line ->
        parts |> List.fold (fun (line: string) (name, mask) -> Regex.Replace(line, $@"\b{Regex.Escape name}\b", mask)) line)

/// The world's own words, as the readers see them.
let about (spec: Setup.OpeningSpec) =
    [ $"{spec.Bible.Title}. {spec.Bible.Genre}. Tone: {spec.Bible.Tone}. Magic: {spec.Bible.Magic}. Never: {spec.Bible.Limits}."
      $"Starts at {spec.StartName}: {spec.StartDescription}"
      for hero in spec.Party do $"Hero: {hero.Name}, {hero.Concept}" ]

if mode.StartsWith "pack" then
    Directory.CreateDirectory args[3] |> ignore
    let plans =
        [ for world, spec in worlds do
              yield $"######## WORLD {world}"
              yield! about spec
              yield ""
              for number, stories in told do
                  if number = world then
                      for index, arc in List.indexed stories do
                          yield $"==== STORY ALREADY TOLD {index + 1}"
                          yield! masked spec.StartName arc
                          yield ""
              for number, draft in numbered do
                  if draft.World = world then
                      let compare = if not first then "" elif draft.Told = 1 then " (compare with story 1 only)" else $" (compare with stories 1 to {draft.Told})"
                      yield $"---- {number}{compare}"
                      match draft.Arc with
                      | Some arc -> yield! masked spec.StartName arc
                      | None -> yield "NO PLAN"
                      yield "" ]
    File.WriteAllLines(Path.Combine(args[3], "plans.txt"), plans)
    File.WriteAllLines(Path.Combine(run, "key.txt"), [ for number, draft in numbered -> $"{number} {draft.Arm} {draft.Story} told {draft.Told}" ])
    printfn $"{numbered.Length} plans, {drafts |> List.filter _.Arc.IsNone |> List.length} missing"
else
    let readers = [ for file in args[3..] -> nonNull (JsonNode.Parse(File.ReadAllText file)) ]
    let said (task: string) (number: string) (reader: JsonNode) = (let marks = nonNull reader[task] in (nonNull marks[number]).GetValue<bool>())
    /// A plan that is missing, or that one reader refuses, fails.
    let fails task (number, draft: Draft) = draft.Arc.IsNone || not (readers |> List.forall (said task number))
    let count test list = list |> List.filter test |> List.length
    let word passed = if passed then "met" else "FAILED"
    let seconds (plans: Draft list) = plans |> List.averageBy _.Seconds

    if first then
        let scored =
            [ for arm in [ "T"; "K" ] do
                  let mine = numbered |> List.filter (fun (_, draft) -> draft.Arm = arm)
                  let isNew (number, draft: Draft) = draft.Arc.IsSome && not (said "again" number readers.Head)
                  let fresh, loose, odd = count isNew mine, count (fails "hangs") mine, count (fails "suits") mine
                  let after told = mine |> List.filter (fun (_, draft) -> draft.Told = told) |> count isNew
                  let inside = fresh >= 9 && loose <= 2 && odd <= 2
                  let verdict = if inside then "stays in" else "is out"
                  printfn $"{arm}: new {fresh} of {mine.Length} (told of one {after 1}, of four {after 4}); does not hang together {loose}; does not suit {odd}; {seconds (List.map snd mine):F1} s: {verdict}"
                  if inside then arm, fresh ]
        match scored with
        | [] -> printfn "STOP: neither way is left"
        | left -> printfn $"GOES ON: {left |> List.maxBy snd |> fst}" // the first of equals: T
    else
        let today = "H"
        let way = drafts |> List.map _.Arm |> List.find ((<>) "H")
        let groups =
            [ for reader in readers ->
                  [ for world in (nonNull reader["groups"]).AsObject() do
                        for at, group in (nonNull world.Value).AsArray() |> Seq.choose Option.ofObj |> Seq.indexed do
                            for number in group.AsArray() |> Seq.choose Option.ofObj -> number.ToString(), (world.Key, at) ]
                  |> Map ]
        /// Stories 1 to 4 of a world in this arm: story 1 is today's in both.
        let row arm world =
            numbered |> List.filter (fun (_, draft) -> draft.World = world && (draft.Story = 1 || (draft.Arm = arm && draft.Story <= 4))) |> List.sortBy (snd >> _.Story)
        let twos list = [ for index, one in List.indexed list do for other in List.skip (index + 1) list -> one, other ]
        /// A pair with a missing plan counts as the same story.
        let same (groups: Map<string, string * int>) ((a, left: Draft), (b, right: Draft)) = left.Arc.IsNone || right.Arc.IsNone || groups[a] = groups[b]
        let pairs arm groups = worlds |> List.sumBy (fst >> row arm >> twos >> count (same groups))
        let marks arm = groups |> List.map (pairs arm)
        let mean = marks way |> List.averageBy float
        printfn $"MARK 1 same story, of {6 * worlds.Length} pairs, each reader: {way} %A{marks way}, today %A{marks today}: {word (mean <= 12.0)} (at most 12)"
        let later arm = numbered |> List.filter (fun (_, draft) -> draft.Arm = arm && draft.Story >= 2 && draft.Story <= 4)
        for number, task in [ 2, "hangs"; 3, "suits" ] do
            let mine, todays = count (fails task) (later way), count (fails task) (later "H")
            printfn $"MARK {number} {task}, failures of 24: {way} {mine}, today {todays}: {word (mine <= todays + 2)} (at most 2 more)"

        // Mark 4: a capital word inside a sentence that is in no name of the cast and nowhere in the world's own words.
        let strange (draft: Draft) =
            match draft.Arc with
            | None -> [ "no plan" ]
            | Some arc ->
                let spec = worlds |> List.find (fst >> (=) draft.World) |> snd
                let known =
                    [ yield! about spec |> List.collect words
                      yield! arc.Cast |> List.collect (_.Name >> words)
                      yield! arc.Acts |> List.collect (_.Front.Name >> words) ]
                    |> List.map _.ToLowerInvariant()
                    |> Set.ofList
                [ yield arc.Throughline
                  yield arc.Opening.Situation
                  yield! arc.Acts |> List.collect (fun act -> [ act.Question; act.Front.Wants ])
                  yield! arc.Beats |> List.map _.What ]
                |> List.collect (fun text ->
                    [ for found in Regex.Matches(text, @"(?<=[\p{L},;]\s+)\p{Lu}\p{L}{2,}") -> found.Value ])
                |> List.filter (fun word -> not (known.Contains(word.ToLowerInvariant())) && not (ordinary.Contains(word.ToLowerInvariant())))
                |> List.distinct
        let named arm = later arm |> List.map (snd >> strange) |> List.filter (List.isEmpty >> not)
        printfn $"MARK 4 names, failures of 24: {way} {(named way).Length}, today {(named today).Length}: {word ((named way).Length <= (named today).Length + 2)} (at most 2 more) %A{named way} %A{named today}"

        // Reported.
        let names (draft: Draft) = draft.Arc |> Option.map (fun arc -> arc.Cast |> List.skip 1 |> List.map _.Name.ToLowerInvariant()) |> Option.defaultValue [] |> Set.ofList
        let telling (text: string) = words text |> List.map _.ToLowerInvariant() |> List.filter (fun word -> word.Length >= 5) |> Set.ofList
        for arm in [ way; "H" ] do
            for story in 2..4 do
                let again (groups: Map<string, string * int>) =
                    worlds
                    |> List.filter (fun (world, _) ->
                        let all = row arm world
                        List.take (story - 1) all |> List.exists (fun earlier -> same groups (earlier, all[story - 1])))
                    |> List.length
                printfn $"{arm} story {story} is an earlier one again, of {worlds.Length} worlds, each reader: %A{List.map again groups}"
            let rows = worlds |> List.map (fst >> row arm >> List.map snd)
            let back = rows |> List.sumBy (fun all -> [ 1..3 ] |> List.filter (fun at -> not (Set.intersect (names all[at]) (all |> List.take at |> List.map names |> Set.unionMany)).IsEmpty) |> List.length)
            printfn $"{arm}: {back} of 24 plans have a name of an earlier story of the row; {seconds (later arm |> List.map snd):F1} s a plan"
            // How many of the earlier plot lines' own words are in the new plot line; the world's words do not count.
            let shares =
                [ for (world, spec), all in List.zip worlds rows do
                      for at in 1..3 do
                          match all[at].Arc, all |> List.take at |> List.choose _.Arc with
                          | Some arc, (_ :: _ as earlier) ->
                              let mine = telling (plotLine arc) - telling (String.concat " " (about spec))
                              let theirs = earlier |> List.map (plotLine >> telling) |> Set.unionMany
                              if not mine.IsEmpty then 100.0 * float (Set.intersect mine theirs).Count / float mine.Count
                          | _ -> () ]
            printfn $"{arm}: {List.average shares:F0}%% of a plot line's own words were in an earlier one of its row"
        let fifth = numbered |> List.filter (fun (_, draft) -> draft.Story = 5)
        let again (groups: Map<string, string * int>) = fifth |> count (fun plan -> row way (snd plan).World |> List.exists (fun earlier -> same groups (earlier, plan)))
        printfn $"""FIFTH stories: {fifth.Length}; an earlier one again, each reader %A{List.map again groups}; does not hang together {count (fails "hangs") fifth}; does not suit {count (fails "suits") fifth}"""
