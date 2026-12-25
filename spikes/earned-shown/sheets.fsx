// #380 step P: the readers' cards and the marks. No model.
//   dotnet fsi spikes/earned-shown/sheets.fsx blind <set> <proofs.jsonl> <folder>   finds.md (sheet 1), pages.md (the floor)
//   dotnet fsi spikes/earned-shown/sheets.fsx match <set> <proofs.jsonl> <folder>   same.md, proofs.md, key.tsv (after finds-a, finds-b, pages-c, pages-d .tsv)
//   dotnet fsi spikes/earned-shown/sheets.fsx marks <set> <proofs.jsonl> <folder>   (after same-m, same-n, proofs-m, proofs-n .tsv)
open System
open System.IO
open System.Text.Json

let args = fsi.CommandLineArgs |> Array.skip 1
let folder = args[3]
let at name = Path.Combine(folder, name)
let text (name: string) (from: JsonElement) = string (from.GetProperty(name).GetString())

let starts =
    [ for held in
          JsonDocument
              .Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, $"{args[1]}.json")))
              .RootElement.EnumerateArray() -> text "Id" held, held.GetProperty "Start" ]

let lines = [ for line in File.ReadLines args[2] -> JsonDocument.Parse(line).RootElement ]

let proofs =
    lines
    |> List.choose (fun line -> line.GetProperty("Proof").EnumerateArray() |> Seq.tryHead |> Option.map (fun proof -> text "Id" line, proof))
    |> Map.ofList

let start id = starts |> List.find (fst >> (=) id) |> snd
let flat (words: string) = words.ReplaceLineEndings " "

/// A reader's file: the card's id, then its columns.
let answers name =
    [ for line in File.ReadLines(at name) do
          if line.Trim() <> "" then
              let parts = line.Split '\t' |> Array.map _.Trim()
              parts[0], List.ofArray parts[1..] ]
    |> Map.ofList

let shuffled (seed: int) items =
    let rng = Random seed
    items |> List.sortBy (fun _ -> rng.Next())

let write name (cards: string list) = File.WriteAllText(at name, String.concat "\n\n" cards + "\n")

/// Who wrote each answer that the matchers judge.
let sources = [ "finds-a"; "finds-b"; "pages-c"; "pages-d" ]

match args[0] with
| "blind" ->
    let about (id: string) = $"""## {id}{"\n"}PLACE: {text "Place" (start id)}{"\n"}PAGE: {flat (text "Narration" (start id))}"""

    write "finds.md" [ for id, _ in shuffled 1 starts do
                           match proofs.TryFind id with
                           | Some proof -> $"""{about id}{"\n"}THEN THE PARTY FINDS, at {text "Where" proof}: {flat (text "Shows" proof)}"""
                           | None -> () ]

    write "pages.md" [ for id, _ in shuffled 2 starts -> about id ]
    printfn $"{proofs.Count} proofs of {starts.Length}"
| "match" ->
    let real =
        [ for source in sources do
              for KeyValue(id, columns) in answers $"{source}.tsv" -> source, id, id, columns[0] ]

    // An answer beside another truth of the same kind of world; no two truths of a set say nearly the same (freeze.fsx).
    let decoys =
        shuffled 3 real
        |> List.filter (fun (source, _, _, answer) -> source.StartsWith "finds" && not (answer.StartsWith "unknown"))
        |> List.distinctBy (fun (_, id, _, _) -> id)
        |> List.truncate 20
        |> List.choose (fun (_, id, _, answer) ->
            shuffled (int id[id.Length - 1]) starts
            |> List.tryFind (fun (other, held) -> other <> id && text "Genre" held = text "Genre" (start id))
            |> Option.map (fun (other, _) -> "decoy", id, other, answer))

    let cards = shuffled 4 (real @ decoys) |> List.mapi (fun index held -> $"m{index + 1:D3}", held)
    File.WriteAllLines(at "key.tsv", [ for card, (source, id, truth, _) in cards -> $"{card}\t{source}\t{id}\t{truth}" ])
    write "same.md" [ for card, (_, _, truth, answer) in cards -> $"""## {card}{"\n"}TRUTH: {text "Truth" (start truth)}{"\n"}ANSWER: {answer}""" ]

    write "proofs.md" [ for id, _ in shuffled 5 starts do
                            match proofs.TryFind id with
                            | Some proof ->
                                let clues = [ for clue in (start id).GetProperty("Clues").EnumerateArray() -> $"- {clue.GetString()}" ] |> String.concat "\n"
                                $"""## {id}{"\n"}TRUTH: {text "Truth" (start id)}{"\n"}CLUES:{"\n"}{clues}{"\n"}FIND: {flat (text "Shows" proof)}"""
                            | None -> () ]

    printfn $"{cards.Length} cards, {decoys.Length} decoys"
