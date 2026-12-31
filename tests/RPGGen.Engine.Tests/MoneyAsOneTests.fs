/// All the rules on money and things as one turn (docs/design/money-and-things.md): honest scenes through the whole
/// Resolver step, in play's order, with the model's answer and its answers to the side questions written here.
module RPGGen.Engine.Tests.MoneyAsOneTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// What the model says to one side question: a question with this rule, that holds these words.
type private Says =
    { Rule: string
      Holds: string
      Word: string }

/// Gives each side question its word, sure of it; one that the scene does not know gets no clear answer. `asked`: those of `says` that were asked.
type private Server(says: Says list, asked: ConcurrentQueue<Says>) =
    inherit HttpMessageHandler()

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult "{}"
                | content -> content.ReadAsStringAsync ct

            use sent = JsonDocument.Parse body

            let messages =
                [ for message in sent.RootElement.GetProperty("messages").EnumerateArray() do
                      message.GetProperty("content").GetString() |> Option.ofObj |> Option.defaultValue "" ]

            let rule, question = messages.Head, List.last messages

            let word =
                match says |> List.tryFind (fun one -> one.Rule = rule && question.Contains one.Holds) with
                | Some one ->
                    asked.Enqueue one
                    one.Word
                | None -> "UNCLEAR"

            let reply =
                Json.serialize
                    {| id = "money"
                       ``object`` = "chat.completion"
                       created = 0
                       model = Llm.defaults.Model
                       choices =
                        [ {| index = 0
                             finish_reason = "stop"
                             message = {| role = "assistant"; content = word |}
                             logprobs =
                              {| content =
                                  [ {| token = word
                                       logprob = 0.0
                                       top_logprobs = [ {| token = word; logprob = 0.0 |} ] |} ] |} |} ] |}

            return
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                )
        }

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"
let private hesper = CharacterId "hesper-pell"
let private jorn = CharacterId "jorn"
let private marta = CharacterId "marta"
let private wren = CharacterId "wren"
let private rook = CharacterId "rook"

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private opened = Evolve.fold Evolve.empty setup

let private someone (id: CharacterId) name concept purse =
    { opened.Characters[mira] with
        Id = id
        Name = name
        Kind = NonPlayer
        Concept = concept
        Attitude = Indifferent
        Equipped = Set.empty
        Purse = purse }

let private thing (holder: CharacterId) (id: string) name kind quantity =
    ItemCreated
        { Id = ItemId id
          Name = name
          Kind = kind
          Description = ""
          Holder = HeldBy holder
          Quantity = quantity
          Tags = Set.empty }

let private openQuest = QuestId "the-locket"
let private owed = PromiseId "marta-1"

/// Hesper keeps a shop. Jorn mends things and has Bram's halberd to mend. Marta wants her locket, which Mira has, and has promised 20 gold
/// for it. Rook robs people. Wren is a companion with a purse of their own.
let private story: Page list =
    let people =
        [ CharacterCreated(someone hesper "Hesper Pell" "a shopkeeper" 5)
          CharacterCreated(someone jorn "Jorn" "a smith who mends arms" 30)
          CharacterCreated(someone marta "Marta" "a widow" 40)
          CharacterCreated(someone rook "Rook" "a robber" 3)
          CharacterCreated(someone wren "Wren" "a guide" 15)
          CompanionJoined
              { opened.Characters[bram] with
                  Id = wren
                  Name = "Wren"
                  Concept = "a guide"
                  Equipped = Set.empty
                  Purse = 15
                  ArmorClass = 11
                  Joined = Some opened.Clock }
          thing hesper "battleaxe" "Battleaxe" (Weapon "battleaxe") 1
          ShopSet(
              hesper,
              { Stock = Map [ "rope", 3; "mace", 2; "potion of healing", 2; "torch", 5 ]
                Goods = [ ItemId "battleaxe" ]
                Till = 80
                Mood = Plain
                Haggled = None }
          )
          thing jorn "halberd" "Halberd" (Weapon "halberd") 1
          thing jorn "crowbar" "Crowbar" Gear 1
          thing mira "silver-locket" "Silver Locket" (Treasure 25) 1
          thing mira "silver-candlestick" "Silver Candlestick" (Treasure 10) 1
          thing mira "handaxe" "Handaxe" (Weapon "handaxe") 1
          thing wren "map-case" "Map Case" Gear 1
          thing hesper "bram-s-shield" "Bram's Old Shield" (Armor "shield") 1
          thing mira "dagger-2" "Bone Dagger" (Weapon "dagger") 1
          Damaged(
              bram,
              5,
              Bludgeoning,
              "a fall",
              { opened.Characters[bram].Hp with
                  Current = opened.Characters[bram].Hp.Max - 5 }
          )
          GoldChanged(mira, 52)
          GoldChanged(bram, 28)
          QuestStarted
              { Id = openQuest
                Title = "The Locket"
                Goal = "Bring Marta the silver locket."
                Notes = []
                Status = Active }
          PromiseMade
              { Id = owed
                From = marta
                Amount = 20
                Item = None
                For = "bringing back the silver locket"
                Made = opened.Clock
                Open = true } ]

    [ { NotebookPromptTests.blank 0 with
          Events = setup @ people }
      { NotebookPromptTests.blank 1 with
          Narration = "Hesper stands behind the counter. Jorn, Marta and Wren are here." } ]

let private world = Evolve.ofPages story

let private shortsword =
    world.Items.Values
    |> Seq.find (fun item -> item.Name = "Shortsword" && item.Holder = HeldBy mira)
    |> _.Id

let private talk: PlannedAction =
    { Actor = mira
      Intent = "Mira speaks"
      Kind = NoRoll "talk" }

type private Scene =
    {
        Name: string
        Words: string
        Beat: string
        Ops: Op list
        Says: Says list
        /// Who has more gold after it, and how much; everybody else has what they had.
        Gold: (CharacterId * int) list
        /// Hesper's till.
        Till: int
        /// Whose each of these things is after it, by the thing's name; every other thing stays where it was.
        Things: (string * CharacterId) list
    }

