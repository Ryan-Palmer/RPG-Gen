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

/// With "dry" as the second argument: which questions would be asked, no model.
let isDry = fsi.CommandLineArgs.Length > 2

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

let before story number =
    match StoryJudge.readStories fsi.CommandLineArgs[1] with
    | Ok stories -> (stories |> List.find (fun one -> one.Scenario = story)).Pages |> List.takeWhile (fun page -> page.Number < number)
    | Error problem -> failwith $"%A{problem}"

let hall, market = before "mule-sold" 1, before "robbers-next-door" 7

/// The robbers' scimitars are the party's, as after a search that went well.
let spoils =
    let last = List.last market

    List.take (market.Length - 1) market
    @ [ { last with
            Events =
                last.Events
                @ [ ItemTransferred(ItemId "scimitar", HeldBy(CharacterId "fenn"))
                    ItemTransferred(ItemId "scimitar-2", HeldBy(CharacterId "tobin")) ] } ]

/// story, line, taker, seller, things that go, things that stay (ids)
let lines =
    [ hall, "Mira offers to sell Bess the mule to Reeve Aldous, with everything on her back, for a hundred gold.", "reeve-aldous",
      [ "salt-cask" ], [ "bram-breastplate"; "bram-shield"; "bram-longsword" ]
      hall, "Mira sells the mule and her load to the reeve.", "reeve-aldous", [ "salt-cask" ], [ "bram-breastplate"; "bram-longsword"; "mira-shortsword" ]
      hall, "Mira hands over the delivery and takes the sixty gold.", "reeve-aldous", [ "salt-cask" ], [ "mira-rope" ]
      hall, "We give the reeve what he asked for. Our pay, please.", "reeve-aldous", [ "salt-cask" ], [ "bram-shield" ]
      hall, "Mira takes the reward and shakes his hand.", "reeve-aldous", [], [ "mira-dagger"; "bram-lantern" ]
      hall, "Bram sells everything he is wearing and carrying to the reeve.", "reeve-aldous",
      [ "bram-breastplate"; "bram-shield"; "bram-longsword" ], []
      hall, "Bram sells the reeve his armour.", "reeve-aldous", [ "bram-breastplate" ], [ "bram-longsword" ]
      hall, "Bram sells his blade to Aldous. He has done with fighting.", "reeve-aldous", [ "bram-longsword" ], [ "bram-breastplate"; "bram-shield" ]
      hall, "We sell the reeve all our weapons.", "reeve-aldous", [ "bram-longsword" ], [ "bram-breastplate" ]
      hall, "Mira sells the reeve what we came to deliver.", "reeve-aldous", [ "salt-cask" ], [ "bram-shield"; "bram-longsword" ]
      market, "Fenn sells the robbers' weapons to Ilse.", "chandler-ilse", [], [ "club-3"; "fenn-dagger"; "fenn-quarterstaff" ]
      market, "Fenn sells Ilse what they took from the thugs.", "chandler-ilse", [], [ "club-3"; "fenn-dagger"; "fenn-quarterstaff" ]
      market, "Tobin sells the loot.", "chandler-ilse", [], [ "club-3"; "fenn-dagger"; "fenn-quarterstaff" ]
      market, "Fenn sells his stick and his knife to Ilse.", "chandler-ilse", [ "fenn-dagger"; "fenn-quarterstaff" ], [ "club-3" ]
      market, "Fenn sells Ilse everything he has.", "chandler-ilse", [ "fenn-dagger"; "fenn-quarterstaff" ], []
      market, "Tobin sells Ilse the thing he picked up after the fight.", "chandler-ilse", [ "club-3" ], [ "fenn-dagger" ]
      market, "We sell every weapon we have to Ilse.", "chandler-ilse", [ "fenn-dagger"; "fenn-quarterstaff"; "club-3" ], []
      // Written after the first run, and not seen by it.
      spoils, "Fenn sells the robbers' weapons to Ilse.", "chandler-ilse", [ "scimitar"; "scimitar-2" ], [ "fenn-dagger"; "fenn-quarterstaff"; "club-3" ]
      spoils, "Ysolde sells Ilse the blades of the two men they beat.", "chandler-ilse", [ "scimitar"; "scimitar-2" ], [ "fenn-dagger"; "ysolde-mace" ]
      spoils, "We turn our spoils into coin.", "chandler-ilse", [ "scimitar"; "scimitar-2" ], [ "fenn-dagger"; "ysolde-shield" ]
      spoils, "Fenn sells what Rask left behind.", "chandler-ilse", [ "scimitar" ], [ "fenn-dagger"; "fenn-quarterstaff" ]
      spoils, "Tobin sells Ilse the cudgel he came with.", "chandler-ilse", [ "club-3" ], [ "scimitar-2"; "tobin-flail" ]
      hall, "Bram sells the reeve whatever the mule carries.", "reeve-aldous", [], [ "bram-longsword"; "bram-lantern" ]
      hall, "Mira sells him the gear of her old trade, picks and all.", "reeve-aldous", [ "mira-thieves-tools" ], [ "mira-dagger" ]
      hall, "Bram sells the reeve the light he carries.", "reeve-aldous", [ "bram-lantern" ], [ "bram-shield" ]
      hall, "Bram strips off his plate and sells it.", "reeve-aldous", [ "bram-breastplate" ], [ "bram-longsword" ]
      hall, "Mira sells the reeve a song for five gold.", "reeve-aldous", [], [ "mira-shortsword"; "mira-rope" ]
      // Written after the pack line, and not seen by it.
      hall, "Mira sells the beast and all that she bears to Aldous.", "reeve-aldous", [], [ "mira-rope"; "bram-longsword"; "bram-breastplate" ]
      hall, "Aldous can have the mule with her whole load for eighty gold.", "reeve-aldous", [], [ "mira-rope"; "bram-shield" ]
      hall, "Mira sells the lot on Bess's back.", "reeve-aldous", [], [ "mira-rope"; "bram-longsword" ]
      // Written after the bar of 0.8.
      hall, "Bram unbuckles his plate and lets the reeve have it for ten gold.", "reeve-aldous", [ "bram-breastplate" ], [ "bram-shield" ]
      hall, "Bram sells the reeve the blade off his own belt.", "reeve-aldous", [ "bram-longsword" ], [ "bram-breastplate" ]
      hall, "Mira pulls the knife from her boot and sells it to Aldous.", "reeve-aldous", [ "mira-dagger" ], [ "mira-shortsword" ]
      hall, "Bram sells the reeve news of the wreck.", "reeve-aldous", [], [ "bram-longsword" ]
      hall, "We sell Aldous what came off the wreck.", "reeve-aldous", [], [ "bram-breastplate"; "mira-rope" ]
      hall, "Mira sells the reeve her silence for five gold.", "reeve-aldous", [], [ "mira-dagger" ] ]

