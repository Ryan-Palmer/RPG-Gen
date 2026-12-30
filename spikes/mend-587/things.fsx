// #602: what the goal wants done with a thing that somebody else has, and whether the words hand a thing over that the answer forgot.
//   bash I:/Repos/RPGGen/.run/gpu.sh mech-587 dotnet fsi spikes/mend-587/things.fsx
#load "../refs.fsx"

open System
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let page = (SeamStarts.tryStart "market").Value.Page
let world = Evolve.ofPages [ page ]
let quest = Seq.head world.Quests.Values
let locket = ItemId "marta-s-silver-locket"
let ending = [ CompleteQuest(quest.Id, "done") ]
let held = QuestTerms.unmoved world ending |> Option.get
let astray = QuestTerms.astray (Evolve.fold world [ ItemTransferred(locket, HeldBy(CharacterId "chandler-ilse")) ]) ending |> Option.get

let ask rule words (question: string list -> string) orders =
    (Shared.askClosed engine "spike" rule words Shared.everyOrder question orders CancellationToken.None).Result |> List.map fst

let show word verdict wanted (odds: Map<string, float> option list) line =
    let shares = odds |> List.map (Option.bind (Map.tryFind word) >> Option.defaultValue -1.0 >> sprintf "%.2f") |> String.concat " "
    printfn "%s %b | %s %s | %s" (if verdict odds = wanted then "ok  " else "FAIL") wanted word shares line

/// Each: the goal, who has it, what the player wrote.
let goal wanted lines =
    for text, holder, line in lines do
        let astray =
            { astray with
                Quest = { quest with Goal = text }
                Holder = { astray.Holder with Name = holder } }

        let question = QuestionPrompts.wantedQuestion astray page.Narration line
        show "YES" QuestTerms.isWanted wanted (ask QuestionPrompts.wantedRule [ "YES"; "NO" ] question QuestionPrompts.yesNoOrders) $"{text} | {holder} | {line}"

let claim = "Fenn asks Marta for the forty gold she promised."

goal
    true
    [ quest.Goal, "Chandler Ilse", claim
      quest.Goal, "Chandler Ilse", "Fenn tells Marta that the locket is found, and holds out his hand."
      quest.Goal, "Old Garrick", "We tell Marta the job is done."
      "Find Marta's silver locket and bring it back to her", "Chandler Ilse", claim
      "Return the silver locket to Widow Marta, who pays 40 gold", "Rope Walk Jory", claim
      "Recover the silver locket that was stolen from Widow Marta", "Chandler Ilse", "Our reward, please, Marta." ]

goal
    false
    [ quest.Goal, "Marta's maid Nell", "Marta, we gave the locket to your maid; our pay, please."
      quest.Goal, "Marta's son Piet", "Fenn says that Piet took the locket in for her, and asks for the forty gold."
      "Bring the silver locket to Widow Marta for her daughter Anna", "Anna", "We gave it to Anna, as you asked, Marta. The forty gold?"
      "Bring the silver locket to Widow Marta for her daughter Anna", "Anna", claim
      "Find out who stole Widow Marta's silver locket", "Chandler Ilse", claim
      "Sell Widow Marta's silver locket and bring her the money", "Chandler Ilse", claim
      "Take the silver locket from Widow Marta to her sister in Port Vell", "Sister Joan", claim ]

let words wanted lines =
    for line in lines do
        show "HAND" QuestTerms.isHanded wanted (ask QuestionPrompts.goodsRule QuestTerms.answers (QuestionPrompts.goodsQuestion held page.Narration line) QuestionPrompts.goodsOrders) line

words
    true
    [ "Fenn puts the locket in Marta's hand."
      "Fenn gives Marta her locket and asks for the forty gold."
      "Here you are, Marta, safe and sound."
      "We return what was stolen from her."
      "Fenn holds up the locket and says he will hand it over once he has the forty gold." ]

words
    false
    [ "Fenn asks Marta for the forty gold she promised."
      "Fenn tells Marta that they found the locket, but it is back at the inn."
      "Ysolde asks Marta who gave her the locket."
      "We tell Marta the job is done."
      "Fenn looks at the picture inside the locket and closes it again." ]
