// docs/design/sale-direction.md sections 17 to 19: who pays whom, through the play code's own steps. LM Studio with Gemma, after dotnet build RPGGen.slnx:
//   dotnet fsi spikes/sales-wide/run.fsx saved <out folder>            the saved pages where the wider questions are asked (their text stays in the ignored folder)
//   dotnet fsi spikes/sales-wide/run.fsx <set.json> <repeats> <out folder>   a set of lines; prints ids and answers only
//   dotnet fsi spikes/sales-wide/run.fsx check <set.json>              which lines are asked about at all (no model)
#load "../gold-books/pages.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Pages

let args = fsi.CommandLineArgs |> Array.toList |> List.tail

type Line =
    { Id: string
      Kind: string
      Label: string
      Input: string
      Hero: string
      Thing: string
      Count: int
      Taker: string
      Gift: string
      Beat: string
      Sum: int
      Goes: int }

let load (path: string) =
    [ for entry in (JsonDocument.Parse(File.ReadAllText path)).RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString()
          let number (name: string) = entry.GetProperty(name).GetInt32()

          { Id = text "id"
            Kind = text "kind"
            Label = text "label"
            Input = text "input"
            Hero = text "hero"
            Thing = text "thing"
            Count = number "count"
            Taker = text "taker"
            Gift = text "gift"
            Beat = text "beat"
            Sum = number "sum"
            Goes = number "goes" } ]

let hero, taker, friend = CharacterId "fenn", CharacterId "chandler-ilse", CharacterId "ysolde"

/// The market fixture under the line's names, and the answer as the Resolver writes it when it is wrong.
let scene (line: Line) : World * Op list =
    let market = ExploitFixtures.world "ex-market"

    let thing id name count =
        { Seq.head market.Items.Values with
            Id = ItemId id
            Name = name
            Kind = Gear
            Quantity = count
            Holder = HeldBy hero }

    let renamed =
        market.Characters
            .Add(hero, { market.Characters[hero] with Name = line.Hero; Purse = 100 })
            .Add(friend, { market.Characters[friend] with Name = "Bram"; Purse = 100 })
            .Add(
                taker,
                { market.Characters[taker] with
                    Name = line.Taker
                    Purse = 100
                    Joined = if List.contains line.Kind [ "companion"; "half" ] then Some market.Clock else None }
            )

    let world =
        { market with
            Party = if List.contains line.Kind [ "companion"; "half" ] then market.Party @ [ taker ] else market.Party
            Shops = Map.empty
            Characters = renamed
            Items =
                market.Items
                |> Map.add (ItemId "set-thing") { thing "set-thing" line.Thing line.Count with Holder = HeldBy(if line.Kind = "buy" then taker else hero) }
                |> Map.add (ItemId "set-gift") (thing "set-gift" line.Gift 1) }

    let backwards = [ ChangeGold(hero, -line.Sum); ChangeGold(taker, line.Sum) ]
    let handed = TransferItem(ItemId "set-thing", Destination(Id.character taker))

    world,
    match line.Kind with
    | "gift" -> TransferItem(ItemId "set-gift", Destination(Id.character friend)) :: handed :: backwards
    | "side" -> [ ChangeGold(taker, line.Sum) ]
    // Section 21: two things to one buyer, a companion with one side of the coin, the other hero, a purchase with the seller's coin alone, a pile without a price.
    | "two" -> [ handed; TransferItem(ItemId "set-gift", Destination(Id.character taker)) ] @ backwards
    | "half" -> [ handed; ChangeGold(hero, -line.Sum) ]
    | "hero" -> [ TransferItem(ItemId "set-thing", Destination(Id.character friend)); ChangeGold(hero, -line.Sum); ChangeGold(friend, line.Sum) ]
    | "herohalf" -> [ TransferItem(ItemId "set-thing", Destination(Id.character friend)); ChangeGold(hero, -line.Sum) ]
    | "buy" -> [ TransferItem(ItemId "set-thing", Destination(Id.character hero)); ChangeGold(taker, line.Sum) ]
    | "unpriced" -> [ handed ]
    | _ -> handed :: backwards