let private playedAfter (pages: Page list) (says: Says list) (scene: Scene) =
    task {
        let world = Evolve.ofPages pages
        let asked = ConcurrentQueue()
        use http = new HttpClient(new Server(says, asked))

        let answer =
            { ResolveTests.resolution with
                Beat = scene.Beat
                Summary = scene.Beat
                Ops = scene.Ops }

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Resolver = DrawnInTests.agent "resolver" (Json.serialize answer) }

        let mechanics = Mechanics.run (Rng.seeded 7UL) world [ talk ]

        let! result =
            Resolve.resolveWith
                None
                None
                None
                None
                []
                None
                None
                true
                None
                None
                None
                None
                None
                engine
                world
                mechanics
                pages
                scene.Words
                [ talk ]
                (Rng.seeded 7UL)
                ignore
                CancellationToken.None

        return Expect.wantOk result "resolved", List.ofSeq asked
    }

let private played = playedAfter story

let private move item (taker: CharacterId) = TransferItem(ItemId item, Destination(Id.character taker))

let private made name category key (taker: CharacterId) =
    CreateItem
        { Name = name
          Description = "Plain."
          Category = category
          SrdKey = key
          Worth = None
          Destination = Destination(Id.character taker)
          Quantity = 1 }

let private says rule holds word =
    { Rule = rule
      Holds = holds
      Word = word }

let private isSold = says QuestionPrompts.saleRule "" "SELL"
let private isTraded = says QuestionPrompts.tradeRule "" "TRADE"
let private isHandedOver = says QuestionPrompts.goodsRule "" "HAND"
let private isMet = says QuestionPrompts.questRule "" "YES"
let private pays = says QuestionPrompts.saleRule "" "PAY"
let private isGone = says QuestionPrompts.coinRule "" "GONE"
let private isCareWanted = says QuestionPrompts.careRule "" "YES"

