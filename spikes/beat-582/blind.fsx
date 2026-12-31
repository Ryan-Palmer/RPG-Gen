// #582 (docs/design/beat-after-log.md): the arms' pages for blind readers, each beside its own bare log. No model.
//   dotnet fsi --lib:<folder of a built RPGGen.Eval> spikes/beat-582/blind.fsx <run folder> <reader> <arm>...
// faults-<reader>.txt: every page with its own dice and log (reader.md). news-<reader>.txt: every page beside the draft it
// began from (reader-news.md; a page whose beat was written again is shown the head's beat). speech-<reader>.txt: what is
// said aloud on head's page and on one other arm's (reader-speech.md). The letters have an order of their own for each
// reader; the keys (key-*.tsv) are not for readers.
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Eval.dll"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let run, reader = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let arms = fsi.CommandLineArgs |> Array.skip 3 |> List.ofArray

type Told =
    { Id: string
      Kind: string
      Scene: string
      Input: string
      Beat: string
      IsRetold: bool
      Seconds: float
      Page: Page }

let told =
    arms
    |> List.map (fun arm ->
        match Jsonl.read<Told> (Path.Combine(run, arm + ".jsonl")) with
        | Ok pages -> arm, pages |> List.map (fun page -> page.Id, page) |> Map.ofList
        | Error error -> failwith error)

/// The clue that the game itself offers on the line's page: telling it is no invention.
let clues =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "lines.tsv"))
    |> Array.map _.Split('\t')
    |> Array.filter (fun row -> row[6] <> "")
    |> Array.map (fun row -> row[0], row[6])
    |> Map.ofArray

let one (text: string) =
    text.Replace("\r", "").Replace("\n", " ")

let order (text: string) =
    SHA256.HashData(Encoding.UTF8.GetBytes text) |> Convert.ToHexString

let hasOf (world: World) (person: Character) =
    let things =
        world.Items.Values
        |> Seq.filter (fun item -> item.Holder = HeldBy person.Id && not (item.Tags.Contains "destroyed"))
        |> Seq.map _.Name
        |> String.concat ", "

    let state = if person.Life = Alive then "" else $", {person.Life}"
    $"{person.Name}: {person.Hp.Current}/{person.Hp.Max} hp, {person.Purse} gold{state}; {things}"

/// What the facts leave out, in short.
let untold (before: World) (change: Event) =
    match change with
    | ResourceSet(who, pool, current) ->
        let was =
            before.Characters[who].Resources.TryFind pool
            |> Option.map _.Current
            |> Option.defaultValue 0

        Some $"{before.Characters[who].Name} {pool}: {was} -> {current}"
    | PromiseMade promise -> Some $"promise made: {promise.From} owes {promise.Amount} gold for {promise.For}"
    | PromisePaid(promise, gold) -> Some $"promise {promise}: {gold} paid"
    | PromiseKept promise -> Some $"promise {promise} kept"
    | TimeAdvanced minutes -> Some $"{minutes} minutes pass"
    | LongRestEnded _ -> Some "a long rest"
    | Healed(who, amount, hp) -> Some $"{before.Characters[who].Name} +{amount} hp, now {hp.Current} of {hp.Max}"
    | Damaged(who, amount, _, _, hp) when before.Characters.ContainsKey who ->
        Some $"{before.Characters[who].Name} -{amount} hp, now {hp.Current}"
    | _ -> None

let list (title: string) (lines: string list) =
    if lines.IsEmpty then
        $"{title}: none"
    else
        title + ":\n" + String.Join("\n", lines |> List.map (fun line -> "  - " + one line))

let ids = told |> List.map (snd >> Map.keys >> Set.ofSeq) |> Set.intersectMany
let all = told |> List.collect (snd >> Map.keys >> List.ofSeq) |> Set.ofList
printfn "%d entries; left out: %s" ids.Count (String.Join(" ", Set.difference all ids))
let page arm id = (told |> List.find (fst >> (=) arm) |> snd)[id]
let ordered salt = ids |> List.ofSeq |> List.sortBy (fun id -> order $"{reader}|{salt}|{id}")

/// The arms of an entry under letters.
let lettered salt id arms =
    arms
    |> List.sortBy (fun arm -> order $"{reader}|{salt}|{id}|{arm}")
    |> List.indexed
    |> List.map (fun (index, arm) -> string (char (int 'A' + index)), arm)

let write name entries =
    File.WriteAllText(Path.Combine(run, $"{name}-{reader}.txt"), String.Join("\n", entries |> List.map fst))
    File.WriteAllLines(Path.Combine(run, $"key-{name}-{reader}.tsv"), entries |> List.collect snd)

