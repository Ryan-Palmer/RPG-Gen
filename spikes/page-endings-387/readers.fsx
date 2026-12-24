// Runs only with the first design's code, taken out on 24 December: check out 32b9c330 to use it.
// The blind readers' packets for tell.fsx's runs (#387) and their scores. No model.
//   dotnet fsi spikes/page-endings-387/readers.fsx make <run folder> <head> <head again> <new> <packet folder>
//   dotnet fsi spikes/page-endings-387/readers.fsx score <packet folder>
//   dotnet fsi spikes/page-endings-387/readers.fsx counts <run folder> <arm> [<arm> ...]   (E8, and what is only reported)
// Each packet: endings.md (reader-kinds.md), pairs.md and sets.md (reader-pairs.md); half of the pairs are head beside head.
// Readers write kinds-<name>.jsonl, pairs-<name>.jsonl and sets-<name>.jsonl. key.json must stay unread.
#load "../same-images-381/common.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Common

type Row =
    { Story: string
      Number: int
      Input: string
      Beat: string
      Facts: string list
      Ending: PageEnding option
      Text: string }

/// The fields of a run's row that only the counts read.
type Counted =
    { Ops: string list
      Rejected: int
      Repaired: bool
      Beat: string
      Offered: PageEnd list option
      Ending: PageEnding option
      ResolveSeconds: float option
      NarrateSeconds: float option
      Text: string }

type Ended = { Arm: string; Chosen: string }
type Sides = { A: string; B: string }

type Key =
    { Endings: Ended list
      Pairs: Sides list
      Sets: Sides list }

type Kinds = { Id: int; Page: string; Beat: string }

type Pair =
    { Id: int
      Better: string // A, B or none
      LeftOutA: bool
      LeftOutB: bool
      AddedA: bool
      AddedB: bool
      PictureA: bool
      PictureB: bool
      PressA: bool
      PressB: bool }

type Set = { Id: int; Alike: string } // A, B or none

let sentences (text: string) =
    Regex.Split(text.Trim(), @"(?<=[.!?]['""\u201d]?)\s+") |> List.ofArray

let lastTwo text =
    let all = sentences text
    all |> List.skip (max 0 (all.Length - 2)) |> String.concat " "

let write folder name (lines: string list) =
    File.WriteAllText(Path.Combine(folder, name), String.concat "\n\n" lines)

