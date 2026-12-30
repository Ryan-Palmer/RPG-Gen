// #582 (docs/design/told-facts.md): the arms' pages beside one bare log, for blind readers. No model.
//   dotnet fsi --lib:<folder of a built RPGGen.Eval> spikes/told-facts-582/blind.fsx <run folder> <parts> <reader> <arm>...
// Each entry has the log once and each different page once, under letters in an order of its own for each reader. The
// key (letter to arms) goes to <run folder>/key-<reader>.tsv and is not for readers. The log is the plain one of the
// base build's `Slice.facts`: what an arm was told is never shown.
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

let run, parts, reader = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let arms = fsi.CommandLineArgs |> Array.skip 4 |> List.ofArray

type Told =
    { Id: string
      Kind: string
      Scene: string
      Input: string
      IsHeads: bool
      Request: string
      Page: Page }

let told =
    arms
    |> List.map (fun arm ->
        match Jsonl.read<Told> (Path.Combine(run, arm + ".jsonl")) with
        | Ok pages -> arm, pages |> List.map (fun page -> page.Id, page) |> Map.ofList
        | Error error -> failwith error)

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

/// An entry's text and its key lines. Every arm has the same events before its page, so the first arm's log is all of theirs.
let entry (id: string) =
    let pages = told |> List.map (fun (arm, pages) -> arm, pages[id])
    let first = (snd pages.Head).Page
    let before = Evolve.ofPages [ (MechanicsScenes.scene (snd pages.Head).Scene).Page ]
    let after = Evolve.fold before first.Events

    let letters =
        pages
        |> List.groupBy (fun (_, told) -> told.Page.Narration)
        |> List.sortBy (fun (text, _) -> order $"{reader}|{id}|{text}")
        |> List.indexed
        |> List.map (fun (index, (text, same)) -> string (char (int 'A' + index)), text, same |> List.map fst)

    let here =
        World.present before
        |> List.filter (fun person -> not (List.contains person.Id before.Party))

    let text =
        [ $"##### {id}"
          list "BEFORE" ((before.Party |> List.map (fun who -> before.Characters[who])) @ here |> List.map (hasOf before))
          $"PLAYER: {one first.Input}"
          list "DICE" (first.Rolls |> List.map (Slice.rollLine after))
          list "LOG" (Slice.facts before after first.Events @ (first.Events |> List.choose (untold before)) |> List.distinct)
          list "ORDERS REFUSED" (first.Rejected |> List.map (fun refused -> $"%A{refused.Op}"))
          yield! letters |> List.map (fun (letter, text, _) -> $"PAGE {letter}: {one text}")
          "" ]

    String.Join("\n", text), letters |> List.map (fun (letter, _, arms) -> $"""{id}{'\t'}{letter}{'\t'}{String.Join(",", arms)}""")

/// Only the turns that every arm finished, with the same log.
let ids =
    told
    |> List.map (snd >> Map.keys >> Set.ofSeq)
    |> Set.intersectMany
    |> Set.filter (fun id -> told |> List.distinctBy (fun (_, pages) -> pages[id].Page.Events) |> List.length = 1)

let all = told |> List.collect (snd >> Map.keys >> List.ofSeq) |> Set.ofList
printfn "%d entries; left out: %s" ids.Count (String.Join(" ", Set.difference all ids))
let entries = ids |> List.ofSeq |> List.sortBy (fun id -> order $"{reader}|{id}") |> List.map entry

for index, chunk in entries |> List.splitInto parts |> List.indexed do
    File.WriteAllText(Path.Combine(run, $"read-{reader}-{index + 1}.txt"), String.Join("\n", List.map fst chunk))

File.WriteAllLines(Path.Combine(run, $"key-{reader}.tsv"), entries |> List.collect snd)