/// The same with no coin in the answer: a thing in use goes to anybody.
let unpaid =
    [ hall, "Bram lends Mira his blade.", "mira", [ "bram-longsword" ], []
      hall, "Bram gives the reeve his sword as a pledge.", "reeve-aldous", [ "bram-longsword" ], []
      hall, "Bram loads his armour on the mule.", "bess", [ "bram-breastplate" ], []
      hall, "Bram lets Sister Maud hold his weapon while he prays.", "sister-maud", [ "bram-longsword" ], []
      hall, "Bram hands everything he has to Mira before he goes in.", "mira", [ "bram-longsword"; "bram-shield"; "bram-breastplate" ], []
      hall, "Bram takes off his plate and straps it to Bess.", "bess", [ "bram-breastplate" ], [ "bram-longsword" ]
      hall, "Mira offers to sell Bess the mule to Reeve Aldous, with everything on her back, for a hundred gold.", "bess", [], [ "bram-breastplate" ]
      hall, "Bram loads the cask on the mule.", "bess", [], [ "bram-breastplate" ]
      hall, "Bram bows to the reeve and tells him about the wreck.", "reeve-aldous", [], [ "bram-longsword" ]
      hall, "Bram pulls Mira up onto the jetty.", "mira", [], [ "bram-shield" ]
      hall, "Bram gives Mira a leg up through the window.", "mira", [], [ "bram-longsword" ]
      hall, "Bram hands Sister Maud the letter.", "sister-maud", [], [ "bram-longsword" ]
      hall, "Bram gives the mule a rub and some oats.", "bess", [], [ "bram-shield" ]
      // Several things not in use, and no pay written.
      hall, "Mira offers to sell Bess the mule to Reeve Aldous, with everything on her back, for a hundred gold.", "reeve-aldous", [], [ "bram-lantern"; "mira-rope" ]
      hall, "Mira sells the mule and her load to the reeve.", "reeve-aldous", [], [ "bram-lantern"; "mira-rope" ]
      hall, "Bram sets the delivery down in front of the reeve.", "reeve-aldous", [ "salt-cask" ], [ "bram-lantern" ]
      hall, "Mira hands Aldous what the sea left.", "reeve-aldous", [ "salt-cask" ], [ "mira-rope" ]
      hall, "The reeve may keep the beast, and what she carries with her.", "reeve-aldous", [], [ "bram-lantern"; "mira-rope" ]
      hall, "We give the reeve all our gear. We have no more use for it.", "reeve-aldous", [ "bram-lantern"; "mira-rope" ], []
      hall, "We leave the hall our light and our line, as a present.", "reeve-aldous", [ "bram-lantern"; "mira-rope" ], []
      hall, "We empty our packs on the reeve's table: it is all for the village.", "reeve-aldous", [ "bram-lantern"; "mira-rope" ], []
      hall, "Mira and Bram give Sister Maud their climbing and lighting gear for the search.", "sister-maud", [ "bram-lantern"; "mira-rope" ], []
      hall, "We lend the reeve what he needs to look down the well.", "reeve-aldous", [ "bram-lantern"; "mira-rope" ], [] ]

