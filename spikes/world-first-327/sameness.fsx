// #327 offline (no model): how alike story plans are. Reads the lines plans.fsx wrote, or step 1 of #223's drafts.
// The measure: take two plans of one group at random. How often do they share an invented name word (people; places)?
// Invented: the word is not in what the plan was told (world, start place, party). A name word: one that plans almost
// never write in lower case, so "Captain" and "Silent" do not count and "Vane" does. No hand-written list.
// Plot words: the mean overlap (Jaccard) of the telling words of the throughline, ending and act questions.
// Noise: 1,000 random groups of 24 of the same plans; the range that holds 95% of them.
// Usage: dotnet fsi spikes/world-first-327/sameness.fsx <plans.jsonl> [<223 step 1 drafts.jsonl>]
open System
open System.IO
open System.Text.Json.Nodes
open System.Text.RegularExpressions

let text (name: string) (node: JsonNode) =
    match node[name] with
    | null -> ""
    | value -> value.ToString()

let items (name: string) (node: JsonNode) =
    match node[name] with
    | :? JsonArray as array -> array |> Seq.choose Option.ofObj |> List.ofSeq
    | _ -> []

type Plan = { World: string; Run: string; Given: Set<string>; Cast: (string * string * string) list; Plot: string; All: string }

let words (value: string) =
    [ for found in Regex.Matches(value, @"\p{L}[\p{L}\-]*(?:'\p{L}+)?") -> found.Value ]
    |> List.collect (fun word -> word.Split '-' |> List.ofArray)
    |> List.map (fun word -> Regex.Replace(word, "'s$", ""))

let low (value: string) = value.ToLowerInvariant()

let planOf world run given (arc: JsonNode) =
    let cast = items "Cast" arc |> List.map (fun entry -> text "Kind" entry, text "Name" entry, text "Role" entry + " " + text "Wants" entry)
    let acts = items "Acts" arc
    { World = world
      Run = run
      Given = words given |> List.map low |> Set.ofList
      Cast = cast
      Plot = String.Join(" ", text "Throughline" arc :: text "Ending" arc :: (acts |> List.map (text "Question")))
      All = Regex.Replace(arc.ToJsonString().Replace("\\u0027", "'"), "\"[A-Za-z]+\":", " ") }

let saved =
    File.ReadLines fsi.CommandLineArgs[1]
    |> Seq.map (JsonNode.Parse >> nonNull)
    |> Seq.filter (fun node -> text "Kind" node = "plain" && text "World" node <> "?")
    |> Seq.map (fun node -> planOf (text "World" node) (text "Run" node) (text "Given" node) (nonNull node["Arc"]))
    |> List.ofSeq

let givenOf world = saved |> List.filter (fun plan -> plan.World = world) |> List.map _.Given |> Set.unionMany

let step1 =
    match fsi.CommandLineArgs with
    | [| _; _; path |] ->
        [ for node in File.ReadLines path |> Seq.map (JsonNode.Parse >> nonNull) do
              match node["Draft"] with
              | null -> ()
              | draft ->
                  let book = text "Book" node
                  let world = if book.StartsWith "bell" then "The Drowned Bell" elif book.StartsWith "compass" then "The Silver Compass" else "Under Greyhollow"
                  text "Request" node, { planOf world book "" draft with Given = givenOf world } ]
    | _ -> []

let everything = saved @ List.map snd step1

/// How often each word is written with and without a capital, over all plans.
let lower, upper =
    let all = everything |> Seq.collect (_.All >> words) |> Seq.countBy id |> List.ofSeq
    let isLow (word: string) = Char.IsLower word[0]
    let total list = list |> List.groupBy (fst >> low) |> List.map (fun (word, group) -> word, List.sumBy snd group) |> Map.ofList
    all |> List.filter (fst >> isLow) |> total, all |> List.filter (fst >> isLow >> not) |> total

let count (table: Map<string, int>) word = table |> Map.tryFind word |> Option.defaultValue 0
let isName word = float (count lower word) < 0.05 * float (count lower word + count upper word)

let people (plan: Plan) =
    plan.Cast |> List.filter (fun (kind, _, _) -> kind.Contains "Person" || kind.Contains "Creature")
    |> List.collect (fun (_, name, _) -> words name) |> List.map low
    |> List.filter (fun word -> word.Length > 2 && not (plan.Given.Contains word) && isName word) |> Set.ofList

let places (plan: Plan) =
    plan.Cast |> List.filter (fun (kind, _, _) -> kind.Contains "Place")
    |> List.collect (fun (_, name, _) -> words name) |> List.map low
    |> List.filter (fun word -> word.Length > 3 && not (plan.Given.Contains word)) |> Set.ofList

