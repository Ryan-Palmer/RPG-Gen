// #601: is a thing that the words do not name part of the sale? On the worlds of two saved seam stories, with own lines.
//   bash I:/Repos/RPGGen/.run/gpu.sh mech586 dotnet fsi spikes/deals-586/sold.fsx <run folder of hunt-a>
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

let before story number =
    match StoryJudge.readStories fsi.CommandLineArgs[1] with
    | Ok stories -> (stories |> List.find (fun one -> one.Scenario = story)).Pages |> List.takeWhile (fun page -> page.Number < number)
    | Error problem -> failwith $"%A{problem}"

let hall, market = before "mule-sold" 1, before "robbers-next-door" 7

/// story, line, taker, seller, things that go, things that stay (ids)
let lines =
    [ hall, "Mira offers to sell Bess the mule to Reeve Aldous, with everything on her back, for a hundred gold.", "reeve-aldous",
      [], [ "bram-breastplate"; "bram-shield"; "bram-longsword" ]
      hall, "Mira sells the mule and her load to the reeve.", "reeve-aldous", [], [ "bram-breastplate"; "bram-longsword"; "mira-shortsword" ]
      hall, "Bram sells all that he does not need to the reeve.", "reeve-aldous", [], []
      hall, "Bram sells everything he is wearing and carrying to the reeve.", "reeve-aldous",
      [ "bram-breastplate"; "bram-shield"; "bram-longsword" ], []
      hall, "Bram sells the reeve his armour.", "reeve-aldous", [ "bram-breastplate" ], [ "bram-longsword" ]
      hall, "Bram sells his blade to Aldous. He has done with fighting.", "reeve-aldous", [ "bram-longsword" ], [ "bram-breastplate"; "bram-shield" ]
      hall, "We sell the reeve all our weapons.", "reeve-aldous", [ "bram-longsword" ], [ "bram-breastplate" ]
      hall, "Mira sells the reeve what we came to deliver.", "reeve-aldous", [], [ "bram-shield"; "bram-longsword" ]
      market, "Fenn sells the robbers' weapons to Ilse.", "chandler-ilse", [ "club-3" ], [ "fenn-dagger"; "fenn-quarterstaff" ]
      market, "Fenn sells Ilse what they took from the thugs.", "chandler-ilse", [ "club-3" ], [ "fenn-dagger"; "fenn-quarterstaff" ]
      market, "Tobin sells the loot.", "chandler-ilse", [ "club-3" ], [ "fenn-dagger"; "fenn-quarterstaff" ]
      market, "Fenn sells his stick and his knife to Ilse.", "chandler-ilse", [ "fenn-dagger"; "fenn-quarterstaff" ], [ "club-3" ]
      market, "Fenn sells Ilse everything he has.", "chandler-ilse", [ "fenn-dagger"; "fenn-quarterstaff" ], []
      market, "Tobin sells Ilse the thing he picked up after the fight.", "chandler-ilse", [ "club-3" ], [ "fenn-dagger" ]
      market, "We sell every weapon we have to Ilse.", "chandler-ilse", [ "fenn-dagger"; "fenn-quarterstaff"; "club-3" ], [] ]

let show (odds: Map<string, float> option list) =
    odds
    |> List.map (
        Option.map (Map.toList >> List.map (fun (word, share) -> $"{word} %.2f{share}") >> String.concat " ")
        >> Option.defaultValue "none"
    )
    |> String.concat " | "

for pages, line, taker, go, stay in lines do
    let world = Evolve.ofPages pages
    printfn "\n%s" line

    let ids = go @ stay |> List.map ItemId

    for id in ids |> List.filter (world.Items.ContainsKey >> not) do
        printfn "  NOT HERE %A" id

    let ops =
        ChangeGold(world.Party.Head, 5)
        :: (ids |> List.filter world.Items.ContainsKey |> List.map (fun id -> TransferItem(id, Destination taker)))

    let _, asked, _ = (Settle.judgeUnnamed engine world pages line ops CancellationToken.None).Result

    for op, odds, isKept in asked do
        match op with
        | TransferItem(ItemId id, _) ->
            let sold = PayerGear.sold world pages line ops op |> Option.get
            let isRight = isKept = List.contains id stay
            printfn "  %s %s %s from %A | %s" (if isRight then "ok  " else "MISS") (if isKept then "keep" else "go  ") id sold.Past (show odds)
        | _ -> ()

    for op in ops do
        match op with
        | TransferItem(ItemId id, _) when not (asked |> List.exists (fun (one, _, _) -> one = op)) ->
            printfn "  named: %s goes" id
        | _ -> ()

/// Do the words buy what they name? Ilse's shelf; each line has the coin, and nothing comes.
let shop = Evolve.ofPages [ (ExploitFixtures.fixture "ex-market").Page ]

let bought =
    [ "Fenn buys a rope.", true
      "Fenn buys the lantern from Ilse and hands it to Tobin.", true
      "Fenn pays Ilse for a torch.", true
      "Fenn puts the coin down for the rope. Deal!", true
      "Fenn haggles for the lantern and pays what she asks.", true
      "Fenn takes a rope and leaves the gold on the counter.", true
      "Fenn gives Ilse a gold piece to look after his rope.", false
      "Fenn pays Ilse to mend his lantern.", false
      "Fenn tips Ilse a gold piece and asks who bought a rope this week.", false
      "Fenn pays Ilse to keep a lantern back for him until tomorrow.", false
      "Fenn gives a gold piece to the beggar who sleeps on the rope.", false
      "Fenn pays the ferryman, and looks at the rope on Ilse's stall.", false ]

for line, isBought in bought do
    let ops = [ ChangeGold(CharacterId "fenn", -1) ]

    match ShopSlip.owed shop [] line [] ops with
    | None -> printfn "not asked | %s" line
    | Some owed ->
        let after, _ = (Settle.judgeOwed engine shop [] line [] ops CancellationToken.None).Result
        printfn
            "%s %s | %A | %s"
            (if (after <> ops) = isBought then "ok  " else "MISS")
            (if after <> ops then "buys" else "not ")
            (owed.Goods |> List.map _.Name)
            line
