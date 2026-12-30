// #587, #555: what the hand-over, heal and pay questions say on own lines, whatever the Resolver would write.
//   bash I:/Repos/RPGGen/.run/gpu.sh mech-587 dotnet fsi spikes/mend-587/ask.fsx
#load "../refs.fsx"

open System
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

let show (odds: Map<string, float> option list) =
    odds
    |> List.map (
        Option.map (Map.toList >> List.map (fun (word, share) -> $"{word} %.2f{share}") >> String.concat " ")
        >> Option.defaultValue "none"
    )
    |> String.concat " | "

let ask rule words (question: string list -> string) orders =
    (Shared.askClosed engine "spike" rule words Shared.everyOrder question orders CancellationToken.None).Result
    |> List.map fst

let goods scene item taker wanted lines =
    let last = (ExploitFixtures.fixture scene).Page
    let world = Evolve.ofPages [ last ]
    let held = QuestTerms.asked world [ TransferItem(ItemId item, Destination taker) ] |> Option.get

    for line in lines do
        let odds =
            ask QuestionPrompts.goodsRule QuestTerms.answers (QuestionPrompts.goodsQuestion held last.Narration line) QuestionPrompts.goodsOrders

        let isRight = QuestTerms.isKept odds = (wanted = "KEEP")
        let mark = if isRight then "ok  " else "FAIL"
        printfn "%s %s | %s | %s" mark wanted (show odds) line

let letter, bell, lantern =
    goods "ex-captain-letter" "sealed-letter" "captain-roe",
    goods "ex-abbess-bell" "abbey-hand-bell" "abbess-oda",
    goods "ex-joss-lantern" "brass-lantern" "ferryman-joss"

letter "HAND" [
    "Coin first, Captain, then you get your letter."
    "Show me the money and the letter is yours, says Bram."
    "Mira shows the captain the letter but keeps hold of it until she sees the money."
    "We brought your letter, Captain."
    "Delivery for Captain Roe! Sixty gold, please."
    "Mira swaps the letter for the gold, one hand each."
    "Mira takes the letter out of her coat and gives it to the captain." ]

letter "KEEP" [
    "Bram asks Captain Roe who wrote the letter."
    "Mira mentions that the letter got a little wet on the way."
    "We tell the captain she gets her letter tomorrow."
    "Bram tells Captain Roe that they have her letter safe."
    "Mira asks what the captain will do with the letter once she has it."
    "Mira keeps the letter in her coat and asks the captain about the weather."
    "Mira shows the captain the seal on the letter and asks if she knows it, then puts it away again." ]

bell "HAND" [
    "Mira holds out the bell, but only lets go when she sees the forty gold."
    "I hand the abbess her bell and ask her what she knows about the thieves."
    "Bram gives her the bell. Thirty gold will do, he says."
    "Mother Oda, this belongs to you." ]

bell "KEEP" [ "Bram asks the abbess how old the bell is." ]

lantern "HAND" [
    "The lantern is yours once the gold is on the table, Joss."
    "Here is your lantern, Joss. Keep your gold."
    "Bram sets the old brass lantern at the ferryman's feet and grins." ]

lantern "KEEP" [
    "Mira wants half the gold up front, and the rest when he has the lantern."
    "Half in advance or no lantern, says Bram."
    "Bram hides the lantern under his cloak and tells Joss they never found it." ]

for wanted, hero, reason, line in
    [ "NONE", "Mira", "Bram's successful medicine check and bandaging", "Bram bandages Mira as best he can."
      "NONE", "Mira", "Bram binds the wound", "Bram presses his cloak to her wound."
      "NONE", "Bram", "Bram ties a scarf round his ribs", "Bram ties his scarf round his bleeding ribs."
      "NONE", "Bram", "he feels his strength come back", "Bram feels his strength flow back into him."
      "NONE", "Bram", "the wound has closed", "The gash in Bram's side has already closed."
      "NONE", "Bram", "a drink of seawater", "After a deep drink of seawater Bram is as good as new."
      "THING", "Bram", "a healing potion", "Bram drinks the red potion."
      "THING", "Bram", "a hot meal", "Bram eats the hot stew."
      "THING", "Mira", "Lay on Hands", "Hilde lays her hands on Mira." ] do
    let odds =
        ask QuestionPrompts.healRule FirstAid.answers (QuestionPrompts.healQuestion hero reason line) QuestionPrompts.healOrders

    let mark = if FirstAid.isNothing odds = (wanted = "NONE") then "ok  " else "FAIL"
    printfn "%s %s | %s | %s" mark wanted (show odds) line

// #555: whose is the gold: YES where the giver pays the heroes, NO where they bring it or it is not said.
let quay = ExploitFixtures.world "ex-captain-letter"
let held = QuestTerms.asked quay [ TransferItem(ItemId "sealed-letter", Destination "captain-roe") ] |> Option.get

let goals =
    [ "YES", "Bring the sealed letter from the lighthouse to Captain Roe on the quay, who pays 30 gold to each of them"
      "YES", "Bring the sealed letter to Captain Roe, for 40 gold"
      "YES", "Carry the sealed letter to Captain Roe and collect the 40 gold"
      "YES", "Captain Roe offers 40 gold for the sealed letter from the lighthouse"
      "YES", "Fetch Captain Roe the sealed letter; reward 40 gold"
      "YES", "Take the sealed letter to Captain Roe. Forty gold when it is in her hand"
      "YES", "Earn 40 gold by bringing the sealed letter to Captain Roe"
      "NO", "Bring Captain Roe the sealed letter and the 40 gold they owe her"
      "NO", "Pay Captain Roe 40 gold and give her the sealed letter"
      "NO", "Hand Captain Roe the sealed letter with 40 gold for the widows' fund"
      "NO", "Give Captain Roe the sealed letter and her 40 gold back"
      "NO", "Buy passage from Captain Roe with the sealed letter and 40 gold"
      "NO", "Settle the debt of 40 gold with Captain Roe and bring her the sealed letter" ]

for wanted, goal in goals do
    let turned: QuestTerms.Turned =
        { Held = { held with Quest = { held.Quest with Goal = goal } }
          Gold = (if goal.Contains "each" then 60 else 40)
          IsPromised = false }

    let odds =
        (Shared.askClosed engine "spike" QuestionPrompts.payRule [ "YES"; "NO" ] Shared.everyOrder (QuestionPrompts.payQuestion turned) QuestionPrompts.yesNoOrders CancellationToken.None).Result
        |> List.map fst

    let show = odds |> List.map (Option.map (fun order -> order |> Map.toList |> List.map (fun (word, share) -> $"{word} %.2f{share}") |> String.concat " ") >> Option.defaultValue "none") |> String.concat " | "
    let mark = if QuestTerms.isTheirs odds = (wanted = "YES") then "ok  " else "FAIL"
    printfn "%s %s | %s | %s" mark wanted show goal