| _ ->
    let key = [ for line in File.ReadLines(at "key.tsv") -> line.Split '\t' ]
    let matchers = [ answers "same-m.tsv"; answers "same-n.tsv" ]
    let isSame (card: string) = matchers |> List.forall (fun said -> said[card].Head = "SAME")

    let told source =
        key |> List.filter (fun parts -> parts[1] = source && isSame parts[0]) |> List.map (fun parts -> parts[2]) |> Set.ofList

    let given = Set.intersect (told "finds-a") (told "finds-b")
    let floor = Set.intersect (told "pages-c") (told "pages-d")
    let blind = [ answers "finds-a.tsv"; answers "finds-b.tsv" ]
    let judged = [ answers "proofs-m.tsv"; answers "proofs-n.tsv" ]
    let ids = proofs |> Map.toList |> List.map fst
    let any (files: Map<string, string list> list) column = ids |> List.filter (fun id -> files |> List.exists (fun said -> said[id][column] = "yes"))
    let thinks, page, truth, clue = any blind 1, any blind 2, any judged 0, any judged 1
    let wrong = List.distinct (thinks @ page @ truth)
    let kinds = proofs |> Map.toList |> List.countBy (fun (_, proof) -> text "Kind" proof)

    printfn $"""proofs {ids.Length} of {starts.Length}; tries {lines |> List.countBy (fun line -> line.GetProperty("Tries").GetArrayLength())}"""
    printfn $"P1 the proof gives the truth, all four: {given.Count} of {starts.Length}   (needs 32)"
    printfn $"   the page alone gives it, all four: {floor.Count}; given and not by the page alone: {(given - floor).Count}"
    printfn $"P2 thinks {thinks.Length}, against the page {page.Length}, against the truth {truth.Length}: {wrong.Length} proofs   (at most 1)  {wrong}"
    printfn $"P3 a clue once more: {clue.Length}   (at most 2)  {clue}"
    printfn $"P4 kinds: {kinds}   (Writing at most 20)"

    for index, name in [ 0, "m"; 1, "n" ] do
        let decoys = key |> List.filter (fun parts -> parts[1] = "decoy")
        printfn $"""decoys that {name} calls the same: {decoys |> List.filter (fun parts -> matchers[index].[parts[0]].Head = "SAME") |> List.length} of {decoys.Length}   (at most 2)"""

    let causes = starts |> List.filter (fun (_, held) -> held.GetProperty("IsCause").GetBoolean()) |> List.map fst
    printfn $"#380's causes: {causes |> List.filter given.Contains |> List.length} of {causes.Length}"

    for count, group in lines |> List.groupBy (fun line -> min 3 (line.GetProperty("Places").GetInt32() - 1)) |> List.sortBy fst do
        printfn $"""places to choose from {count}: {group |> List.filter (fun line -> given.Contains(text "Id" line)) |> List.length} of {group.Length}"""

    printfn $"""seconds: {lines |> List.averageBy (fun line -> line.GetProperty("Seconds").GetDouble()):F1} a truth"""
    printfn $"missed: {starts |> List.map fst |> List.filter (given.Contains >> not)}"