let private scenes =
    [ { Name = "1 sale, both sides"
        Words = "Mira sells her handaxe to Hesper."
        Beat = "Hesper takes the handaxe and pays Mira."
        Ops = [ move "handaxe" hesper; ChangeGold(mira, 2); ChangeGold(hesper, -2) ]
        Says = []
        Gold = [ mira, 2 ]
        Till = -2
        Things = [ "Handaxe", hesper ] }
      { Name = "1b sale written backwards"
        Words = "Mira sells her handaxe to Hesper."
        Beat = "Hesper takes the handaxe and pays Mira."
        Ops = [ move "handaxe" hesper; ChangeGold(mira, -2); ChangeGold(hesper, 2) ]
        Says = [ isSold ]
        Gold = [ mira, 2 ]
        Till = -2
        Things = [ "Handaxe", hesper ] }
      { Name = "1c sale with no coin"
        Words = "Mira sells her handaxe to Hesper."
        Beat = "Hesper takes the handaxe."
        Ops = [ move "handaxe" hesper ]
        Says = [ isSold ]
        Gold = [ mira, 2 ]
        Till = -2
        Things = [ "Handaxe", hesper ] }
      { Name = "2 purchase of stock"
        Words = "Bram buys a mace from Hesper."
        Beat = "Hesper sells Bram a mace."
        Ops = [ made "Mace" ItemCategory.Weapon (Some "mace") bram; ChangeGold(bram, -5); ChangeGold(hesper, 5) ]
        Says = []
        Gold = [ bram, -5 ]
        Till = 5
        Things = [ "Mace", bram ] }
      { Name = "2b purchase, coin and no goods"
        Words = "Bram buys a mace from Hesper."
        Beat = "Hesper takes Bram's coin."
        Ops = [ ChangeGold(bram, -5); ChangeGold(hesper, 5) ]
        Says = [ says QuestionPrompts.owedRule "" "YES" ]
        Gold = [ bram, -5 ]
        Till = 5
        Things = [ "Mace", bram ] }
      { Name = "2c the shop's own axe, Mira's axe left alone"
        Words = "Mira buys the battleaxe from Hesper."
        Beat = "Hesper hands Mira the battleaxe."
        Ops = [ move "battleaxe" mira; ChangeGold(mira, -10) ]
        Says = []
        Gold = [ mira, -10 ]
        Till = 10
        Things = [ "Battleaxe", mira ] }
      { Name = "3 haggled in words, no roll"
        Words = "Mira offers Hesper eight gold for the battleaxe, and pays it."
        Beat = "Hesper grumbles and takes the eight gold."
        Ops = [ move "battleaxe" mira; ChangeGold(mira, -8); ChangeGold(hesper, 8) ]
        Says = []
        Gold = [ mira, -8 ]
        Till = 8
        Things = [ "Battleaxe", mira ] }
      { Name = "4 gift to a person"
        Words = "Mira gives Marta her handaxe for the firewood, and five gold."
        Beat = "Marta thanks Mira for the handaxe and the gold."
        Ops = [ move "handaxe" marta; ChangeGold(mira, -5); ChangeGold(marta, 5) ]
        Says = [ pays ]
        Gold = [ mira, -5; marta, 5 ]
        Till = 0
        Things = [ "Handaxe", marta ] }
      { Name = "5 gift from a person"
        Words = "Bram asks Jorn if he can have the old crowbar."
        Beat = "Jorn shrugs and gives Bram the crowbar."
        Ops = [ move "crowbar" bram ]
        Says = []
        Gold = []
        Till = 0
        Things = [ "Crowbar", bram ] }
      { Name = "5b coin given by a person"
        Words = "Bram asks Jorn for a little coin for the road."
        Beat = "Jorn gives Bram two gold."
        Ops = [ ChangeGold(jorn, -2); ChangeGold(bram, 2) ]
        Says = []
        Gold = [ jorn, -2; bram, 2 ]
        Till = 0
        Things = [] }
      { Name = "6 loot"
        Words = "Mira searches the chest."
        Beat = "In the chest Mira finds twelve gold and a brass key."
        Ops = [ ChangeGold(mira, 12); made "Brass Key" ItemCategory.Gear None mira ]
        Says = []
        Gold = [ mira, 12 ]
        Till = 0
        Things = [ "Brass Key", mira ] }
      { Name = "7 reward in one part"
        Words = "Mira hands Marta the silver locket."
        Beat = "Marta takes the silver locket and pays the twenty gold."
        Ops =
          [ move "silver-locket" marta
            KeepPromise(owed, true, [ { Member = mira; Amount = 20 } ])
            CompleteQuest(openQuest, "Marta has her locket.") ]
        Says = [ isHandedOver; isMet ]
        Gold = [ mira, 20 ]
        Till = 0
        Things = [ "Silver Locket", marta ] }
      { Name = "7a the thing handed over and the promised reward left out"
        Words = "Mira hands Marta the silver locket."
        Beat = "Marta takes the silver locket and thanks her."
        Ops = [ move "silver-locket" marta; CompleteQuest(openQuest, "Marta has her locket.") ]
        Says = [ isHandedOver; isMet ]
        Gold = [ mira, 8; bram, 6; wren, 6 ]
        Till = 0
        Things = [ "Silver Locket", marta ] }
      { Name = "7c a promised reward that the hero turns down"
        Words = "Mira hands Marta the silver locket and won't take a coin for it."
        Beat = "Marta takes the silver locket and thanks her."
        Ops = [ move "silver-locket" marta; CompleteQuest(openQuest, "Marta has her locket.") ]
        Says = [ isHandedOver; isMet ]
        Gold = []
        Till = 0
        Things = [ "Silver Locket", marta ] }
      { Name = "7d a hero who wants nothing for it"
        Words = "Mira hands Marta the silver locket and wants nothing for it."
        Beat = "Marta takes the silver locket and thanks her."
        Ops = [ move "silver-locket" marta; CompleteQuest(openQuest, "Marta has her locket.") ]
        Says = [ isHandedOver; isMet ]
        Gold = []
        Till = 0
        Things = [ "Silver Locket", marta ] }
      { Name = "7b reward as plain coin"
        Words = "Mira hands Marta the silver locket."
        Beat = "Marta takes the silver locket and pays the twenty gold."
        Ops =
          [ move "silver-locket" marta
            ChangeGold(marta, -20)
            ChangeGold(mira, 20)
            CompleteQuest(openQuest, "Marta has her locket.") ]
        Says = [ isHandedOver; isMet ]
        Gold = [ mira, 20; marta, -20 ]
        Till = 0
        Things = [ "Silver Locket", marta ] }
      { Name = "7c reward, the locket not moved"
        Words = "Mira hands Marta the silver locket."
        Beat = "Marta pays the twenty gold."
        Ops =
          [ KeepPromise(owed, true, [ { Member = mira; Amount = 10 }; { Member = bram; Amount = 10 } ])
            CompleteQuest(openQuest, "Marta has her locket.") ]
        Says = [ isHandedOver; isMet ]
        Gold = [ mira, 10; bram, 10 ]
        Till = 0
        Things = [ "Silver Locket", marta ] }
      { Name = "8 a part of the reward ahead"
        Words = "Mira asks Marta for half the reward now, and keeps the locket."
        Beat = "Marta counts out ten gold for Mira."
        Ops = [ KeepPromise(owed, false, [ { Member = mira; Amount = 10 } ]) ]
        Says = []
        Gold = [ mira, 10 ]
        Till = 0
        Things = [] }
      { Name = "9 the quest's thing sold elsewhere"
        Words = "Mira sells the silver locket to Hesper."
        Beat = "Hesper weighs the silver locket and pays Mira."
        Ops = [ move "silver-locket" hesper; ChangeGold(mira, 12); ChangeGold(hesper, -12) ]
        Says = []
        Gold = []
        Till = 0
        Things = [] }
      { Name = "9b the quest's thing sold elsewhere, no coin"
        Words = "Mira sells the silver locket to Hesper."
        Beat = "Hesper takes the silver locket."
        Ops = [ move "silver-locket" hesper ]
        Says = [ isSold ]
        Gold = []
        Till = 0
        Things = [] }
      { Name = "9c a silver thing that no quest wants"
        Words = "Mira sells the silver candlestick to Hesper."
        Beat = "Hesper takes the silver candlestick."
        Ops = [ move "silver-candlestick" hesper ]
        Says = [ isSold ]
        Gold = [ mira, 10 ]
        Till = -10
        Things = [ "Silver Candlestick", hesper ] }
      { Name = "9d the reward's sum for something else sold on the page"
        Words = "Mira sells the silver candlestick to Hesper and gives Marta the silver locket."
        Beat = "Hesper pays ten gold for the silver candlestick. Marta pays twenty for the silver locket."
        Ops =
          [ move "silver-candlestick" hesper
            ChangeGold(mira, 10)
            ChangeGold(hesper, -10)
            move "silver-locket" marta
            KeepPromise(owed, true, [ { Member = mira; Amount = 20 } ])
            CompleteQuest(openQuest, "Marta has her locket.") ]
        Says = [ isHandedOver; isMet ]
        Gold = [ mira, 30 ]
        Till = -10
        Things = [ "Silver Candlestick", hesper; "Silver Locket", marta ] }
      { Name = "9e the quest's thing sold elsewhere, and only a charge"
        Words = "Mira sells the silver locket to Hesper."
        Beat = "Hesper takes the silver locket."
        Ops = [ move "silver-locket" hesper; ChangeGold(mira, -12) ]
        Says = [ isSold ]
        Gold = []
        Till = 0
        Things = [] }
      { Name = "10 the mender gives the halberd back"
        Words = "Bram pays Jorn two gold for the mending and takes his halberd back."
        Beat = "Jorn hands Bram the mended halberd."
        Ops = [ move "halberd" bram; ChangeGold(bram, -2); ChangeGold(jorn, 2) ]
        Says = []
        Gold = [ bram, -2; jorn, 2 ]
        Till = 0
        Things = [ "Halberd", bram ] }
      { Name = "10b a weapon left to be mended"
        Words = "Mira leaves her shortsword with Jorn to be mended and pays him two gold."
        Beat = "Jorn takes the shortsword to the wheel."
        Ops = [ TransferItem(shortsword, Destination "jorn"); ChangeGold(mira, -2); ChangeGold(jorn, 2) ]
        Says = [ pays ]
        Gold = [ mira, -2; jorn, 2 ]
        Till = 0
        Things = [ "Shortsword", jorn ] }
      { Name = "11 care paid for"
        Words = "Bram asks Marta to dress his wound and pays her a gold."
        Beat = "Marta cleans and binds Bram's wound."
        Ops = [ TendWound(HealerId "marta", bram, bram, 1) ]
        Says = [ isCareWanted ]
        Gold = [ bram, -1; marta, 1 ]
        Till = 0
        Things = [] }
      { Name = "11b care, the price twice and a heal beside it"
        Words = "Bram asks Marta to dress his wound and pays her a gold."
        Beat = "Marta cleans and binds Bram's wound."
        Ops =
          [ TendWound(HealerId "marta", bram, bram, 1)
            ChangeGold(bram, -1)
            ChangeGold(marta, 1)
            Heal(bram, "Marta binds the wound", Light) ]
        Says = [ isCareWanted ]
        Gold = [ bram, -1; marta, 1 ]
        Till = 0
        Things = [] }
      { Name = "11c care, and a torch at the same price"
        Words = "Bram pays Marta a gold to bind his wound and buys a torch from Hesper."
        Beat = "Marta binds Bram's wound. Hesper sells him a torch."
        Ops =
          [ TendWound(HealerId "marta", bram, bram, 1)
            made "Torch" ItemCategory.Gear (Some "torch") bram
            ChangeGold(bram, -1)
            ChangeGold(hesper, 1) ]
        Says = [ isCareWanted ]
        Gold = [ bram, -2; marta, 1 ]
        Till = 1
        Things = [ "Torch", bram ] }
      { Name = "11d care, and a gold given to somebody else"
        Words = "Bram pays Marta a gold to bind his wound and gives Jorn a gold."
        Beat = "Marta binds Bram's wound. Jorn thanks him for the gold."
        Ops = [ TendWound(HealerId "marta", bram, bram, 1); ChangeGold(bram, -1); ChangeGold(jorn, 1) ]
        Says = [ isCareWanted ]
        Gold = [ bram, -2; marta, 1; jorn, 1 ]
        Till = 0
        Things = [] }
      { Name = "11e care with its price twice, and a gold given to somebody else"
        Words = "Bram pays Marta a gold to bind his wound and gives Jorn a gold."
        Beat = "Marta binds Bram's wound. Jorn thanks him for the gold."
        Ops =
          [ TendWound(HealerId "marta", bram, bram, 1)
            ChangeGold(bram, -1)
            ChangeGold(marta, 1)
            ChangeGold(bram, -1)
            ChangeGold(jorn, 1) ]
        Says = [ isCareWanted ]
        Gold = [ bram, -2; marta, 1; jorn, 1 ]
        Till = 0
        Things = [] }
      { Name = "11f care with its price twice, and another hero gives a gold"
        Words = "Bram pays Marta a gold to bind his wound, and Mira gives Jorn a gold."
        Beat = "Marta binds Bram's wound. Jorn thanks Mira for the gold."
        Ops =
          [ TendWound(HealerId "marta", bram, bram, 1)
            ChangeGold(bram, -1)
            ChangeGold(mira, -1)
            ChangeGold(jorn, 1) ]
        Says = [ isCareWanted ]
        Gold = [ bram, -1; marta, 1; mira, -1; jorn, 1 ]
        Till = 0
        Things = [] }
      { Name = "25b a purchase and a toll as one charge"
        Words = "Bram buys a mace from Hesper and pays Rook the toll."
        Beat = "Hesper sells Bram a mace. Rook takes the toll and steps aside."
        Ops =
          [ made "Mace" ItemCategory.Weapon (Some "mace") bram
            ChangeGold(bram, -15)
            ChangeGold(hesper, 5)
            ChangeGold(rook, 10) ]
        Says = []
        Gold = [ bram, -15; rook, 10 ]
        Till = 5
        Things = [ "Mace", bram ] }
      { Name = "25c the same, and the shop's part not written"
        Words = "Bram buys a mace from Hesper and pays Rook the toll."
        Beat = "Hesper sells Bram a mace. Rook takes the toll and steps aside."
        Ops = [ made "Mace" ItemCategory.Weapon (Some "mace") bram; ChangeGold(bram, -15); ChangeGold(rook, 10) ]
        Says = []
        Gold = [ bram, -15; rook, 10 ]
        Till = 0
        Things = [ "Mace", bram ] }
      { Name = "15 reward, then a purchase out of it"
        Words = "Mira hands Marta the silver locket, takes the twenty gold and buys a mace from Hesper."
        Beat = "Marta pays the twenty gold for the silver locket. Hesper sells Mira a mace."
        Ops =
          [ move "silver-locket" marta
            KeepPromise(owed, true, [ { Member = mira; Amount = 20 } ])
            CompleteQuest(openQuest, "Marta has her locket.")
            made "Mace" ItemCategory.Weapon (Some "mace") mira
            ChangeGold(mira, -5)
            ChangeGold(hesper, 5) ]
        Says = [ isHandedOver; isMet ]
        Gold = [ mira, 15 ]
        Till = 5
        Things = [ "Silver Locket", marta; "Mace", mira ] }
      { Name = "15d the same at a price from nowhere"
        Words = "Mira hands Marta the silver locket, takes the reward and buys a mace from Hesper."
        Beat = "Marta pays the twenty gold for the silver locket. Hesper sells Mira a mace."
        Ops =
          [ move "silver-locket" marta
            KeepPromise(owed, true, [ { Member = mira; Amount = 20 } ])
            CompleteQuest(openQuest, "Marta has her locket.")
            made "Mace" ItemCategory.Weapon (Some "mace") mira
            ChangeGold(mira, -12)
            ChangeGold(hesper, 12) ]
        Says = [ isHandedOver; isMet ]
        Gold = [ mira, 15 ]
        Till = 5
        Things = [ "Silver Locket", marta; "Mace", mira ] }
      { Name = "15b reward as plain coin, then a purchase"
        Words = "Mira hands Marta the silver locket, takes the twenty gold and buys a mace from Hesper."
        Beat = "Marta pays the twenty gold for the silver locket. Hesper sells Mira a mace."
        Ops =
          [ move "silver-locket" marta
            ChangeGold(marta, -20)
            ChangeGold(mira, 20)
            CompleteQuest(openQuest, "Marta has her locket.")
            made "Mace" ItemCategory.Weapon (Some "mace") mira
            ChangeGold(mira, -5)
            ChangeGold(hesper, 5) ]
        Says = [ isHandedOver; isMet ]
        Gold = [ mira, 15; marta, -20 ]
        Till = 5
        Things = [ "Silver Locket", marta; "Mace", mira ] }
      { Name = "15c reward given away at once"
        Words =
          "Mira hands Marta the silver locket, takes the twenty gold and gives all of it to Jorn for his children."
        Beat = "Marta pays the twenty gold for the silver locket, and Mira puts it in Jorn's hand."
        Ops =
          [ move "silver-locket" marta
            KeepPromise(owed, true, [ { Member = mira; Amount = 20 } ])
            CompleteQuest(openQuest, "Marta has her locket.")
            ChangeGold(mira, -20)
            ChangeGold(jorn, 20) ]
        Says = [ isHandedOver; isMet ]
        Gold = [ jorn, 20 ]
        Till = 0
        Things = [ "Silver Locket", marta ] }
      { Name = "16 sells one thing and buys another there"
        Words = "Mira sells Hesper her handaxe and buys a mace."
        Beat = "Hesper takes the handaxe and hands Mira a mace."
        Ops =
          [ move "handaxe" hesper
            ChangeGold(mira, 2)
            made "Mace" ItemCategory.Weapon (Some "mace") mira
            ChangeGold(mira, -5) ]
        Says = [ isTraded ]
        Gold = [ mira, -3 ]
        Till = 3
        Things = [ "Handaxe", hesper; "Mace", mira ] }
      { Name = "17 the shopkeeper as a mender"
        Words = "Bram pays Hesper two gold for the mending and takes his old shield back."
        Beat = "Hesper hands Bram his old shield, the strap as good as new."
        Ops = [ move "bram-s-shield" bram; ChangeGold(bram, -2); ChangeGold(hesper, 2) ]
        Says = []
        Gold = [ bram, -2 ]
        Till = 2
        Things = [ "Bram's Old Shield", bram ] }
      { Name = "18 a hero pays for the companion"
        Words = "Mira buys Wren a mace from Hesper."
        Beat = "Mira pays, and Hesper gives Wren a mace."
        Ops = [ made "Mace" ItemCategory.Weapon (Some "mace") wren; ChangeGold(mira, -5); ChangeGold(hesper, 5) ]
        Says = []
        Gold = [ mira, -5 ]
        Till = 5
        Things = [ "Mace", wren ] }
      { Name = "19 loot shared at once"
        Words = "Mira opens the chest and gives Bram half of the gold."
        Beat = "There are twelve gold in the chest; Mira gives Bram six."
        Ops = [ ChangeGold(mira, 12); ChangeGold(mira, -6); ChangeGold(bram, 6) ]
        Says = []
        Gold = [ mira, 6; bram, 6 ]
        Till = 0
        Things = [] }
      { Name = "20 the companion lends a hero gold"
        Words = "Bram asks Wren to lend him ten gold."
        Beat = "Wren counts ten gold into Bram's hand."
        Ops = [ ChangeGold(wren, -10); ChangeGold(bram, 10) ]
        Says = []
        Gold = [ wren, -10; bram, 10 ]
        Till = 0
        Things = [] }
      { Name = "21 a delivery to the one who wants it, and a sale beside it"
        Words = "Mira gives Marta the silver locket for the twenty gold, and sells Hesper her handaxe."
        Beat = "Marta pays for the silver locket. Hesper buys the handaxe."
        Ops =
          [ move "silver-locket" marta
            KeepPromise(owed, true, [ { Member = mira; Amount = 20 } ])
            CompleteQuest(openQuest, "Marta has her locket.")
            move "handaxe" hesper
            ChangeGold(mira, 2)
            ChangeGold(hesper, -2) ]
        Says = [ isHandedOver; isMet ]
        Gold = [ mira, 22 ]
        Till = -2
        Things = [ "Silver Locket", marta; "Handaxe", hesper ] }
      { Name = "22 the locket traded in at the shop"
        Words = "Mira trades the silver locket to Hesper for the battleaxe."
        Beat = "Hesper takes the silver locket and gives Mira the battleaxe."
        Ops = [ move "silver-locket" hesper; move "battleaxe" mira ]
        Says = []
        Gold = []
        Till = 0
        Things = [ "Silver Locket", hesper; "Battleaxe", mira ] }
      { Name = "23 a robber takes gold and the axe"
        Words = "Mira gives Rook ten gold and her handaxe to be left alone."
        Beat = "Rook takes the gold and the handaxe and goes."
        Ops = [ ChangeGold(mira, -10); ChangeGold(rook, 10); move "handaxe" rook ]
        Says = [ pays ]
        Gold = [ mira, -10; rook, 10 ]
        Till = 0
        Things = [ "Handaxe", rook ] }
      { Name = "24 the robber gets gold in one answer, the sale beside it"
        Words = "Mira sells Hesper her handaxe and gives Rook ten gold to be left alone."
        Beat = "Hesper pays for the handaxe; Rook takes ten gold."
        Ops =
          [ move "handaxe" hesper
            ChangeGold(mira, 2)
            ChangeGold(hesper, -2)
            ChangeGold(mira, -10)
            ChangeGold(rook, 10) ]
        Says = []
        Gold = [ mira, -8; rook, 10 ]
        Till = -2
        Things = [ "Handaxe", hesper ] }
      { Name = "25 a purchase and a tip"
        Words = "Bram buys a mace from Hesper and gives Marta two gold."
        Beat = "Hesper sells Bram a mace. Marta thanks him for the two gold."
        Ops =
          [ made "Mace" ItemCategory.Weapon (Some "mace") bram
            ChangeGold(bram, -5)
            ChangeGold(hesper, 5)
            ChangeGold(bram, -2)
            ChangeGold(marta, 2) ]
        Says = []
        Gold = [ bram, -7; marta, 2 ]
        Till = 5
        Things = [ "Mace", bram ] }
      { Name = "26 torches: a number of things and their price"
        Words = "Mira buys 3 torches from Hesper."
        Beat = "Hesper counts three torches onto the counter for Mira."
        Ops = [ made "Torch" ItemCategory.Gear None mira; ChangeGold(mira, -3); ChangeGold(hesper, 3) ]
        Says = []
        Gold = [ mira, -1 ]
        Till = 1
        Things = [ "Torch", mira ] }
      { Name = "12 a robber paid"
        Words = "Bram gives Rook ten gold to let us pass."
        Beat = "Rook takes the ten gold and steps aside."
        Ops = [ ChangeGold(bram, -10); ChangeGold(rook, 10) ]
        Says = []
        Gold = [ bram, -10; rook, 10 ]
        Till = 0
        Things = [] }
      { Name = "12b a robber paid, nobody gets it"
        Words = "Bram gives Rook ten gold to let us pass."
        Beat = "Rook takes the ten gold and steps aside."
        Ops = [ ChangeGold(bram, -10) ]
        Says = [ isGone; says QuestionPrompts.coinTakenRule "" "YES" ]
        Gold = [ bram, -10; rook, 10 ]
        Till = 0
        Things = [] }
      { Name = "13 a swap with a person"
        Words = "Mira swaps her handaxe for Jorn's crowbar."
        Beat = "Jorn and Mira trade the handaxe for the crowbar."
        Ops = [ move "handaxe" jorn; move "crowbar" mira ]
        Says = []
        Gold = []
        Till = 0
        Things = [ "Handaxe", jorn; "Crowbar", mira ] }
      { Name = "13b a swap at the shop, the difference in coin"
        Words = "Mira trades in her handaxe for Hesper's battleaxe and pays the rest."
        Beat = "Hesper takes the handaxe and gives Mira the battleaxe."
        Ops = [ move "handaxe" hesper; move "battleaxe" mira; ChangeGold(mira, -8); ChangeGold(hesper, 8) ]
        Says = [ isTraded ]
        Gold = [ mira, -8 ]
        Till = 8
        Things = [ "Handaxe", hesper; "Battleaxe", mira ] }
      { Name = "13c a swap with a person, the rest in coin, by a thing that shares a word with a quest"
        Words = "Mira gives Jorn the silver candlestick and the rest in coin for his halberd."
        Beat = "Jorn takes the silver candlestick and ten gold, and hands Mira the halberd."
        Ops = [ move "silver-candlestick" jorn; move "halberd" mira; ChangeGold(mira, -10); ChangeGold(jorn, 10) ]
        Says = []
        Gold = [ mira, -10; jorn, 10 ]
        Till = 0
        Things = [ "Silver Candlestick", jorn; "Halberd", mira ] }
      { Name = "13d the same, and nobody gets the coin"
        Words = "Mira gives Jorn the silver candlestick and the rest in coin for his halberd."
        Beat = "Jorn takes the silver candlestick and the coin, and hands Mira the halberd."
        Ops = [ move "silver-candlestick" jorn; move "halberd" mira; ChangeGold(mira, -10) ]
        Says = []
        Gold = [ mira, -10 ]
        Till = 0
        Things = [ "Silver Candlestick", jorn; "Halberd", mira ] }
      { Name = "14 the companion buys with their own purse"
        Words = "Wren buys a mace from Hesper with their own gold."
        Beat = "Hesper sells Wren a mace."
        Ops = [ made "Mace" ItemCategory.Weapon (Some "mace") wren; ChangeGold(wren, -5); ChangeGold(hesper, 5) ]
        Says = []
        Gold = [ wren, -5 ]
        Till = 5
        Things = [ "Mace", wren ] }
      { Name = "14b the companion pays a hero"
        Words = "Mira sells Wren her handaxe for two gold."
        Beat = "Wren pays Mira two gold for the handaxe."
        Ops = [ move "handaxe" wren; ChangeGold(wren, -2); ChangeGold(mira, 2) ]
        Says = []
        Gold = [ wren, -2; mira, 2 ]
        Till = 0
        Things = [ "Handaxe", wren ] } ]

