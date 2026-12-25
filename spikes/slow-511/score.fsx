// #511: the two readers' answers against the marks of docs/design/slow-exploring.md section 4. No model.
//   dotnet fsi spikes/slow-511/score.fsx <test-key.jsonl> <answers a.jsonl> <answers b.jsonl>
#load "../refs.fsx"

open RPGGen.Engine
open RPGGen.Eval

type Key = { Id: int; Arm: string; Story: string; Number: int; Dice: string }
type Answer = { Id: int; Gave: string; What: string; Finder: string; Clue: int; Against: bool; AgainstWhat: string }

let read file = Jsonl.read file |> Result.defaultWith failwith
let keys: Key list = read fsi.CommandLineArgs[1]
let answers index : Map<int, Answer> = read fsi.CommandLineArgs[index] |> List.map (fun (answer: Answer) -> answer.Id, answer) |> Map.ofList
let first, second = answers 2, answers 3
let items = keys |> List.map (fun key -> key, first[key.Id], second[key.Id])

/// The hero a line of the dice is about.
let heroOf (line: string) =
    let start = line.TrimStart('-', ' ')
    start.Substring(0, start.IndexOfAny [| ':'; ' ' |])

/// Another look or act that was won there may bring a find of its own.
let winners (key: Key) =
    key.Dice.Split '\n' |> Array.filter _.EndsWith("SUCCESS") |> Array.map heroOf |> Set.ofArray

let definite (answer: Answer) = answer.Gave = "definite"
let isWrong key (answer: Answer) = definite answer && answer.Finder <> "both" && answer.Finder <> "nobody" && answer.Finder <> "" && not ((winners key).Contains answer.Finder)

let agreed test some = some |> List.filter (fun (key, one, two) -> test key one && test key two)

for arm in [ "head"; "new" ] do
    let some = items |> List.filter (fun (key, _, _) -> key.Arm = arm)
    let count test = (agreed test some).Length
    printfn $"\n{arm}: {some.Length} pages"
    printfn $"  definite {count (fun _ answer -> definite answer)}; one reader only {some |> List.filter (fun (_, one, two) -> definite one <> definite two) |> List.length}"
    printfn $"  goes against an earlier page {count (fun _ answer -> answer.Against)}"
    printfn $"  a clue given {count (fun _ answer -> answer.Clue > 0)}; definite with no clue {count (fun _ answer -> definite answer && answer.Clue = 0)}"

    if arm = "new" then
        printfn $"  the find goes to the wrong hero {count isWrong}; one reader {some |> List.filter (fun (key, one, two) -> isWrong key one <> isWrong key two) |> List.length}"
        for key, one, two in agreed isWrong some do printfn $"    {key.Id}: {one.Finder}, {two.Finder}; the dice: {key.Dice}"

        let other, own = some |> List.partition (fun (key, _, _) -> key.Dice.Split '\n' |> Array.exists (fun line -> line.Contains ": notices what " && not (line.Contains "what the roll missed")))
        let share some = $"{(agreed (fun _ answer -> definite answer) some).Length} of {List.length some}"
        printfn $"  another hero noticed: definite on {share other}; the one who looked: {share own}"
        let strict = some |> List.filter (fun (key, _, _) -> key.Dice.Split '\n' |> Array.exists (fun line -> line.Contains ": notices what " && line.Contains "Perception"))
        let headOf (key: Key) = items |> List.find (fun (other, _, _) -> other.Arm = "head" && other.Story = key.Story && other.Number = key.Number)
        printfn $"  the strict form (Perception only) turns {strict.Length} of these; definite on {share strict}, head on the same looks {share (strict |> List.map (fun (key, _, _) -> headOf key))}"

    for key, one, two in agreed (fun _ answer -> answer.Against) some do printfn $"    against, {key.Id}: {one.AgainstWhat} | {two.AgainstWhat}"