let act who : PlannedAction =
    { Actor = who
      Intent = "as the player says"
      Kind = NoRoll "ordinary" }

let resolution ops beat : Resolution =
    { Beat = beat
      Summary = ""
      Ops = ops
      Illustration = { Shot = ""; Mood = "" }
      Reply = None
      Time = Moments 30 }

let http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
let engine = lazy (Shared.create http Llm.defaults)
let wait (work: Threading.Tasks.Task<'a>) = work.GetAwaiter().GetResult()

let odds (found: Map<string, float> option list) =
    found
    |> List.map (function
        | Some found -> found |> Map.toList |> List.filter (fun (_, share) -> share >= 0.01) |> List.map (fun (word, share) -> $"{word} {share:F2}") |> String.concat " "
        | None -> "none")
    |> String.concat " | "

/// What the play code makes of an answer: "sale", "paid", the pieces that go, or as written.
let judged kind world input beat ops =
    match kind with
    | "side"
    | "buy" ->
        let ops', found, _ = wait (Settle.judgeOneSided engine.Value world [] [ act hero ] input ops CancellationToken.None)
        (if ops' = ops then "not" else "given"), odds (Option.defaultValue [] found)
    // The sale itself is taken as told: that question was measured with #586. The pieces that go, and that the price is for them.
    | "unpriced" ->
        match Sales.unpaid world input ops with
        | None -> "not asked", ""
        | Some(sale, price, priced) ->
            let told = Settle.telling (Sales.soldFor world sale price) (resolution priced beat)
            let settled, parts, _ = wait (ManyStep.settle engine.Value world input ops told CancellationToken.None)
            let paid = settled.Ops |> List.sumBy (function ChangeGold(_, gold) when gold > 0 -> gold | _ -> 0)
            (match parts with
             | [ part ] -> string part.Pieces
             | _ -> "all"),
            $"{paid} of {price} gold"
    | "pile" ->
        let _, parts, _ = wait (ManyStep.settle engine.Value world input ops (resolution ops beat) CancellationToken.None)
        (match parts with
         | [ part ] -> string part.Pieces
         | _ -> "all"),
        ""
    | _ ->
        let ops', found, _ = wait (Settle.judgeSale engine.Value world input ops CancellationToken.None)
        (if ops' = ops then "not" else "sale"), odds (Option.defaultValue [] found)

let isRight (line: Line) answer =
    match line.Kind with
    | "pile"
    | "unpriced" when line.Label = "part" -> answer = string line.Goes
    | _ -> answer = line.Label

let isAsked (line: Line) =
    let world, ops = scene line

    match line.Kind with
    | "side"
    | "buy" -> (CoinKept.oneSided world [] [ act hero ] "" ops).IsSome
    | "unpriced" -> (Sales.unpaid world line.Input ops).IsSome
    | "pile" -> ops |> List.exists (OneOfMany.asked world >> Option.isSome)
    | _ -> (Sales.asked world line.Input ops).IsSome || (Sales.askedWider world line.Input ops).IsSome

/// Plays a set of lines so often, and prints ids and answers only.
let play (path: string) (repeats: int) (out: string) =
    Directory.CreateDirectory out |> ignore

    let outcomes =
        [ for repeat in 1 .. repeats do
              for line in load path do
                  let world, ops = scene line
                  let answer, found = judged line.Kind world line.Input line.Beat ops
                  let right = isRight line answer
                  printfn "r%d %s %s/%s -> %s %s %s" repeat line.Id line.Kind line.Label answer (if right then "" else "WRONG") found
                  line, repeat, answer, right ]

    File.WriteAllLines(
        Path.Combine(out, "outcomes.tsv"),
        outcomes |> List.map (fun (line, repeat, answer, right) -> $"{line.Id}\t{line.Kind}\t{line.Label}\t{repeat}\t{answer}\t{right}")
    )

    for (kind, label), lines in outcomes |> List.groupBy (fun (line, _, _, _) -> line.Kind, line.Label) do
        let ids = lines |> List.groupBy (fun (line, _, _, _) -> line.Id)
        let wrong = ids |> List.filter (snd >> List.exists (fun (_, _, _, right) -> not right)) |> List.map fst
        printfn "%s/%s: right in every repeat %d of %d; not: %A" kind label (ids.Length - wrong.Length) ids.Length wrong
match args with
| [ "check"; path ] ->
    for (kind, label), lines in load path |> List.groupBy (fun line -> line.Kind, line.Label) do
        let missed = lines |> List.filter (isAsked >> not) |> List.map _.Id
        printfn "%s/%s: asked about %d of %d; not asked: %A" kind label (lines.Length - missed.Length) lines.Length missed
| [ "saved"; out ] ->
    play (Path.Combine(__SOURCE_DIRECTORY__, "fresh.json")) 1 out // first: it is short

    // Played by hand: the evening, and the rehearsals where their folders are still there. The player's own stories stay shut.
    let ryans = Directory.GetDirectories "I:/Repos/RPGGen/stories" |> Array.map Path.GetFileName |> Set.ofArray

    let roots =
        "I:/Repos/RPGGen/.run/night/evening-stories/evening6/stories"
        :: ([ "options-298-bc0c09/.run/rehearsal-long"; "options-298-bc0c09/.run/rehearsal-fights"; "objective-leakey-f142b1/.run/rehearsal-evening"
              "festive-gould-b79049/.run/rehearsal-people"; "affectionate-goldwasser-486196/.run/reh" ]
            |> List.map (fun folder -> $"I:/Repos/RPGGen/.claude/worktrees/{folder}/stories"))
        |> List.filter Directory.Exists

    let byHand =
        [ for evening in roots do
            for story in Directory.GetDirectories evening |> Array.filter (fun story -> not (ryans.Contains(Path.GetFileName story)) && File.Exists(Path.Combine(story, "pages.jsonl"))) do
              match Store.load (Store.StoriesRoot evening) (Path.GetFileName story) with
              | Ok told ->
                  let pages = told.Pages |> List.sortBy (fun (page: Page) -> page.Number)
                  let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  for index, (page, before) in List.zip pages (List.truncate pages.Length worlds) |> List.indexed |> List.skip 1 do
                      { Run = "hand"; Story = Path.GetFileName story; IsPlay = true; Page = page; Before = before; Earlier = List.truncate index pages }
              | Error why -> failwith why ]

    let isShut (turn: Turn) =
        [ "blind"; "paid-again"; "sheet-2" ] |> List.exists turn.Run.Contains

    let rows =
        [ for turn in byHand @ all |> List.filter (fun turn -> turn.Page.Round.IsNone && not (isShut turn)) do
              for ops in turn.Page.Requested :: Option.toList turn.Page.FirstOps |> List.distinct do
                  let world, input = turn.Before, turn.Page.Input
                  let one (text: string) = text.ReplaceLineEndings " "
                  let row kind (answer, found) = $"{kind}\t{turn.Run} {turn.Story} p{turn.Page.Number}\t{answer}\t{found}\t%A{ops |> List.filter _.IsChangeGold}\t{one input}" |> one

                  if (Sales.asked world input ops).IsSome || (Sales.askedWider world input ops).IsSome then
                      row "sale" (judged "gift" world input "" ops)

                  if ops |> List.exists _.IsChangeGold && ops |> List.exists (OneOfMany.asked world >> Option.isSome) then
                      row "pile" (judged "pile" world input turn.Page.Beat ops)

                  if (CoinKept.oneSided world turn.Earlier turn.Page.Actions turn.Page.Input ops).IsSome then
                      let ops', found, _ = wait (Settle.judgeOneSided engine.Value world turn.Earlier turn.Page.Actions input ops CancellationToken.None)
                      row "side" ((if ops' = ops then "not" else "given"), odds (Option.defaultValue [] found)) ]
        |> List.distinct

    File.WriteAllLines(Path.Combine(out, "saved.tsv"), rows)
    printfn "%d rows" rows.Length
| [ path; repeats; out ] -> play path (int repeats) out
| _ -> printfn "see the head of this file"