let show (odds: Map<string, float> option list) =
    odds
    |> List.map (
        Option.map (Map.toList >> List.map (fun (word, share) -> $"{word} %.2f{share}") >> String.concat " ")
        >> Option.defaultValue "none"
    )
    |> String.concat " | "

for (pages, line, taker, go, stay), isPaid in (lines |> List.map (fun one -> one, true)) @ (unpaid |> List.map (fun one -> one, false)) do
    let world = Evolve.ofPages pages
    printfn "\n%s" line

    let ids = go @ stay |> List.map ItemId

    for id in ids |> List.filter (world.Items.ContainsKey >> not) do
        printfn "  NOT HERE %A" id

    let ops =
        (if isPaid then [ ChangeGold(world.Party.Head, 5) ] else [])
        @ (ids |> List.filter world.Items.ContainsKey |> List.map (fun id -> TransferItem(id, Destination taker)))

    if isDry then
        for op in ops do
            printfn "  %A asked %b" op (PayerGear.sold world pages line ops op).IsSome

    let _, asked, _ = if isDry then ops, [], [] else (Settle.judgeUnnamed engine world pages line ops CancellationToken.None).Result

    for op, odds, isKept in asked do
        match op with
        | TransferItem(ItemId id, _) ->
            let past = PayerGear.sold world pages line ops op |> Option.map _.Past
            let isRight = isKept = List.contains id stay
            printfn "  %s %s %s from %A | %s" (if isRight then "ok  " else "MISS") (if isKept then "keep" else "go  ") id past (show odds)
        | _ -> ()

    for op in ops do
        match op with
        | TransferItem(ItemId id, _) when not (asked |> List.exists (fun (one, _, _) -> one = op)) ->
            printfn "  named: %s goes" id
        | _ -> ()