let make (run: string) (head: string) (again: string) (fresh: string) (packet: string) =
    let random = Random 387

    let read arm =
        Jsonl.read<Row> (Path.Combine(run, arm + ".jsonl"))
        |> orFail
        |> List.map (fun row -> (row.Story, row.Number), row)
        |> Map.ofList

    let arms = [ head; again; fresh ] |> List.map (fun arm -> arm, read arm) |> Map.ofList

    // A page that an arm did not tell is left out of all three.
    let pages =
        arms[head].Keys
        |> Seq.filter (fun page -> arms.Values |> Seq.forall _.ContainsKey(page))
        |> List.ofSeq

    let endings =
        [ for arm in [ head; again; fresh ] do
              for page in pages -> arm, arms[arm][page] ]
        |> List.randomShuffleWith random

    /// `other` beside head, on sides drawn by lot.
    let sided other = if random.Next 2 = 0 then { A = head; B = other } else { A = other; B = head }

    let pairs =
        [ for other in [ fresh; again ] do
              for page in pages -> sided other, page ]
        |> List.randomShuffleWith random

    // Six pages of six stories in each set, the same six on both sides.
    let six () =
        pages |> List.groupBy fst |> List.randomSampleWith random 6 |> List.map (snd >> List.randomChoiceWith random)

    let sets =
        [ for other in [ fresh; again ] do
              for _ in 1..20 -> sided other, six () ]
        |> List.randomShuffleWith random

    Directory.CreateDirectory packet |> ignore

    endings
    |> List.mapi (fun index (_, row) ->
        $"[{index + 1}] PLAYER: {row.Input}\nWHAT HAPPENED: {row.Beat}\nTHE PAGE ENDS: {lastTwo row.Text}")
    |> write packet "endings.md"

    let side (name: string) (row: Row) =
        let facts = row.Facts |> List.map (fun fact -> $"- {fact}") |> String.concat "\n"
        $"{name}, WHAT HAPPENED: {row.Beat}\n{facts}\n{name}, THE PAGE: {row.Text}"

    pairs
    |> List.mapi (fun index (sides, page) ->
        let a, b = arms[sides.A][page], arms[sides.B][page]
        let first, second = side "A" a, side "B" b
        $"## {index + 1}\nPLAYER: {a.Input}\n{first}\n{second}")
    |> write packet "pairs.md"

    let lastLines (arm: string) (chosen: (string * int) list) =
        chosen
        |> List.map (fun page ->
            let row = arms[arm][page]
            "- " + (sentences row.Text |> List.last))
        |> String.concat "\n"

    sets
    |> List.mapi (fun index (sides, chosen) -> $"## {index + 1}\nA\n{lastLines sides.A chosen}\nB\n{lastLines sides.B chosen}")
    |> write packet "sets.md"

    let role arm = if arm = fresh then "new" elif arm = again then "again" else "head"
    let roles (sides: Sides) = { A = role sides.A; B = role sides.B }

    let key =
        { Endings =
            endings
            |> List.map (fun (arm, row) ->
                { Arm = role arm
                  Chosen = row.Ending |> Option.map (_.Ends >> string) |> Option.defaultValue "" })
          Pairs = pairs |> List.map (fst >> roles)
          Sets = sets |> List.map (fst >> roles) }

    File.WriteAllText(Path.Combine(packet, "key.json"), Json.serialize key)
    printfn $"{pages.Length} pages: {endings.Length} endings, {pairs.Length} pairs, {sets.Length} pairs of sets"

