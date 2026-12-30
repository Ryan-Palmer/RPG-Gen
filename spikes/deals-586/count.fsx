// #586: what the deal rules would change on saved pages: the answer kept, and the first one where a repair ran. No model.
// Usage: dotnet fsi spikes/deals-586/count.fsx <runs folder> <out.txt>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

type Case =
    { From: string
      Line: string
      Page: Page
      Before: World
      Told: string list
      Earlier: Page list }

let sheet =
    Directory.GetDirectories(runs, "20261229-2*-sheet-*")
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match Jsonl.read<MechanicsSheet.Outcome>(Path.Combine(folder, "outcomes.jsonl")) with
        | Ok found -> found |> Seq.toList
        | Error _ -> [])
    |> Seq.collect (fun outcome ->
        let start = (MechanicsScenes.scene outcome.Scene).Page

        outcome.Pages
        |> List.filter (fun page -> page.Number > 0)
        |> List.mapi (fun index page ->
            let earlier = start :: List.take index (outcome.Pages |> List.filter (fun page -> page.Number > 0))

            { From = $"SHEET {outcome.Id} r{outcome.Repeat}"
              Line = outcome.Id
              Page = page
              Before = Evolve.ofPages earlier
              Told = Rulings.lastTold earlier
              Earlier = earlier }))
    |> Seq.toList

let stories =
    Saved.stories runs
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Run >= "20261212")
    |> Seq.map (fun turn ->
        { From = $"{turn.Run} {turn.Story} p{turn.Page.Number}"
          Line = turn.Page.Input
          Page = turn.Page
          Before = turn.Before
          Told = Rulings.lastTold turn.Earlier
          Earlier = turn.Earlier })
    |> Seq.toList

let won (case: Case) =
    case.Page.Rolls
    |> List.exists (function
        | Checked(actor, SkillCheck skill, _, _, true) ->
            List.contains actor case.Before.Party
            && List.contains skill [ Persuasion; Deception; Intimidation; Performance ]
        | Contested(actor, _, _, _, true) -> List.contains actor case.Before.Party
        | _ -> false)

let show (case: Case) (ops: Op list) (extra: string) =
    let ops' = ops |> List.map (sprintf "      %A" >> fun text -> text.Replace("\r", "").Replace("\n", " "))
    let squash (text: string) = System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ")

    String.concat
        "\n"
        ([ $"## {case.From}"; $"   > {case.Page.Input}"; $"   beat: {case.Page.Beat}"; $"   {extra}" ]
         @ (ops' |> List.map squash))

let trading (op: Op) =
    match op with
    | ChangeGold _
    | CreateItem _
    | TransferItem _ -> true
    | _ -> false

/// The slips at a shop: every stray is taken as dropped, as if the question said KEEP.
let slipOf (case: Case) (ops: Op list) =
    let world, input = case.Before, case.Page.Input
    let strays = ops |> List.filter (ShopSlip.stray world input ops >> Option.isSome)
    let kept, _ = ShopSlip.without world input strays ops
    let idle = ShopSlip.idle world input kept
    let kept = kept |> List.filter (fun op -> not (List.contains op idle))
    let own = ShopSlip.dropShown world input kept |> ShopSlip.theirOwn world case.Page.Beat
    let owed = ShopSlip.owed world case.Earlier input (strays @ idle) own
    let after = own @ (owed |> List.map (fun (one: ShopSlip.Owed) -> one.Op))
    let sold = ops |> List.filter (PayerGear.sold world case.Earlier input ops >> Option.isSome)

    [ if not strays.IsEmpty then
          "stray asked"
      if not sold.IsEmpty then
          "sold asked"
      if not owed.IsEmpty then
          "owed asked"
      if own.Length < kept.Length then
          "shown dropped"
      if own <> ShopSlip.dropShown world input kept then
          "their own"
      if
          after |> List.exists (CoinKept.asked world after >> Option.isSome)
          && (ShopSlip.taker world input case.Page.Beat).IsSome
      then
          "coin taken asked" ],
    after

let judgeOps (case: Case) (ops: Op list) =
    let mine = ops |> List.filter trading

    match
        TypedDeal.settle
            case.Before
            case.Told
            (won case)
            (TypedDeal.tradeToAsk case.Before case.Page.Input ops |> Option.map _.Item.Id)
            case.Page.Input
            ops
    with
    | Some deal when not deal.Changed.IsEmpty ->
        Some(
            (if deal.IsRefused then "refused"
             elif deal.Told = "" then "same sum"
             else "new sum"),
            show case mine $"=> {deal.Told} | {deal.Ops |> List.filter trading}"
        )
    | Some _ -> Some("as written", show case mine "")
    | None ->
        match Sales.unpaid case.Before case.Page.Input ops with
        | Some(sale, price, _) -> Some("unpaid asked", show case mine $"=> {sale.Item.Name} for {price}")
        | None ->
            ops
            |> List.tryPick (CoinKept.asked case.Before ops)
            |> Option.map (fun (_, gold) -> "coin asked", show case mine $"=> {gold} gold")

let report name (cases: Case list) =
    let found =
        [ for case in cases do
              for ops in case.Page.Requested :: Option.toList case.Page.FirstOps do
                  let slips, after = slipOf case ops

                  for slip in slips do
                      slip, case, show case (ops |> List.filter trading) $"=> {after |> List.filter trading}"

                  match judgeOps case ops with
                  | Some(kind, text) -> kind, case, text
                  | None -> () ]

    printfn
        "%s: %d pages, %d with a first answer before a repair"
        name
        cases.Length
        (cases |> List.filter _.Page.FirstOps.IsSome |> List.length)

    for kind, group in List.groupBy (fun (kind, _, _) -> kind) found do
        let lines = group |> List.distinctBy (fun (_, case, _) -> case.Line)
        printfn "  %-14s %4d pages, %4d lines" kind group.Length lines.Length

    found

let found = report "sheet" sheet @ report "stories" stories

File.WriteAllText(
    out,
    found
    |> List.groupBy (fun (kind, _, _) -> kind)
    |> List.map (fun (kind, group) ->
        $"# {kind}\n" + (group |> List.map (fun (_, _, text) -> text) |> String.concat "\n"))
    |> String.concat "\n\n"
)
