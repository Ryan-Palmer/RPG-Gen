// #533: the companion rule on every two people who ever stood together in a saved story, as if the party struck one of them.
// Far more chances for harm than the saved fights give. No model. Build first.
// Usage: dotnet fsi spikes/named-foe-533/pairs.fsx <runs folder> <sheet.txt>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let args = fsi.CommandLineArgs

let naming (person: Character) = Cues.namingWords person.Name |> List.map _.ToLowerInvariant() |> Set.ofList
let shared one other = Set.intersect (naming one) (naming other)

let drawn (struck: Character) (other: Character) =
    other.Attitude = Indifferent
    && other.StatBlock |> Option.exists ((<>) "commoner")
    && not (shared struck other).IsEmpty

type Pair = { Turn: Saved.Turn; Struck: Character; Other: Character }

/// Whether this person was in an earlier fight (logs before #360 have no `PaidFoes`).
let fought (turn: Saved.Turn) (person: Character) =
    turn.Earlier
    |> List.collect _.Events
    |> List.exists (function
        | FightBegan fight -> fight.Order |> List.exists (fun one -> one.Id = person.Id)
        | _ -> false)

let folder (pages: Saved.Turn list) =
    [ for turn in pages do
          let people =
              World.present turn.Before
              |> List.filter (fun person -> person.Kind = NonPlayer && person.Life = Alive && not (List.contains person.Id turn.Before.Party))

          for struck in people do
              for other in people do
                  if struck.Id <> other.Id then
                      { Turn = turn; Struck = struck; Other = other } ]

// Once for each two names with their attitudes and stat blocks, over every run.
let pairs =
    Saved.stories args[1]
    |> Seq.collect (fun story ->
        Saved.turns story
        |> folder
        |> List.distinctBy (fun pair -> pair.Struck.Id, pair.Other.Id, pair.Other.Attitude))
    |> Seq.distinctBy (fun pair -> pair.Struck.Name, pair.Other.Name, pair.Other.Attitude, pair.Other.StatBlock)
    |> Seq.toList

let open' = pairs |> List.filter (fun pair -> pair.Other.Attitude <> Hostile)
let hits = open' |> List.filter (fun pair -> drawn pair.Struck pair.Other)
let friendly = open' |> List.filter (fun pair -> pair.Other.Attitude = Friendly && drawn pair.Struck { pair.Other with Attitude = Indifferent })
let commoners = open' |> List.filter (fun pair -> pair.Other.StatBlock = Some "commoner" && not (shared pair.Struck pair.Other).IsEmpty)

printfn $"{pairs.Length} different pairs who stood together; {open'.Length} where the other is not Hostile; the rule draws in {hits.Length}"
printfn $"left out: {friendly.Length} for being Friendly, {commoners.Length} for a commoner's stat block (a shared word both times)"

// One case for two people, whichever is struck.
let cases = hits |> List.distinctBy (fun pair -> Set.ofList [ pair.Struck.Name; pair.Other.Name ]) |> List.randomShuffleWith (System.Random 5333) |> List.indexed

for index, pair in cases do
    let words = shared pair.Struck pair.Other |> String.concat ","
    printfn $"{index + 1:D3} {pair.Turn.Run} {pair.Turn.Story} p{pair.Turn.Page.Number} {pair.Struck.Name} [{pair.Struck.StatBlock}] ({pair.Struck.Attitude}) -> {pair.Other.Name} [{pair.Other.StatBlock}] shared={words} paid={pair.Turn.Before.PaidFoes.Contains pair.Other.Id} fought={fought pair.Turn pair.Other}"

File.WriteAllLines(
    args[2],
    [ for index, pair in cases do
          let pages = pair.Turn.Earlier |> List.rev |> List.truncate 2 |> List.rev |> List.map _.Narration |> String.concat "\n"
          $"### {index + 1:D3}\nPages before: {pages}\nThe player writes: (left out)\nThe heroes now fight: {pair.Struck.Name}\nThe person asked about: {pair.Other.Name} ({pair.Other.Concept}; {pair.Other.Visual})\n" ])

// ---------- the readers' answers (`<labels.tsv>`: case, A, B) ----------
if args.Length > 3 then
    let labels = File.ReadAllLines args[3] |> Array.skip 1 |> Array.map (fun line -> let cells = line.Split '\t' in cells[1], cells[2])

    let tally title (kept: (int * Pair) list) =
        let counts =
            kept
            |> List.countBy (fun (index, _) -> let a, b = labels[index] in if a = b then a else $"{a} or {b}")
            |> List.map (fun (answer, count) -> $"{answer} {count}")
            |> String.concat ", "

        printfn $"{title}: {kept.Length} cases: {counts}"

    tally "a shared name word, a fighter, not friendly" cases

    cases
    |> List.filter (fun (_, pair) -> Names.nameKey pair.Struck.Name <> Names.nameKey pair.Other.Name)
    |> tally "and not the same name"