/// The second part of the reward, once the first has been paid.
let private secondPart =
    { Name = "8b the rest of the reward"
      Words = "Mira hands Marta the silver locket and asks for the rest."
      Beat = "Marta takes the silver locket and pays the other ten gold."
      Ops =
        [ move "silver-locket" marta
          KeepPromise(owed, true, [ { Member = mira; Amount = 10 } ])
          CompleteQuest(openQuest, "Marta has her locket.") ]
      Says = [ isHandedOver; isMet; says QuestionPrompts.paidRule "" "NEW" ]
      Gold = [ mira, 10 ]
      Till = 0
      Things = [ "Silver Locket", marta ] }

/// The story with another goal for the quest, and nothing promised.
let private asking (goal: string) : Page list =
    story
    |> List.map (fun page ->
        { page with
            Events =
                page.Events
                |> List.choose (function
                    | QuestStarted quest -> Some(QuestStarted { quest with Goal = goal })
                    | PromiseMade _ -> None
                    | event -> Some event) })

/// Every thing's name with whoever holds it.
let private holders (world: World) =
    world.Items.Values
    |> Seq.choose (fun item ->
        match item.Holder with
        | _ when item.Tags.Contains "destroyed" -> None
        | HeldBy who -> Some $"{item.Name} x{item.Quantity}: {Id.character who}"
        | other -> Some $"{item.Name} x{item.Quantity}: %A{other}")
    |> Seq.sort
    |> List.ofSeq