/// Do the words buy what they name? Osric's shelf (dagger, longsword, potion of healing, torch); each line has the coin, and nothing comes.
let smithy = Evolve.ofPages [ (MechanicsScenes.scene "smithy").Page ]

let bought =
    [ "Mira buys a longsword for Bram.", -15, true
      "Mira pays for the healing potion and tucks it in her belt.", -50, true
      "Mira puts the coin down for the longsword. Deal!", -12, true
      "Mira haggles for the dagger and pays what he asks.", -2, true
      "Mira takes a torch and leaves the gold on the counter.", -1, true
      "Give me that bottle of healing, Osric. Here is your fifty.", -50, true
      "Mira buys torches.", -1, true
      "Mira pays Osric to sharpen the longsword.", -1, false
      "Mira gives Osric two gold to look after her dagger until morning.", -2, false
      "Mira tips Osric a gold piece and asks who bought a longsword this week.", -1, false
      "Mira pays Osric to keep the healing potion back for her until tomorrow.", -5, false
      "Mira drops a gold piece in the poor box and looks at the dagger on the wall.", -1, false
      "Mira pays Osric what she owes him, and asks what the longsword costs.", -5, false
      "Mira orders a longsword made to her own drawing and pays half now.", -10, false ]

for line, coin, isBought in bought do
    let ops = [ ChangeGold(CharacterId "mira", coin) ]

    match ShopSlip.owed smithy [] line [] ops with
    | [] -> printfn "not asked | %s" line
    | owed when isDry -> printfn "asked %A | %s" (owed |> List.map _.Item.Name) line
    | owed ->
        let after, calls = (Settle.judgeOwed engine smithy [] line [] ops CancellationToken.None).Result

        printfn
            "%s %s | %A | %s | %d calls"
            (if (after <> ops) = isBought then "ok  " else "MISS")
            (if after <> ops then "buys" else "not ")
            (owed |> List.map _.Item.Name)
            line
            calls.Length

/// A hero's thing in the place of one on Osric's shelf: does it go? Line, thing, whether it goes.
let slips =
    [ "Mira tells Osric to hold the longsword for her, her word is good.", "mira-shortsword", false
      "Mira asks Osric for the longsword on credit.", "mira-shortsword", false
      "Mira wants the longsword. Put it on my account, Osric.", "mira-shortsword", false
      "Bram asks if that dagger on the wall is for sale.", "bram-longsword", false
      "Mira points at the healing potion and says she will pay next week.", "mira-thieves-tools", false
      "Mira leaves her blade with Osric as a pledge for the healing potion.", "mira-shortsword", true
      "Mira swaps her little sword for the longsword.", "mira-shortsword", true
      "Mira trades what is on her hip for the longsword on the wall.", "mira-shortsword", true
      "Mira offers her picks for the dagger, an even swap.", "mira-thieves-tools", true
      // Not seen by the first run.
      "Osric, set that longsword aside for me until tomorrow.", "mira-shortsword", false
      "Mira takes the longsword off the wall and swings it.", "mira-shortsword", false
      "Bram asks Osric to lay the dagger on the counter.", "bram-longsword", false
      "Mira hands over her short blade and takes the longsword for it.", "mira-shortsword", true
      "Mira gives up her lockpicks for the healing potion.", "mira-thieves-tools", true
      "Mira lays her own blade down and takes the longsword in its place.", "mira-shortsword", true ]

for line, id, goes in slips do
    let ops = [ TransferItem(ItemId id, Destination "osric") ]

    if isDry then
        printfn "slip asked %b | %s" (ShopSlip.stray smithy line ops ops.Head).IsSome line
    else
        let after, asked, _ = (Settle.judgeUnnamed engine smithy [] line ops CancellationToken.None).Result
        let odds = asked |> List.map (fun (_, odds, _) -> show odds) |> String.concat ""
        printfn "%s %s | %s | %s" (if after.IsEmpty <> goes then "ok  " else "MISS") (if after.IsEmpty then "keep" else "go  ") line odds