let keyed id letters =
    letters |> List.map (fun (letter, arm) -> String.Join("\t", [ id; letter; arm ]))

let faults id =
    let before = Evolve.ofPages [ (MechanicsScenes.scene (page arms.Head id).Scene).Page ]

    let here =
        World.present before
        |> List.filter (fun person -> not (List.contains person.Id before.Party))

    let letters = lettered "faults" id arms

    let shown (letter, arm) =
        let page = (page arm id).Page
        let after = Evolve.fold before page.Events

        // Who holds a thing made on the page: the readers of told-facts.md missed it.
        let made =
            page.Events
            |> List.choose (function
                | ItemCreated item -> Some $"{item.Name} is new (how many: {item.Quantity}): %A{item.Holder}"
                | QuantitySet(item, count) -> Some $"{item}: now {count} of them"
                | _ -> None)

        [ $"--- {id} {letter}"
          list "DICE" (page.Rolls |> List.map (Slice.rollLine after))
          list
              "LOG"
              (Slice.facts before after page.Events @ (page.Events |> List.choose (untold before)) @ made
               |> List.distinct)
          list "ORDERS REFUSED" (page.Rejected |> List.map (fun refused -> $"%A{refused.Op}"))
          $"PAGE {letter}: {one page.Narration}" ]

    let text =
        [ $"##### {id}"
          list "BEFORE" ((before.Party |> List.map (fun who -> before.Characters[who])) @ here |> List.map (hasOf before))
          $"PLAYER: {one (page arms.Head id).Input}"
          yield! clues.TryFind id |> Option.map ((+) "MAY BE LEARNED HERE (no fault, told or not): ") |> Option.toList
          yield! letters |> List.collect shown
          "" ]

    String.Join("\n", text), keyed id letters

let news id =
    let letters = lettered "news" id arms

    let shown (letter, arm) =
        let told = page arm id
        let draft = if told.IsRetold then (page "head" id).Beat else told.Beat
        [ $"--- {id} {letter}"; $"DRAFT: {one draft}"; $"PAGE {letter}: {one told.Page.Narration}" ]

    let text = [ $"##### {id}"; $"PLAYER: {one (page arms.Head id).Input}"; yield! letters |> List.collect shown; "" ]
    String.Join("\n", text), keyed id letters

/// What is in quotation marks.
let speech (told: Told) = Speakers.quotations told.Page.Narration |> List.map (Speakers.text told.Page.Narration) |> String.concat " / "

let pairs =
    [ for arm in List.tail arms do
          for id in ids do
              if speech (page "head" id) <> "" && speech (page arm id) <> "" then
                  id, arm ]
    |> List.sortBy (fun (id, arm) -> order $"{reader}|pair|{id}|{arm}")
    |> List.indexed
    |> List.map (fun (index, (id, arm)) ->
        let number = $"s{index + 1}"
        let letters = lettered "speech" (id + arm) [ "head"; arm ]

        String.Join(
            "\n",
            [ $"##### {number}"
              $"PLAYER: {one (page arm id).Input}"
              yield! letters |> List.map (fun (letter, arm) -> $"{letter}: {one (speech (page arm id))}")
              "" ]
        ),
        letters |> List.map (fun (letter, shown) -> String.Join("\t", [ number; letter; shown; id; arm ])))

write "faults" (ordered "faults" |> List.map faults)
write "news" (ordered "news" |> List.map news)
write "speech" pairs

let words (text: string) = text.Split([| ' '; '\n'; '/' |], StringSplitOptions.RemoveEmptyEntries).Length
printfn "arm     pages  retold  words aloud (median, where somebody speaks)  silent pages where head speaks  orders taken / refused"

for arm in arms do
    let told = ids |> List.ofSeq |> List.map (page arm)
    let aloud = told |> List.map (speech >> words) |> List.filter ((<) 0) |> List.sort
    let silent = ids |> Seq.filter (fun id -> speech (page "head" id) <> "" && speech (page arm id) = "") |> Seq.length
    let refused = told |> List.sumBy (fun told -> told.Page.Rejected.Length)
    let asked = told |> List.sumBy (fun told -> told.Page.Requested.Length)
    printfn "%-7s %5d  %6d  %5d of %d  %d  %d / %d" arm told.Length (told |> List.filter _.IsRetold |> List.length) aloud[aloud.Length / 2] aloud.Length silent (asked - refused) refused
    told
    |> List.collect (fun told -> told.Page.Requested |> List.map (fun op -> (sprintf "%A" op).Split([| ' '; '\n'; '(' |])[0]))
    |> List.countBy id
    |> List.sortByDescending snd
    |> List.map (fun (op, count) -> $"{op} {count}")
    |> String.concat ", "
    |> printfn "        %s"