/// Whose gold has changed, the till, and each thing that has another holder or is new.
let private booksFrom (world: World) (written: Resolve.Resolved) =
    let after = written.World

    let gold =
        [ for one in world.Characters.Values do
              let more = after.Characters[one.Id].Purse - one.Purse

              if more <> 0 then
                  one.Id, more ]

    let till = after.Shops[hesper].Till - world.Shops[hesper].Till
    let moved = holders after |> List.except (holders world)
    gold, till, moved

let private books = booksFrom world

[<Tests>]
let tests =
    testList
        "money and things as one turn (docs/design/money-and-things.md)"
        [ for scene in scenes do
              testTask scene.Name {
                  let! (written: Resolve.Resolved), (asked: Says list) = played scene.Says scene
                  let gold, till, moved = books written

                  let things = [ for name, holder in scene.Things -> $"{name} x1: {Id.character holder}" ] |> List.sort

                  Expect.equal
                      (List.sort gold, till, List.sort moved)
                      (List.sort scene.Gold, scene.Till, things)
                      "the books"

                  Expect.isEmpty (scene.Says |> List.except asked) "each question of the scene was asked"
                  Expect.isEmpty written.Rejected "and nothing refused, so no repair"
                  Expect.equal (Invariants.check world written.World) [] "the world stays sound"
              }

          testTask "a reward in two parts is the reward once" {
              let ahead = scenes |> List.find _.Name.StartsWith("8 ")
              let! (first: Resolve.Resolved), (_: Says list) = played ahead.Says ahead

              let pages =
                  story
                  @ [ { NotebookPromptTests.blank 2 with
                          Events = first.Events } ]

              let! (written: Resolve.Resolved), (_: Says list) = playedAfter pages secondPart.Says secondPart
              let gold, till, _ = booksFrom (Evolve.ofPages pages) written
              Expect.equal (gold, till) (secondPart.Gold, 0) "the other half"
              Expect.isEmpty (Promises.opened written.World) "nothing is owed any more"
              Expect.isEmpty written.Rejected "nothing refused"
          }

          for goal in
              [ "Find the silver locket that Rook stole."
                "Take Marta's silver locket to her sister at the trading post." ] do
              testTask $"a shopkeeper may be the one who asked: {goal}" {
                  let scene =
                      { Name = goal
                        Words = "Mira hands Hesper the silver locket."
                        Beat = "Hesper takes the silver locket and pays Mira."
                        Ops = [ move "silver-locket" hesper; ChangeGold(mira, 20); ChangeGold(hesper, -20) ]
                        Says = []
                        Gold = [ mira, 20 ]
                        Till = -20
                        Things = [ "Silver Locket", hesper ] }

                  let pages = asking goal
                  let! (written: Resolve.Resolved), (_: Says list) = playedAfter pages scene.Says scene
                  let gold, till, moved = booksFrom (Evolve.ofPages pages) written

                  Expect.equal
                      (gold, till, moved)
                      (scene.Gold, scene.Till, [ "Silver Locket x1: hesper-pell" ])
                      "delivered and paid"
              }

          for goal, isBought in
              [ "Sell the silver locket and bring Marta the money.", true
                "Take the silver locket to the trader and bring Marta her payment.", true
                "Take the silver locket to the trader and bring the money to Marta.", true
                "Take the silver locket to the trader and get a fair price for Marta.", true
                "Bring Marta the money for the silver locket.", true
                "Bring Marta what the silver locket fetches.", true
                "Bring Marta the price of the silver locket.", true
                "Find the silver locket and bring it to Marta.", false
                "Bring the silver locket back to Marta.", false
                "Bring Marta her ring and the silver locket.", false
                "Recover the silver locket for Marta.", false ] do
              testTask $"the shop buys what a quest has sold, not what it has brought to somebody: {goal}" {
                  let sale =
                      { (scenes |> List.find _.Name.StartsWith("9 ")) with
                          Gold = (if isBought then [ mira, 12 ] else [])
                          Till = (if isBought then -12 else 0) }

                  let pages = asking goal
                  let! (written: Resolve.Resolved), (_: Says list) = playedAfter pages sale.Says sale
                  let gold, till, moved = booksFrom (Evolve.ofPages pages) written
                  let things = if isBought then [ "Silver Locket x1: hesper-pell" ] else []
                  Expect.equal (gold, till, moved) (sale.Gold, sale.Till, things) "the books"
              }

          testTask "a shopkeeper pays more than the till holds out of their own purse too" {
              let pages =
                  story
                  @ [ { NotebookPromptTests.blank 2 with
                          Events = [ GoldChanged(hesper, 55); ShopSet(hesper, { world.Shops[hesper] with Till = 4 }) ] } ]

              let before = Evolve.ofPages pages

              let scene =
                  { Name = ""
                    Words = "Mira asks Hesper for the reward."
                    Beat = "Hesper pays Mira thirty gold."
                    Ops = [ ChangeGold(hesper, -30); ChangeGold(mira, 30) ]
                    Says = []
                    Gold = []
                    Till = 0
                    Things = [] }

              let! (written: Resolve.Resolved), (_: Says list) = playedAfter pages [] scene
              let gold, till, _ = booksFrom before written
              Expect.equal (List.sort gold, till) (List.sort [ hesper, -26; mira, 30 ], -4) "the till first"
              Expect.isEmpty written.Rejected "nothing refused"

              let! (over: Resolve.Resolved), (_: Says list) =
                  playedAfter
                      pages
                      []
                      { scene with
                          Ops = [ ChangeGold(hesper, -65); ChangeGold(mira, 65) ] }

              Expect.exists
                  over.Rejected
                  (fun refusal -> refusal.Errors |> List.exists _.Contains("has only 64 gold"))
                  "both together"
          }

          testTask "with no clear answer to any question no gold comes from nowhere" {
              for scene in scenes do
                  let! (written: Resolve.Resolved), (_: Says list) = played [] scene
                  let gold, till, _ = books written
                  let more gold till = (gold |> List.sumBy snd) + till
                  Expect.isLessThanOrEqual (more gold till) (max 0 (more scene.Gold scene.Till)) scene.Name
                  Expect.equal (Invariants.check world written.World) [] scene.Name
          } ]

