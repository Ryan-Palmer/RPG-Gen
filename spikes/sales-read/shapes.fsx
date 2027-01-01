// docs/design/sale-direction.md section 20: how often the saved pages have a shape of coin that the sale rules do not settle. No model.
//   dotnet build src/RPGGen.Eval, then dotnet fsi spikes/sales-read/shapes.fsx <file for the rows>   (the rows hold saved text: keep the file in .run)
#load "../gold-books/pages.fsx"

open System
open System.IO
open RPGGen.Core
open Pages

let out = fsi.CommandLineArgs |> Array.last

let isBlind (turn: Turn) = [ "blind"; "paid-again" ] |> List.exists turn.Run.Contains
let isIn (world: World) who = List.contains who world.Party

/// The shapes of an answer that nobody asks about, each with its name.
let shapes (turn: Turn) (ops: Op list) =
    let world, input = turn.Before, turn.Page.Input
    let holder place = Denials.holderOf world Set.empty place

    let coin =
        ops
        |> List.choose (function
            | ChangeGold(who, gold) -> Some(who, gold)
            | _ -> None)

    /// A thing that the words name, from one to another.
    let moved =
        ops
        |> List.distinct
        |> List.choose (function
            | TransferItem(id, Destination target) ->
                match world.Items.TryFind id, holder (Id.item id), holder target with
                | Some item, Some giver, Some taker when giver <> taker && Cues.namesThing input item ->
                    Some(item, giver, taker)
                | _ -> None
            | _ -> None)

    let isFriend who = isIn world who && world.Characters[who].Joined.IsSome
    let isHero who = isIn world who && not (isFriend who)
    let gains who = coin |> List.exists (fun (one, gold) -> one = who && gold > 0)
    let pays who = coin |> List.exists (fun (one, gold) -> one = who && gold < 0)

    let actors = turn.Page.Actions |> List.map _.Actor |> List.distinct |> List.filter (isIn world)
    let given = moved |> List.filter (fun (_, giver, _) -> isIn world giver)

    let comes =
        ops
        |> List.exists (function
            | CreateItem { Destination = Destination target } -> holder target |> Option.exists (isIn world)
            | TransferItem(id, Destination target) ->
                holder target |> Option.exists (isIn world)
                && holder (Id.item id) |> Option.forall (isIn world >> not)
            | _ -> false)

    [ for buyer, things in given |> List.groupBy (fun (_, _, taker) -> taker) do
          let sellers = things |> List.map (fun (_, giver, _) -> giver) |> List.distinct

          if things.Length > 1 && gains buyer && sellers |> List.exists pays then
              "several things, their giver pays"

          if isHero buyer && gains buyer && sellers |> List.exists pays then
              "hero to hero, the giver pays"

          if
              isIn world buyer
              && (gains buyer <> pays buyer)
              && not (gains buyer && sellers |> List.exists pays)
              && not (pays buyer && sellers |> List.exists gains)
          then
              "within the party, one side: the taker's"

          if
              isIn world buyer
              && not (gains buyer || pays buyer)
              && sellers |> List.exists (fun who -> gains who || pays who)
          then
              "within the party, one side: the giver's"

          if
              not (isIn world buyer)
              && coin
                 |> List.exists (fun (who, gold) -> gold < 0 && isIn world who && not (List.contains who sellers))
          then
              "a thing to a stranger, and another member pays"
      match coin with
      | [ who, gold ] when gold > 0 && not (isIn world who) && comes -> "a thing comes, its giver gains, nobody pays"
      | [ who, gold ] when gold > 0 && isIn world who && actors.Length = 1 && actors.Head <> who ->
          "one member acts, another alone gains"
      | _ -> ()
      let isNamedHere (item: Item) =
          (match item.Holder with
           | HeldBy who -> isIn world who
           | _ -> false)
          && Cues.namesThing input item

      if
          coin |> List.exists (fun (who, gold) -> isIn world who && gold <> 0)
          && coin |> List.exists (fun (who, _) -> not (isIn world who))
          && world.Items.Values |> Seq.exists isNamedHere
          && not (
              ops
              |> List.exists (fun op ->
                  op.IsTransferItem
                  || op.IsCreateItem
                  || op.IsPayPromise
                  || op.IsKeepPromise
                  || op.IsTendWound
                  || op.IsCompleteQuest)
          )
      then
          "coin both ways, a member's thing named, nothing moves"

      if ops |> List.exists (OneOfMany.asked world >> Option.isSome) && (Sales.unpaid world input ops).IsSome then
          "a pile sold for a price that code counts"

      if
          (Sales.asked world input ops).IsNone
          && (Sales.askedWider world input ops).IsSome
      then
          "ASKED NOW: the wider sale question"
      if
          (CoinKept.oneSided world turn.Earlier turn.Page.Actions turn.Page.Input ops).IsSome
          && comes
      then
          "ASKED NOW: a thing comes and only its giver gains"
      if
          turn.Page.Events |> List.exists _.IsCompanionJoined
          && coin |> List.exists (fun (_, gold) -> gold < 0)
      then
          "coin on a page where somebody joins" ]

let rows =
    [ for turn in all |> List.filter (fun turn -> turn.Page.Round.IsNone && not (isBlind turn)) do
          for ops in turn.Page.Requested :: Option.toList turn.Page.FirstOps |> List.distinct do
              for shape in shapes turn ops do
                  shape, turn, ops ]

File.WriteAllLines(
    out,
    [ for shape, turn, ops in rows |> List.sortBy (fun (shape, _, _) -> shape) do
          let one (text: string) = text.ReplaceLineEndings " "
          let moves = ops |> List.filter Sales.exchanges

          one
              $"{shape} | {turn.IsPlay} {turn.Run} {turn.Story} p{turn.Page.Number} | %A{moves} | {turn.Page.Input} | {turn.Page.Beat}" ]
)

printfn "%d pages, %d of them play" all.Length (all |> List.filter _.IsPlay |> List.length)

for shape, found in rows |> List.groupBy (fun (shape, _, _) -> shape) do
    let pages = found |> List.distinctBy (fun (_, turn, _) -> turn.Page.Input, turn.Page.Narration)

    printfn
        "%s: %d (play %d)"
        shape
        pages.Length
        (pages |> List.filter (fun (_, turn, _) -> turn.IsPlay) |> List.length)
