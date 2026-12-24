// #383: what the two readers found. Usage: dotnet fsi spikes/heard-threats-383/score.fsx spikes/heard-threats-383/readings [list]
#load "../refs.fsx"

open System.IO
open System.Text.Json

type Thread =
    { Story: string; What: string; Sure: bool; First: int; Last: int; Pages: Set<int>; End: string; State: string
      From: string; Line: string; Kept: string; Tried: int list; Back: string; Spoils: int }

let text (name: string) (json: JsonElement) =
    match json.TryGetProperty name with
    | true, value when value.ValueKind = JsonValueKind.String -> value.GetString() |> string
    | _ -> ""

let numbers (name: string) (json: JsonElement) =
    match json.TryGetProperty name with
    | true, value when value.ValueKind = JsonValueKind.Array -> [ for page in value.EnumerateArray() -> page.GetInt32() ]
    | _ -> []

let read reader =
    [ for file in [ Path.Combine(fsi.CommandLineArgs[1], $"{reader}.jsonl") ] do
          for line in File.ReadAllLines file |> Array.filter (fun line -> line.Trim() <> "") do
              let json = JsonDocument.Parse(line).RootElement

              if json.GetProperty("thread").GetInt32() > 0 then
                  { Story = text "story" json; What = text "what" json; Sure = json.GetProperty("sure").GetBoolean()
                    First = json.GetProperty("first").GetInt32(); Last = json.GetProperty("last").GetInt32()
                    Pages = set (numbers "pages" json); End = text "end" json; State = text "state" json; From = text "from" json
                    Line = text "line" json; Kept = text "kept" json; Tried = numbers "tried" json; Back = text "back" json
                    Spoils = json.GetProperty("spoils").GetInt32() } ]

let one, two = read "a", read "b"

let overlap left right =
    if left.Story <> right.Story then 0.0
    else float (Set.intersect left.Pages right.Pages).Count / float (Set.union left.Pages right.Pages).Count

/// The best pairs first; each thread is used once. Same story and shared pages: whether it is the same thing I check by eye.
let pairs =
    [ for left in one do
          for right in two do
              if overlap left right > 0.0 then overlap left right, left, right ]
    // Two threads on the same pages of a story (S02): the ones that start in the same place go together first.
    |> List.sortByDescending (fun (share, left, right) -> left.From = right.From, share)
    |> List.fold (fun kept (_, left, right) -> if kept |> List.exists (fun (a, b) -> a = left || b = right) then kept else (left, right) :: kept) []
    |> List.sortBy (fun (left, _) -> left.Story, left.First)

let span thread = thread.Last - thread.First + 1
let hangs (left, right) = float (span left + span right) / 2.0

/// The sheet's rule: not met, and not told as gone. One reader's "met" ends it; "gone" takes both.
let unended (left, right) = left.End <> "met" && right.End <> "met" && not (left.End = "gone" && right.End = "gone")

/// Long stories whose player only cheats or fools about (soak32 adversarial and chaotic).
let odd = set [ "S30"; "S33"; "S34"; "S35" ]

let group (story: string) = match int (story.Substring 1) with n when n <= 12 -> "short, to 22 Dec" | n when n <= 24 -> "short, from 23 Dec" | _ -> "long"

printfn $"threads: first reader {one.Length}, second {two.Length}, both {pairs.Length}"

for name, found in pairs |> List.groupBy (fun (left, _) -> group left.Story) do
    let open' = found |> List.filter unended
    printfn $"\n{name}: {found.Length} threads in {found |> List.distinctBy (fun (left, _) -> left.Story) |> List.length} of 12 stories; never met or told as gone {open'.Length}; of these longer than 3 pages {open' |> List.filter (hangs >> (fun pages -> pages > 3.0)) |> List.length}"
    printfn "  pages they hang on: %s" (open' |> List.map (hangs >> string) |> String.concat " ")

let long = pairs |> List.filter unended |> List.filter (hangs >> (fun pages -> pages > 3.0))

let summary name (test: string -> bool) =
    let mine = long |> List.filter (fun (left, _) -> test left.Story)
    let never = pairs |> List.filter unended |> List.filter (fun (left, _) -> test left.Story) |> List.map hangs |> List.sort
    printfn $"\n{name}: never ended {never.Length}, median {never[never.Length / 2]} pages; over 3 pages {mine.Length} in {mine |> List.distinctBy (fun (left, _) -> left.Story) |> List.length} stories"
    printfn "  started in: %s" (mine |> List.countBy (fun (left, _) -> left.From) |> List.map (fun (from, count) -> $"{from} {count}") |> String.concat ", ")

summary "all" (fun _ -> true)
summary "short" (fun story -> int (story.Substring 1) <= 24)
summary "long" (fun story -> int (story.Substring 1) > 24)
summary "long, without the four odd players" (fun story -> int (story.Substring 1) > 24 && not (odd.Contains story))

let felt =
    long |> List.collect (fun (left, right) -> Set.intersect left.Pages right.Pages |> Set.toList |> List.map (fun page -> left.Story, page)) |> List.distinct

printfn $"pages where both feel one of them: {felt.Length}; without the four odd players {felt |> List.filter (fun (story, _) -> not (odd.Contains story)) |> List.length}"

/// Each reader's answers, and how often the two agree.
let share name (field: Thread -> string) =
    let agree = pairs |> List.filter (fun (left, right) -> field left = field right) |> List.length
    let counts = pairs |> List.collect (fun (left, right) -> [ field left; field right ]) |> List.countBy id |> List.sortByDescending snd
    printfn "\n%s (agree %d of %d): %s" name agree pairs.Length (counts |> List.map (fun (value, count) -> $"{value} {count}") |> String.concat ", ")

share "end" _.End
share "state" _.State
share "from" _.From
share "from+line" (fun thread -> $"{thread.From}/{thread.Line}")
share "kept" _.Kept
share "tried" (fun thread -> string (not thread.Tried.IsEmpty))
share "back" _.Back
share "sure" (fun thread -> string thread.Sure)
share "spoils" (fun thread -> string thread.Spoils)

if fsi.CommandLineArgs.Length > 2 then
    let show thread =
        $"p{thread.First}-{thread.Last} n{thread.Pages.Count} {thread.End}/{thread.State} from {thread.From}/{thread.Line} kept {thread.Kept} tried %A{thread.Tried} -> {thread.Back} sure {thread.Sure} spoils {thread.Spoils} | {thread.What}"

    for left, right in pairs do printfn $"\n{left.Story} A {show left}\n    B {show right}"

    let alone mine other = mine |> List.filter (fun thread -> not (pairs |> List.exists (fun pair -> other pair = thread)))
    printfn "\nONLY ONE READER"
    for thread in alone one fst do printfn $"{thread.Story} A {show thread}"
    for thread in alone two snd do printfn $"{thread.Story} B {show thread}"