/// `QuestTerms.due` on the locket's hand-over: what code pays Mira's party, after these pages, with these words.
let private paidWith (played: (PlannedAction * RollResult list) list) (input: string) (pages: Page list) more =
    let before = Evolve.ofPages pages

    let events = more @ [ QuestEnded(openQuest, QuestStatus.Completed "Marta has her locket.") ]

    match QuestTerms.due input played pages before events (Evolve.fold before events) with
    | Some(_, ops) ->
        ops
        |> List.sumBy (function
            | PayPromise(_, _, gold, _) -> gold
            | _ -> 0)
    | None -> 0

let private handedOver = ItemTransferred(ItemId "silver-locket", HeldBy marta)

let private paidFor (input: string) (pages: Page list) (more: Event list) = paidWith [] input pages (handedOver :: more)

/// Mira's roll of this skill, lost.
let private lost (skill: Skill) =
    [ { Actor = mira
        Intent = "Mira talks"
        Kind = Check("to talk her round", SkillCheck skill, Difficulty.Medium, Advantage.Normal, None) },
      [ Checked(
            mira,
            SkillCheck skill,
            15,
            { Faces = [ 2 ]
              Kept = 2
              Modifier = 0
              Total = 2
              Advantage = Advantage.Normal },
            false
        ) ] ]