let common =
    let holding = everything |> List.map (fun plan -> words plan.Plot |> List.map low |> Set.ofList)
    holding |> Seq.collect id |> Seq.countBy id |> Seq.filter (fun (_, n) -> float n > 0.1 * float holding.Length) |> Seq.map fst |> Set.ofSeq

let plot (plan: Plan) = words plan.Plot |> List.map low |> List.filter (fun word -> word.Length > 3) |> Set.ofList

let pairs (list: 'a array) = seq { for i in 0 .. list.Length - 2 do for j in i + 1 .. list.Length - 1 -> list[i], list[j] }
let share (sets: Set<string> array) = pairs sets |> Seq.averageBy (fun (a, b) -> if Set.isEmpty (Set.intersect a b) then 0.0 else 1.0)
let overlap (sets: Set<string> array) =
    pairs sets |> Seq.averageBy (fun (a, b) -> let all = Set.union a b in if all.IsEmpty then 0.0 else float (Set.intersect a b).Count / float all.Count)

let rng = Random 327
let noise (size: int) measure (sets: Set<string> array) =
    let sample _ =
        let all = Array.copy sets
        rng.Shuffle all
        measure (Array.truncate size all)

    let found = Array.init 1000 sample |> Array.sort
    found[25], found[974]

let report name (plans: Plan list) =
    let line label pick measure =
        let sets = plans |> List.map pick |> List.toArray
        let low, high = if sets.Length > 30 then noise 24 measure sets else nan, nan
        $"{label} {100.0 * measure sets:F0}%% ({100.0 * low:F0}-{100.0 * high:F0})"
    printfn $"""{name} n={plans.Length}: {line "people" people share}, {line "places" places share}, {line "plot words" plot overlap}"""

let top pick (plans: Plan list) =
    plans |> List.collect (pick >> Set.toList) |> List.countBy id |> List.sortByDescending snd |> List.truncate 14
    |> List.map (fun (word, n) -> $"{word} {100.0 * float n / float plans.Length:F0}%%") |> String.concat ", "

printfn "== Saved plans, by world"
for world, plans in saved |> List.groupBy _.World do
    report world plans
    printfn $"   people: {top people plans}"
    printfn $"   places: {top places plans}"

printfn "== Two plans of different worlds"
let cross pick =
    let groups = saved |> List.groupBy _.World |> List.map (snd >> List.map pick)
    [ for i in 0 .. groups.Length - 2 do
          for j in i + 1 .. groups.Length - 1 do
              for a in groups[i] do for b in groups[j] -> if Set.isEmpty (Set.intersect a b) then 0.0 else 1.0 ]
    |> List.average
printfn $"people {100.0 * cross people:F0}%%, places {100.0 * cross places:F0}%%"

printfn "== By day, all worlds"
for day, plans in saved |> List.groupBy (fun plan -> plan.Run[..7]) do if plans.Length > 9 then report day plans

printfn "== Words that make names: people, all worlds"
printfn $"{top people saved}"
let distinctNames = saved |> List.collect (people >> Set.toList) |> List.distinct
printfn $"{distinctNames.Length} different name words in {saved.Length} plans"

if not step1.IsEmpty then
    printfn "== #223 step 1: the same six books, today's request (A) and code's picks (D)"
    for request, group in step1 |> List.groupBy fst |> List.sortBy fst do
        let plans = List.map snd group
        report request plans
        let perWorld pick measure = plans |> List.groupBy _.World |> List.averageBy (fun (_, plans) -> plans |> List.map pick |> List.toArray |> measure)
        printfn $"   within a world: people {100.0 * perWorld people share:F0}%%, places {100.0 * perWorld places share:F0}%%, plot words {100.0 * perWorld plot overlap:F1}%%"
        printfn $"   people: {top people plans}"
        printfn $"   places: {top places plans}"

printfn "== Men and women, by the words of the role and wants"
let has (pattern: string) (value: string) = Regex.IsMatch(value, pattern, RegexOptions.IgnoreCase)
let sexes =
    saved |> List.collect (fun plan -> plan.Cast |> List.filter (fun (kind, _, _) -> kind.Contains "Person"))
    |> List.countBy (fun (_, name, about) ->
        let all = name + " " + about
        match has @"\b(he|him|his|himself|man|men|father|brother|son|husband|boy|lord|baron|king)\b" all, has @"\b(she|her|hers|herself|woman|women|mother|sister|daughter|wife|widow|girl|lady|baroness|queen|matron|matriarch)\b" all with
        | true, false -> "man" | false, true -> "woman" | true, true -> "both" | _ -> "not said")
printfn $"%A{sexes}"
