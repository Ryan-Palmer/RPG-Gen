// #582: every saved page of the mechanics sheet beside its log, for readers. No model.
//   dotnet fsi spikes/page-log-582/sheets.fsx <out folder> <run folder>...
// Each page: who has what before it, the player's words, the dice, what the storyteller was told (`Slice.facts`), what the
// log also holds, what was refused, the beat, the page. Build first; reads the build of `.run/eval-final`.
#r "../../.run/eval-final/RPGGen.Core.dll"
#r "../../.run/eval-final/RPGGen.Engine.dll"
#r "../../.run/eval-final/RPGGen.Eval.dll"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]
let runs = fsi.CommandLineArgs |> Array.skip 2 |> List.ofArray

let outcomes =
    runs
    |> List.collect (fun run ->
        match Jsonl.read<MechanicsSheet.Outcome> (Path.Combine(run, "outcomes.jsonl")) with
        | Ok outcomes -> outcomes
        | Error error -> failwith error)

let one (text: string) = text.Replace("\r", "").Replace("\n", " ")

let hasOf (world: World) (person: Character) =
    let things =
        world.Items.Values
        |> Seq.filter (fun item -> item.Holder = HeldBy person.Id && not (item.Tags.Contains "destroyed"))
        |> Seq.map (fun item -> if item.Quantity > 1 then $"{item.Name} x{item.Quantity}" else item.Name)
        |> String.concat ", "

    let state = if person.Life = Alive then "" else $", {person.Life}"
    $"{person.Name}: {person.Hp.Current}/{person.Hp.Max} hp, {person.Purse} gold{state}; {things}"

/// What the facts leave out, in short.
let untold (before: World) (change: Event) =
    match change with
    | XpGained(who, amount) -> Some $"{before.Characters[who].Name} +{amount} XP"
    | ResourceSet(who, pool, current) ->
        let was = before.Characters[who].Resources.TryFind pool |> Option.map _.Current
        Some $"{before.Characters[who].Name} {pool}: {was |> Option.defaultValue 0} -> {current}"
    | PromiseMade promise -> Some $"promise made: {promise.From} owes {promise.Amount} {promise.Item} for {promise.For}"
    | PromisePaid(promise, gold) -> Some $"promise {promise}: {gold} paid"
    | PromiseKept promise -> Some $"promise {promise} kept"
    | TagSet(target, tag) -> Some $"tag {tag}"
    | TagRemoved(_, tag) -> Some $"no longer {tag}"
    | TimeAdvanced minutes -> Some $"{minutes} minutes"
    | LongRestEnded _ -> Some "long rest"
    | HitDiceSet(who, _) -> Some "a hit die spent (short rest)"
    | Healed(who, amount, hp) -> Some $"{before.Characters[who].Name} +{amount} hp, now {hp.Current}"
    | Damaged(who, amount, _, _, hp) when before.Characters.ContainsKey who ->
        Some $"{before.Characters[who].Name} -{amount} hp, now {hp.Current}"
    | _ -> None

let pageOf (id: string) (before: World) (page: Page) =
    let after = Evolve.fold before page.Events
    let list (title: string) (lines: string list) =
        if lines.IsEmpty then $"{title}: none" else title + ":\n" + String.Join("\n", lines |> List.map (fun line -> "  - " + one line))

    let here =
        World.present before
        |> List.filter (fun person -> not (List.contains person.Id before.Party))
        |> List.map (hasOf before)

    String.Join(
        "\n",
        [ $"##### {id}"
          list "BEFORE" ((before.Party |> List.map (fun who -> hasOf before before.Characters[who])) @ here)
          $"PLAYER: {one page.Input}"
          list "DICE" (page.Rolls |> List.map (Slice.rollLine after))
          list "LOG, TOLD TO THE WRITER" (Slice.facts before after page.Events)
          list "LOG, NOT TOLD" (page.Events |> List.choose (untold before) |> List.distinct)
          list "ORDERS REFUSED" (page.Rejected |> List.map (fun no -> $"%A{no.Op}: " + String.Join("; ", no.Errors)))
          $"BEAT: {one page.Beat}"
          $"PAGE: {one page.Narration}"
          "" ]
    )

let sheets =
    [ for outcome in outcomes do
          let opening = (MechanicsScenes.scene outcome.Scene).Page

          for index, page in List.indexed outcome.Pages do
              if page.Narration <> "" then
                  let before = Evolve.ofPages (opening :: List.take index outcome.Pages)
                  let suffix = if outcome.Pages.Length > 1 then $" page {index + 1}" else ""
                  outcome.Repeat, pageOf $"{outcome.Id} r{outcome.Repeat}{suffix}" before page ]

Directory.CreateDirectory out |> ignore

for repeat, pages in sheets |> List.groupBy fst do
    File.WriteAllText(Path.Combine(out, $"pages-{repeat}.txt"), String.Join("\n", List.map snd pages))
    printfn "%d: %d pages" repeat pages.Length