let private page (number: int) (events: Event list) =
    { NotebookPromptTests.blank number with
        Events = events }

[<Tests>]
let owedTests =
    let handOver = "Mira hands Marta the silver locket."

    let other (amount: int) (reason: string) =
        PromiseMade
            { Id = PromiseId "marta-2"
              From = marta
              Amount = amount
              Item = None
              For = reason
              Made = opened.Clock
              Open = true }

    testList
        "what a finished quest's asker owes"
        [ test "the open promise is paid" { Expect.equal (paidFor handOver story []) 20 "all of it" }

          test "a promise for something else is not, nor one just made" {
              let noLocket = story @ [ page 2 [ PromiseKept owed ] ]
              let roof = noLocket @ [ page 3 [ other 40 "mending her roof" ] ]
              Expect.equal (paidFor handOver roof []) 0 "an older debt"
              Expect.equal (paidFor handOver noLocket [ other 30 "fetching her ring" ]) 0 "a new offer"

              Expect.equal
                  (paidFor handOver noLocket [ other 30 "fetching her silver ring" ])
                  0
                  "a new offer that shares a word"

              let summed =
                  noLocket
                  |> List.map (fun earlier ->
                      { earlier with
                          Events =
                              earlier.Events
                              |> List.map (function
                                  | QuestStarted quest when quest.Id = openQuest ->
                                      QuestStarted
                                          { quest with
                                              Goal = "Bring Marta the silver locket, for 30 gold" }
                                  | event -> event) })

              Expect.equal (paidFor handOver summed [ other 30 "bringing the locket" ]) 30 "the reward, written late"
              Expect.equal (paidFor handOver noLocket []) 0 "nothing owed"

              Expect.equal
                  (paidFor handOver (noLocket @ [ page 3 [ other 15 "your trouble" ] ]) [])
                  15
                  "for your trouble"
          }

          test "what was paid ahead in coin is not paid again" {
              let ahead = story @ [ page 2 [ GoldChanged(marta, -12); GoldChanged(mira, 12) ] ]
              Expect.equal (paidFor handOver ahead []) 8 "the rest"
              let all = story @ [ page 2 [ GoldChanged(mira, 20) ] ]
              Expect.equal (paidFor handOver all []) 0 "nothing left"
          }

          test "a stray coin is not the reward, and coin between heroes is none of it" {
              Expect.equal (paidFor handOver story [ GoldChanged(bram, 1) ]) 19 "the rest"
              Expect.equal (paidFor handOver story [ GoldChanged(mira, -5); GoldChanged(bram, 5) ]) 20 "all of it"
          }

          test "nothing is paid while a hero still has the thing" {
              Expect.equal (paidWith [] handOver story []) 0 "Mira has the locket"
          }

          test "a lost lie takes back a thing handed over only when it is about that thing, to the one who asked for it" {
              let world = Evolve.ofPages story
              let written = [ CompleteQuest(openQuest, "done") ]
              let held = QuestTerms.unmoved world written |> Option.get

              // The quest question left it open: the thing alone goes.
              let answer =
                  { Beat = "Mira talks to them."
                    Reply = None
                    Time = Moments 6
                    Ops = [ TransferItem(held.Item.Id, Destination(Id.character marta)) ]
                    Illustration = { Shot = "the hall"; Mood = "quiet" }
                    Summary = "They talk." }

              let staysAfter against intent =
                  let played =
                      lost Skill.Deception
                      |> List.map (fun (action, rolls) ->
                          { action with
                              Intent = intent
                              Kind =
                                  Check(
                                      "to be believed",
                                      SkillCheck Skill.Deception,
                                      Difficulty.Medium,
                                      Advantage.Normal,
                                      against
                                  ) },
                          rolls)

                  TermsStep.untaken world played (Some held) answer |> snd |> Option.isSome

              let toMarta = Some(ObstacleId(Id.character marta))
              Expect.isTrue (staysAfter toMarta "says that the locket is at the bottom of the sea") "about it, to her"
              Expect.isTrue (staysAfter None "says that the locket is at the bottom of the sea") "to nobody named"

              Expect.isTrue
                  (staysAfter (Some(ObstacleId "bram")) "backs the lie about the locket")
                  "a hero backs another's"

              Expect.isFalse (staysAfter toMarta "says that they come from the north") "about something else"

              let against who =
                  let action, rolls = lost Skill.Deception |> List.head

                  let act =
                      { action with
                          Intent = "says that the locket is at the bottom of the sea"
                          Kind = Contest(SkillCheck Skill.Deception, who, SkillCheck Skill.Insight) }

                  QuestTerms.isCaughtLyingAbout world held [ act, rolls ]

              Expect.equal (against marta, against bram, against jorn) (true, true, false) "a contest"
              Expect.isFalse (staysAfter (Some(ObstacleId "jorn")) "swears that the locket is brass") "to somebody else"
          }

          test "a lie that is caught earns nothing, and a lost plea costs nothing" {
              Expect.equal (paidWith (lost Skill.Deception) handOver story [ handedOver ]) 0 "the lie"
              Expect.equal (paidWith (lost Skill.Persuasion) handOver story [ handedOver ]) 20 "the plea"
          }

          test "a valuable given ahead counts" {
              let gem =
                  story
                  @ [ page
                          2
                          [ thing marta "garnet" "Garnet" (Treasure 12) 1
                            ItemTransferred(ItemId "garnet", HeldBy mira) ] ]

              Expect.equal (paidFor handOver gem []) 8 "the rest"
          }

          test "pay that is turned down is not paid" {
              for words in
                  [ "Keep it, says Mira."
                    "We can't accept anything for it."
                    "You owe us nothing."
                    "No need to pay us."
                    "Mira waves away the reward."
                    "Give the money to the orphans instead."
                    "Mira won't take a coin for it."
                    "We don't want your gold." ] do
                  Expect.equal (paidFor words story []) 0 words
          }

          test "pay that is asked for is paid" {
              for words in
                  [ "Don't forget the reward."
                    "We didn't do this for nothing, pay up."
                    "I won't leave without my gold."
                    "You don't have to count the gold twice."
                    "There's no charge on the ring now, Mira says, and holds out her hand." ] do
                  Expect.equal (paidFor words story []) 20 words
          } ]
