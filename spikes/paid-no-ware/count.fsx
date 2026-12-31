// Coin paid and no ware, and a sale written as a promise (docs/design/paid-no-ware.md): the kept answers of saved pages. No model.
// Usage: dotnet fsi spikes/paid-no-ware/count.fsx <runs folder> <out.txt>   (the output holds players' words: an ignored folder)
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

type Case =
    { From: string
      Page: Page
      Before: World }

let sheet =
    Directory.GetDirectories(runs, "202612*")
    |> Seq.sort
    |> Seq.filter (fun folder -> File.Exists(Path.Combine(folder, "outcomes.jsonl")))
    |> Seq.collect (fun folder ->
        match (try Jsonl.read<MechanicsSheet.Outcome>(Path.Combine(folder, "outcomes.jsonl")) with error -> Error error.Message) with
        | Ok found -> found |> Seq.toList |> List.map (fun outcome -> Path.GetFileName folder, outcome)
        | Error _ -> [])
    |> Seq.collect (fun (run, outcome) ->
        match (try Some (MechanicsScenes.scene outcome.Scene).Page with _ -> None) with
        | None -> []
        | Some start ->
            let played = outcome.Pages |> List.filter (fun page -> page.Number > 0)

            played
            |> List.mapi (fun index page ->
                { From = $"SHEET {run} {outcome.Id} r{outcome.Repeat}"
                  Page = page
                  Before = Evolve.ofPages (start :: List.take index played) }))
    |> Seq.toList

let stories =
    Saved.stories runs
    |> Seq.collect Saved.turns
    |> Seq.map (fun turn ->
        { From = $"{turn.Run} {turn.Story} p{turn.Page.Number}"
          Page = turn.Page
          Before = turn.Before })
    |> Seq.toList

let stood (page: Page) =
    let refused = page.Rejected |> List.map _.Op
    page.Requested |> List.filter (fun op -> not (List.contains op refused))

let isHero (world: World) who = List.contains who world.Party
let holder (world: World) target = Denials.holderOf world Set.empty target

let paid (world: World) ops =
    ops |> List.choose (function ChangeGold(who, gold) when gold < 0 && isHero world who -> Some(who, -gold) | _ -> None)

let comes (world: World) op =
    match op with
    | CreateItem { Destination = Destination target }
    | TransferItem(_, Destination target) -> holder world target |> Option.exists (isHero world)
    | _ -> false

/// A thing of somebody's is put down here while a hero pays.
let putDown (case: Case) =
    let world, ops = case.Before, stood case.Page
    not (paid world ops).IsEmpty
    && ops
       |> List.exists (function
           | TransferItem(id, Destination target) ->
               holder world target = None
               && (match world.Items.TryFind id with
                   | Some { Holder = HeldBy who } -> not (isHero world who)
                   | _ -> false)
           | _ -> false)

/// A hero pays, the words name a ware that somebody here has, and nothing comes to a hero.
let noWare (case: Case) =
    let world, ops = case.Before, stood case.Page
    world.Combat.IsNone
    && not (paid world ops).IsEmpty
    && not (ops |> List.exists (comes world))
    && Asked.company world
       |> List.exists (fun one ->
           World.itemsHeldBy one.Id world
           @ (world.Shops.TryFind one.Id |> Option.map (Trade.shelf world one.Id >> List.map _.Item) |> Option.defaultValue [])
           |> List.exists (Cues.namesThing case.Page.Input))

/// A hero's own thing goes to somebody who promises something in the same answer.
let promised (case: Case) =
    let world, ops = case.Before, stood case.Page

    ops
    |> List.choose (Sales.handedOver world case.Page.Input)
    |> List.exists (fun sale ->
        ops |> List.exists (function PromiseReward(who, _, _, _) -> who = sale.Buyer.Id | _ -> false))

let show (case: Case) =
    let ops =
        stood case.Page
        |> List.filter (fun op -> Sales.exchanges op || op.IsCompleteQuest || op.IsTendWound || op.IsKeepPromise)
        |> List.map (fun op -> System.Text.RegularExpressions.Regex.Replace($"%A{op}", @"\s+", " "))
        |> List.map (fun text -> "      " + text.Substring(0, min 190 text.Length))

    String.concat "\n" ([ $"## {case.From}"; $"   > {case.Page.Input}"; $"   beat: {case.Page.Beat}" ] @ ops)

let all = sheet @ stories |> List.distinctBy (fun case -> case.Page.Input, case.Page.Beat, case.Page.Number)
let safely test case = try test case with _ -> false

/// What the two rules touch: an answer changed by code, and a sale question that a promise had kept away.
let takenUp (case: Case) =
    let ops = stood case.Page
    ShopSlip.takenUp case.Before case.Page.Input ops <> ops

let promiseAsked (case: Case) =
    let ops = stood case.Page
    ops |> List.exists _.IsPromiseReward && (Sales.unpaid case.Before case.Page.Input ops).IsSome

let parts =
    [ "TAKEN UP", takenUp; "PROMISE ASKED", promiseAsked; "PUT DOWN", putDown; "NO WARE", noWare; "PROMISED", promised ]
    |> List.map (fun (name, test) -> name, all |> List.filter (safely test))

File.WriteAllLines(out, parts |> List.collect (fun (name, cases) -> $"\n######## {name} {cases.Length}" :: List.map show cases))
printfn "%d pages (%d of sheets)" all.Length sheet.Length
for name, cases in parts do printfn "%s %d" name cases.Length