let score (packet: string) =
    let key = File.ReadAllText(Path.Combine(packet, "key.json")) |> Json.deserialize<Key> |> orFail

    let answers name =
        Directory.GetFiles(packet, $"{name}-*.jsonl") |> List.ofArray |> List.sort

    let share hits (rows: 'row list) =
        let count = rows |> List.filter hits |> List.length
        $"{count}/{rows.Length} {percent count rows.Length}"

    for file in answers "kinds" do
        let rows = Jsonl.read<Kinds> file |> orFail |> List.map (fun row -> key.Endings[row.Id - 1], row)
        printfn $"{Path.GetFileName file}"
        let isEmpty (_, row: Kinds) = row.Page = "sign" || row.Page = "mood"

        for arm in [ "head"; "again"; "new" ] do
            let own = rows |> List.filter (fun (ended, _) -> ended.Arm = arm)
            let kinds = own |> List.countBy (fun (_, row) -> row.Page) |> List.sortByDescending snd
            printfn $"  E1 {arm}: empty {share isEmpty own}; E2 {kinds}"

        // The design's own check: the page still ends on nothing, though the Resolver chose something else.
        let chosen = rows |> List.filter (fun (ended, _) -> ended.Chosen <> "" && ended.Chosen <> "Sign")
        printfn $"  new, empty though another kind was chosen: {share isEmpty chosen}"

    /// How often `other` is named where a reader chose, in the pairs of `other` with head.
    let named other (rows: (Sides * string) list) =
        rows
        |> List.filter (fun (sides, _) -> sides.A = other || sides.B = other)
        |> List.choose (fun (sides, choice) ->
            match choice with
            | "A" -> Some sides.A
            | "B" -> Some sides.B
            | _ -> None)
        |> share ((=) other)

    for file in answers "sets" do
        let rows = Jsonl.read<Set> file |> orFail |> List.map (fun row -> key.Sets[row.Id - 1], row.Alike)
        let fresh, again = named "new" rows, named "again" rows
        printfn $"{Path.GetFileName file}: E3 more alike: new {fresh}; head again {again}"

    for file in answers "pairs" do
        let rows = Jsonl.read<Pair> file |> orFail |> List.map (fun row -> key.Pairs[row.Id - 1], row)
        let better = rows |> List.map (fun (sides, row) -> sides, row.Better)
        let fresh, again = named "new" better, named "again" better
        printfn $"{Path.GetFileName file}: E4 better: new {fresh}; head again {again}"

        // Every side of every pair, under its arm; head's in the pairs with new only.
        let sides =
            rows
            |> List.collect (fun (sides, row) ->
                let withNew = sides.A = "new" || sides.B = "new"
                let name arm = if arm = "head" && not withNew then "head beside again" else arm

                [ name sides.A, (row.LeftOutA, row.AddedA, row.PictureA, row.PressA)
                  name sides.B, (row.LeftOutB, row.AddedB, row.PictureB, row.PressB) ])

        for arm, own in sides |> List.groupBy fst |> List.sortBy fst do
            let of' test = own |> List.map snd |> share test
            let leftOut, added = of' (fun (yes, _, _, _) -> yes), of' (fun (_, yes, _, _) -> yes)
            let picture, press = of' (fun (_, _, yes, _) -> yes), of' (fun (_, _, _, yes) -> yes)
            printfn $"  {arm}: E5 left out {leftOut}, added {added}; E6 picture {picture}; E7 presses {press}"

/// `SamenessMetrics.menace`, frozen with #358.
let menace =
    Regex(
        @"\b(shadow|dark|silence|loom|wait|closer|approach|depths|gloom|void|unseen|lurk|hungry|fog|mist(?!ake|ook|er|ress|rust))",
        RegexOptions.IgnoreCase
    )

let counts (run: string) (arm: string) =
    let rows = Jsonl.read<Counted> (Path.Combine(run, arm + ".jsonl")) |> orFail
    let mean value = rows |> List.averageBy (value >> float)
    let of' test (texts: string list) = percent (texts |> List.filter test |> List.length) texts.Length
    let dark: string -> bool = menace.IsMatch
    let told = rows |> List.map (fun row -> sentences row.Text |> List.rev)
    let last = told |> List.map List.head
    let before = told |> List.choose (List.tryItem 1)
    let others = told |> List.collect List.tail
    let ops, rejected = mean _.Ops.Length, mean _.Rejected
    let repaired = percent (rows |> List.filter _.Repaired |> List.length) rows.Length
    printfn $"{arm}: {rows.Length} pages; E8 ops {ops:F2}, first rejections {rejected:F2} a page, repaired {repaired}"
    let words, beat = mean (fun row -> (Text.words row.Text).Length), mean (fun row -> (Text.words row.Beat).Length)
    printfn $"  dark: last sentence {of' dark last}, the one before {of' dark before}, all others {of' dark others}; {words:F0} words, beat {beat:F0}"

    let time (name: string) (seconds: float list) =
        if not seconds.IsEmpty then
            let sorted = List.sort seconds
            let at share = sorted[int (share * float (sorted.Length - 1))]
            printfn $"  E11 {name}: p50 {at 0.5:F2} s, p95 {at 0.95:F2} s"

    time "resolve" (rows |> List.choose _.ResolveSeconds)
    time "narrate" (rows |> List.choose _.NarrateSeconds)

    let kinds = rows |> List.choose _.Ending |> List.countBy _.Ends
    let signs = kinds |> List.filter (fst >> _.IsSign) |> List.sumBy snd
    let offered = rows |> List.filter (_.Offered >> Option.exists (List.contains PageEnd.Sign)) |> List.length

    if offered > 0 then
        // Play offers Sign on every page with none on the two before it, so a share p of the offers gives p / (1 + 2p) of the pages.
        let taken = float signs / float offered
        printfn $"  kinds {kinds}; Sign taken on {signs} of {offered} offers, so about {100.0 * taken / (1.0 + 2.0 * taken):F0}%% of pages in play"

match List.ofArray fsi.CommandLineArgs |> List.tail with
| [ "make"; run; head; again; fresh; packet ] -> make run head again fresh packet
| [ "score"; packet ] -> score packet
| "counts" :: run :: arms -> arms |> List.iter (counts run)
| _ -> printfn "make <run> <head> <head again> <new> <packet> | score <packet>"
