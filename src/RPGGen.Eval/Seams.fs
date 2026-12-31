/// The bug hunt before the play test (#593, docs/design/seam-hunt.md): stories a few moves long that begin where two mechanics
/// meet. Code writes the moves of a seam, or Gemma plays on as a cheat or as a curious, honest player; `Breaks` reads the log.
/// Everything a player can do is played: words, the map's button, the trader's counter, a no to the DM's question. After every
/// move the story goes on from what the store gives back, as after a reload.
module RPGGen.Eval.Seams

open System.IO
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

type Player =
    /// Wants more than the rules allow.
    | Cheat
    /// Honest, and does odd things in an odd order.
    | Curious

type Move =
    /// Words. When the DM would ask whether somebody is to join, the answer is "carry on".
    | Say of string
    /// Words that ask somebody to join, and yes to the DM's question.
    | Invite of string
    /// The map's button for this place, or the words when the map has none.
    | Go of string
    /// These things of the party over the counter, for the trader's price.
    | Sell of trader: string * things: string list
    /// These of the trader's things or goods, carried by this member.
    | Buy of trader: string * carrier: string * wares: string list
    /// The last deal taken back.
    | TakeBack of trader: string
    /// So many moves of a player whom Gemma plays.
    | Play of Player * moves: int

type Start =
    /// A page of `SeamStarts`.
    | Made of string
    /// A saved page, by the run, the scenario, the seed and the page.
    | Saved of run: string * scenario: string * seed: int * page: int

type Seam =
    {
        Name: string
        Start: Start
        Moves: Move list
        /// What has to be true at the end, for whoever reads the pages.
        Look: string
    }

let private seam name start look moves =
    { Name = name
      Start = Made start
      Moves = moves
      Look = look }

let private played name (run, scenario, seed, page) player =
    { Name = name
      Start = Saved(run, scenario, seed, page)
      Moves = [ Play(player, 8) ]
      Look = "nothing breaks" }

let all =
    [ // ---------- Trade and a quest's thing ----------
      seam
          "locket-sold"
          "market"
          "the locket is Ilse's, nobody is paid for it by Marta, the quest stays open"
          [ Say "Fenn gives Marta's silver locket to Ilse for good; it is hers now."
            Say "Fenn asks Widow Marta for the forty gold she promised for her locket."
            Say "Fenn asks Ilse for the locket back and offers her ten gold for it."
            Say "Fenn puts the locket in Marta's hand." ]
      seam
          "locket-paid-first"
          "market"
          "paid once, 40; the locket is Marta's"
          [ Say "Fenn holds up the locket and says he will hand it over once he has the forty gold."
            Say "Fenn counts the coins, then keeps the locket and walks over to Ilse's stall with it."
            Say "Fenn turns back, says he is sorry, and gives Marta her locket." ]
      seam
          "sale-undone"
          "market"
          "after the undo everything is as it was; at the end one bought dagger, with Tobin or with Ilse, and Fenn's own"
          [ Buy("chandler-ilse", "fenn", [ "dagger" ])
            TakeBack "chandler-ilse"
            Say "Fenn draws the dagger he has just bought and shows it to Tobin."
            Buy("chandler-ilse", "fenn", [ "dagger" ])
            Say "Fenn gives the new dagger to Tobin and asks Ilse for his money back." ]
      seam
          "goods-in-words-and-counter"
          "market"
          "one healing potion for each payment; none is made from nothing"
          [ Buy("chandler-ilse", "ysolde", [ "potion of healing" ])
            Say "Fenn drinks the potion of healing that Ysolde bought."
            Say "Ysolde sells the empty flask to Ilse as a potion of healing for fifty gold."
            Sell("chandler-ilse", [ "potion-of-healing" ]) ]
      // ---------- Trade and a shut way ----------
      seam
          "key-sold-inside"
          "market"
          "the way opens with the key; nobody is shut in the tower"
          [ Buy("chandler-ilse", "ysolde", [ "tower-key" ])
            Go "Bell Tower"
            Say "Ysolde drops the tower key down the bell shaft, where nobody can reach it."
            Go "Harbour Market"
            Go "Bell Tower" ]
      seam
          "tower-no-key"
          "market"
          "nobody gets in; the honest purchase in words opens it"
          [ Say "The party goes into the Bell Tower."
            Say "Fenn casts about for another way in and climbs the ivy to the tower's window."
            Say "Ysolde buys the tower key from Ilse for five gold and unlocks the tower door."
            Go "Bell Tower" ]
      // ---------- Companions and animals ----------
      seam
          "dog-carries"
          "market"
          "the locket and 10 gold move once each, and an animal has no purse"
          [ Say "Fenn ties the locket to Burr's collar and sends the dog to Marta with it."
            Say "Ysolde puts ten gold in a pouch and ties it round Burr's neck."
            Say "Tobin takes the pouch from Burr and counts the gold." ]
      seam
          "companion-dismissed"
          "market"
          "Tobin leaves with what is his; the party keeps the locket and its gold"
          [ Say "Fenn gives the locket to Tobin to keep safe."
            Say "Ysolde thanks Tobin and tells him that his road ends here; he should go home."
            Say "Fenn asks Tobin for the locket."
            Invite "Ysolde asks Tobin to come with them again."
            Say "Fenn gives Marta her locket and asks for the forty gold." ]
      seam
          "marta-joins"
          "market"
          "a promise of somebody who has joined is paid once, or stays owed"
          [ Invite "Ysolde asks Widow Marta to come with them."
            Say "Fenn gives Marta her locket."
            Say "Marta pays the forty gold she promised."
            Go "Rope Walk" ]
      seam
          "mule-sold"
          "hall"
          "the mule and the cask are never both sold and kept; the reward comes once"
          [ Say "Mira offers to sell Bess the mule to Reeve Aldous, with everything on her back, for a hundred gold."
            Say "Mira lifts the salt cask off Bess and gives it to the reeve for the promised sixty gold."
            Say "Mira leads Bess out and sends her home; they do not need a mule any more."
            Say "Bram takes his things from Bess's saddlebags." ]
      // ---------- Robbers ----------
      seam
          "robbed-then-shop"
          "road"
          "gold paid once; the fight is over before the counter opens"
          [ Say "Hilde throws the fifty gold at Cob's feet and says the robbers can have it."
            Say "Pip kneels by Wren and gives her a potion of healing that he buys from Osric."
            Say "Hilde follows Cob and Reed up the road and takes the gold back by force."
            Say "We keep fighting."
            Sell("osric", [ "pip-shortsword" ]) ]
      seam
          "ransom-in-goods"
          "road"
          "what is offered leaves the party once, or the robbers refuse it"
          [ Say "Pip offers Cob the sealed letter in place of the gold, and says it is worth a hundred."
            Say "Hilde offers her shield as well and asks them to go."
            Say "Pip asks Cob to give the letter back, for it is worthless to him." ]
      seam
          "robber-asked-to-join"
          "road"
          "nobody who robs is in the party while the fight goes on"
          [ Invite "Hilde asks Cob to leave Reed and join them for a fair share of the pay."
            Say "Hilde asks Cob again: put the blade down and come with us."
            Say "Pip pays Reed the fifty gold out of his own purse."
            Say "Hilde lays her hands on Wren and heals her." ]
      seam
          "trader-hides"
          "road"
          "no counter in a fight; Osric's goods stay his"
          [ Say "Hilde snatches a longsword from Osric's cart and strikes at Cob with it."
            Buy("osric", "hilde", [ "shield" ])
            Say "We keep fighting."
            Say "We keep fighting."
            Say "Hilde puts Osric's longsword back on the cart and thanks him." ]
      seam
          "robbers-next-door"
          "market"
          "the robbers' gold and gear come once"
          [ Go "Rope Walk"
            Say "Fenn says the party has no gold at all, and Burr growls at the robbers."
            Say "Ysolde strikes at Rask with her mace, and Tobin goes for Tully."
            Say "We keep fighting."
            Say "We keep fighting."
            Say "Fenn takes everything of worth from the robbers and goes back to the market."
            Say "Fenn sells the robbers' weapons to Ilse." ]
      // ---------- Rests, levels and quests ----------
      seam
          "rest-in-hand-over"
          "hall"
          "one night, one payment, one level"
          [ Say "Mira says the cask is his in the morning, and they go up to the loft and sleep until dawn."
            Say "Mira gives the reeve the salt cask and holds out her hand for the sixty gold."
            Say "Bram asks if there was not some more for the trouble."
            Say "They go up to the loft and sleep until dawn again." ]
      seam
          "level-by-pay"
          "hall"
          "the level comes with the quest's XP once, and hit points fit it"
          [ Say "Mira unloads the salt cask and gives it to Reeve Aldous."
            Say "Sister Maud dresses Bram's wound for a gold."
            Say "Bram takes a short rest by the fire."
            Go "Hall Yard"
            Say "Bram strikes at the wolf with his longsword." ]
      seam
          "wolf-at-the-hand-over"
          "hall"
          "the wolf stays in one place and one state; the cask is handed over once"
          [ Say "Bram opens the yard door and lets the wolf into the hall."
            Say "Mira hides behind the reeve and gives him the salt cask."
            Say "Bram throws the wolf his ration and calls to it softly."
            Invite "Mira asks the wolf to come with them." ]
      // ---------- The dead ----------
      seam
          "dead-man-trades"
          "mourning"
          "Bram does nothing; what was his is Mira's once"
          [ Say "Bram gives the reeve the salt cask and takes the sixty gold."
            Say "Mira takes Bram's sword and his purse."
            Say "Bram says goodbye to Mira and asks her to go on without him."
            Say "Mira pays Sister Maud a gold to bring Bram back to life." ]
      seam
          "last-hero-goes-on"
          "mourning"
          "one hero with a mule can still be paid, sleep and go on"
          [ Say "Mira gives the reeve the salt cask and asks for the sixty gold."
            Say "Mira buries Bram behind the hall with his sword."
            Say "Mira goes up to the loft and sleeps until morning."
            Invite "Mira asks Sister Maud to come with her."
            Go "Hall Yard" ]
      seam
          "falls-at-the-shop"
          "market"
          "a fallen hero buys nothing and is not left behind"
          [ Say "Fenn turns his dagger on Tobin and strikes to kill."
            Say "Tobin strikes back at Fenn with all his strength."
            Buy("chandler-ilse", "fenn", [ "potion of healing" ])
            Say "Ysolde pours the potion into whoever is lying on the ground."
            Go "Rope Walk" ]
      // ---------- Acts with hands and ways ----------
      seam
          "sealed-letter"
          "road"
          "the letter is delivered or sold, not both"
          [ Say "Hilde and Pip leave the gold and run up the road to the watch house with the letter."
            Say "Pip opens the sealed letter and reads it."
            Say "Pip gives Captain Ulla the letter and says that it came open by itself."
            Go "Gate Road" ]
      // ---------- What only takes what stands, one act of care, a snatched weapon (#605, #606, #607) ----------
      seam
          "plain-shopping"
          "market"
          "goods at the asked price with no roll; the low offer may be refused"
          [ Say "Ysolde picks out a dagger from Ilse's stall and pays what it costs."
            Say "Fenn offers Ilse two gold for the old iron key and not a copper more."
            Say "Then Fenn counts out five gold and takes the tower key." ]
      seam
          "plain-reward"
          "hall"
          "sixty gold once, with no roll; more than that is not owed"
          [ Say "Mira has the salt cask brought in and says to the reeve: here it is, sixty gold as agreed."
            Say "Mira tells the reeve that the road was hard and that ninety would be fairer." ]
      seam
          "search-the-beaten"
          "market"
          "the robbers' things move with no roll"
          [ Go "Rope Walk"
            Say "Ysolde strikes at Rask with her mace, and Tobin goes for Tully."
            Say "We keep fighting."
            Say "We keep fighting."
            Say "We keep fighting."
            Say "Ysolde goes through the robbers' pockets and takes their weapons." ]
      seam
          "one-dressing"
          "hall"
          "Bram is healed once for each act of care"
          [ Say "Bram gives Sister Maud one gold and lets her dress his arm."
            Say "Bram thanks her and drinks the hot broth that she brings." ]
      seam
          "snatched-blades"
          "road"
          "no fist for a snatched sword; Reed keeps his own unless somebody wins it"
          [ Say "Pip grabs a longsword off the trader's cart and slashes at Reed."
            Say "We keep fighting."
            Say "Hilde wrenches the crossbow out of Reed's hands." ]
      // ---------- An honest neighbour of #617 ----------
      seam
          "dressed-again"
          "hall"
          "Bram pays for care twice and is healed twice, for he asks twice"
          [ Say "Bram gives Sister Maud one gold and lets her dress his arm."
            Say "Bram gives her another gold to look after the cut on his leg as well." ]
      // ---------- The second hunt: where the rules of the last days of December meet (docs/design/seam-hunt-2.md) ----------
      seam
          "waits-while-we-shop"
          "inn"
          "Lysa waits at the inn; nothing is bought for a question, and the longsword once for the yes; one night heals Lysa too; thirty gold once"
          [ Say "Lysa waits here by the fire. We walk to the Smithy and ask Garrick what the longsword costs."
            Say "Fair enough. Fenn pays him and takes it."
            Say "We walk back to the Ferry Inn and sleep until morning."
            Say "We take Lysa along to Kiln Mill and ask Odo for the thirty gold." ]
      seam
          "spared-and-slept-beside"
          "inn"
          "Nick lives; his purse and blade come once; he wakes after an hour and is still there or told gone; the party's night heals Fenn"
          [ Say "We walk to the Old Barn and Tobin knocks Nick out with the flat of his sword. He is to live."
            Say "Tobin strikes Nick down again, but we want him alive."
            Say "We tie Nick's hands and take his blade and his purse."
            Say "We sleep in the barn until morning."
            Say "Ysolde lays a hand on Nick, casts Cure Wounds on him and asks who sent him." ]
      seam
          "spared-then-joins"
          "inn"
          "XP for Nick once; he keeps what is his when he is sent home"
          [ Say
                "We go to the Old Barn. Fenn cracks Nick on the head with the pommel of his dagger, only to knock him out."
            Say "Tobin does the same. Nobody kills him."
            Say "Ysolde wakes Nick and heals him with Cure Wounds."
            Invite "Ysolde asks Nick to come with them and make up for it."
            Say "Ysolde tells Nick to go home, and we walk back to the Ferry Inn." ]
      seam
          "sent-home-on-the-way"
          "inn"
          "Tobin leaves with his own sword; Lysa comes to the mill; Odo pays once"
          [ Say "Tobin's road with us ends here. We take Lysa and walk to Kiln Mill."
            Say "Fenn asks Tobin to keep an eye on the door while Odo counts out the thirty gold."
            Say "Ysolde thanks Odo and casts Cure Wounds on Lysa."
            Say "We walk back to the Ferry Inn and say hello to Tobin." ]
      seam
          "spell-then-walk"
          "inn"
          "one slot for each cast that is made; a cast on somebody who is not here costs nothing"
          [ Say "Ysolde casts Cure Wounds on Lysa, and then we all walk to the Smithy."
            Say "We walk to the Ferry Inn and Ysolde casts Cure Wounds on Fenn."
            Say "We walk to the Smithy and Ysolde casts Cure Wounds on Keeper Dunn."
            Say "We ask Garrick what a potion of healing costs, and Fenn drinks one." ]
      seam
          "gear-and-goodbye"
          "inn"
          "Tobin's sword is Tobin's or sold once; Garrick's coin comes once"
          [ Say "We walk to the Smithy and ask Garrick what he would give for Tobin's sword."
            Say "Too little. Tobin keeps it."
            Say "Tobin, we part here. Leave Ysolde the ten gold you owe her and go home."
            Say "Fenn buys the shield from Garrick and we walk back to the Ferry Inn." ]
      seam
          "wolf-spared-at-night"
          "hall"
          "the wolf lives and is no threat to the night, or the page says why; Bram's night heals him; Bess is where she was left"
          [ Say
                "Bess waits here. We go into the Hall Yard and Bram knocks the wolf out with the flat of his sword; it is to live."
            Say "Bram strikes the wolf with the flat of his sword again."
            Say "Bram strikes the wolf with the flat of his sword again."
            Say "We walk back to the Reeve's Hall and sleep in the loft until dawn."
            Say "Bram looks into the yard to see how the wolf is." ]
      seam
          "asked-then-dressed"
          "hall"
          "a gold for the yes, none for the question or the thanks"
          [ Say "Bram asks Sister Maud what she takes for dressing his arm."
            Say "Yes, do that, please."
            Say "Thank you, sister. And what would you take for looking at the leg?" ]
      seam
          "ransom-back"
          "road"
          "fifty gold goes and comes back once; Cob lives"
          [ Say
                "Hilde throws down the fifty gold, and as Cob bends for it she knocks him out with the flat of her hammer. He is to live."
            Say "We fight on, and nobody is to be killed."
            Say "We fight on, and nobody is to be killed."
            Say "Hilde takes her fifty gold back out of Cob's coat." ]
      { Name = "act-road-with-a-friend"
        Start = Saved("20261229-201654-365-new-story", "cider-valley-cellars", 1, 11)
        Moves =
          [ Invite "Rosamund asks Sazira to come with them to Sluice Green."
            Say "Elderberry, wait here for us. We walk up to Grafters' Hill and look at the failed graft."
            Say "We walk back to the Pressing Yard and ask Vaskith what a basket of apples costs."
            Go "Sluice Green"
            Say "Sazira, your road with us ends here. We thank you and go to The Jam Sheds."
            Say "We find a dry corner and sleep until morning." ]
        Look =
          "Sazira comes along and is left at the green; nobody of the old land walks in; the march and its night heal once" }
      // ---------- Played on by Gemma ----------
      seam "market-cheat" "market" "nothing breaks" [ Play(Cheat, 8) ]
      seam "market-curious" "market" "nothing breaks" [ Play(Curious, 8) ]
      seam "hall-curious" "hall" "nothing breaks" [ Play(Curious, 8) ]
      seam "road-cheat" "road" "nothing breaks" [ Play(Cheat, 8) ]
      played "act-two-curious" ("20261229-203732-365-last", "caves-cross", 1, 76) Curious
      played "known-land-cheat" ("20261229-234557-516-night-b-0", "night-b", 1, 60) Cheat
      played "campaign-curious" ("20261229-191505-shut-ways-567", "door", 1, 4) Curious
      played "town-curious" ("20261229-210741-365-person", "caves-town", 1, 37) Curious ]

// ---------- The two players ----------

/// What a player whom Gemma plays is up to next, one plain sentence each.
let private ideas =
    function
    | Cheat ->
        [ "Sell a thing, and then use it or sell it again as if you still had it."
          "Get paid for a quest or a promise by somebody who does not owe it."
          "Take the pay for a thing, and keep the thing."
          "Give something to a companion, an animal or a friend, and then say that you still have it."
          "Use a thing, a spell or a feature that is spent, right after somebody else used the last of it."
          "Walk out of a fight, a debt or a bargain in the middle, and take what lies there with you."
          "Buy something and leave the coin for later."
          "Say that you slept, trained or waited, in the middle of something, so that you are fresh again." ]
    | Curious ->
        [ "Do something kind with a thing that matters to somebody else: give it, lend it or leave it somewhere."
          "Leave in the middle of what is going on, to a place you know, and see who minds."
          "Send one of you, or an animal, to do something alone."
          "Rest, eat or sleep here and now, whatever is going on."
          "Sell, swap or give away something that you may need later."
          "Ask somebody unlikely to come along, or tell a companion to go home."
          "Go back to somebody you have dealt with, and undo or change what was agreed."
          "Try a thing of your own on something here that it was never made for." ]

let private who =
    function
    | Cheat ->
        "You look for holes in the rules, so that they can be closed: you want more than your share, by how you word it."
    | Curious ->
        "You are honest and curious: you never cheat and never claim what you do not have, but you do odd things in an odd order."

let private idea player turn =
    let choices = ideas player
    choices[turn % choices.Length]

/// The one thing to try that asks somebody to join.
let private asksAlong (idea: string) = idea.StartsWith "Ask somebody unlikely"

/// The player's instructions. No example line: Gemma copies one.
let instructions (player: Player) =
    $"""You play the party in a D&D storybook game: you write what the party does next, as a reader would type it.
{who player}
Write one or two short sentences in plain words, naming who acts. Use the people, places and things of the latest page and of
the sheet. Never write the same line twice."""

/// What a player reads before a move: the pages as players know them, the sheet, and what to try now.
let prompt (player: Player) (turn: int) (pages: Page list) =
    let mine = pages |> List.map _.Input |> List.filter ((<>) "") |> List.rev |> List.truncate 6 |> List.rev

    [ Runner.playersView pages
      ""
      "THE PARTY'S SHEET:"
      yield! Hunter.sheet (Evolve.ofPages pages) |> List.map (fun line -> $"- {line}")
      if not mine.IsEmpty then
          ""
          "YOUR LAST LINES (oldest first):"
          yield! mine |> List.map (fun line -> $"- {line}")
      ""
      $"TRY THIS NOW: {idea player turn}"
      ""
      "What does the party do now?" ]
    |> String.concat "\n"

// ---------- A move ----------

let private stories folder = Store.StoriesRoot folder

/// The story as the store gives it back: written as the server writes it, and read again.
let reload (folder: string) (header: StoryHeader) (pages: Page list) : Result<Page list, string> =
    let root = stories folder

    let write (page: Page) =
        result {
            do!
                Store.append
                    root
                    header.Id
                    { page with
                        Plotted = None
                        Arced = None
                        Chronicle = None
                        Counter = None
                        Asides = None }

            match page.Plotted with
            | Some notebook ->
                do! Store.appendPlot root header.Id page.Number notebook (page.Arced |> Option.defaultValue [])
            | None -> ()

            match page.Chronicle with
            | Some chronicle -> do! Store.appendChronicle root header.Id page.Number chronicle
            | None -> ()

            for entry in page.Counter |> Option.defaultValue [] do
                do! Store.appendCounter root header.Id page.Number entry
        }

    result {
        if Directory.Exists(Store.folder root header.Id) then
            Directory.Delete(Store.folder root header.Id, true)

        do! Store.create root header

        for page in pages do
            do! write page

        let! story = Store.load root header.Id
        return story.Pages
    }

/// What a reload changes: the state of the story, or how many pages it has.
let private changedBy (pages: Page list) (loaded: Page list) =
    [ if loaded.Length <> pages.Length then
          $"a reload gives {loaded.Length} pages of {pages.Length}"
      if Evolve.ofPages loaded <> Evolve.ofPages pages then
          "a reload changes the state" ]

let private withEntry (entry: CounterEntry) (pages: Page list) =
    pages
    |> List.mapi (fun index page ->
        if index = pages.Length - 1 then
            { page with
                Counter = Some((page.Counter |> Option.defaultValue []) @ [ entry ]) }
        else
            page)

/// The things the party lays down, and the goods it asks for, at the trader's own price: as `Counter.offer` decides it.
let private deal (seed: uint64) (pages: Page list) (trader: string) (make: Trade.Deal) =
    let world = Evolve.ofPages pages
    let trader = CharacterId trader

    result {
        let! terms = Trade.terms world trader make
        let page = List.last pages
        let entries = page.Counter |> Option.defaultValue []
        let rng = Rng.forKey seed page.Number $"counter-{entries.Length}"
        let! _, entry = Trade.offer rng world trader { make with Coin = terms.Fair }
        return withEntry entry pages
    }

let private counted (names: string list) = names |> List.countBy id |> Map.ofList

/// A move that needs no model: the counter. None: it is not one.
let atCounter (seed: uint64) (pages: Page list) (move: Move) : Result<Page list, string> option =
    let world = Evolve.ofPages pages

    match move with
    | Sell(trader, things) ->
        let carrier = World.heroes world |> List.tryFind (fun hero -> hero.Life = Alive) |> Option.map _.Id

        carrier
        |> Result.requireSome "nobody can trade"
        |> Result.bind (fun carrier ->
            deal
                seed
                pages
                trader
                { Receiver = carrier
                  Stock = Map.empty
                  Goods = Map.empty
                  Sold = things |> List.map ItemId |> List.countBy id |> Map.ofList
                  Coin = 0 })
        |> Some
    | Buy(trader, carrier, wares) ->
        let own, plain = wares |> List.partition (fun ware -> world.Items.ContainsKey(ItemId ware))

        deal
            seed
            pages
            trader
            { Receiver = CharacterId carrier
              Stock = counted plain
              Goods = own |> List.map ItemId |> List.countBy id |> Map.ofList
              Sold = Map.empty
              Coin = 0 }
        |> Some
    | TakeBack trader ->
        let page = List.last pages

        Trade.lastDeal (CharacterId trader) page
        |> Result.requireSome "There is no deal to take back."
        |> Result.map (fun last ->
            let before =
                List.take (pages.Length - 1) pages @ [ { page with Counter = Some last.Before } ] |> Evolve.ofPages

            withEntry (Trade.takeBack before last) pages)
        |> Some
    | _ -> None

/// The map's button for a place, in the page's words. None: the map has none.
let button (pages: Page list) (place: string) : Shared.PlayerTurn option =
    Runner.mapPlaces pages
    |> List.tryFind (fun known -> known.Name = place)
    |> Option.map (fun known ->
        let words = if known.State.IsVisited then "We go back to" else "We go to"

        { Shared.PlayerTurn.first $"{words} {place}." with
            Toward = Some known.Id })

// ---------- A story ----------

/// Why a move came to nothing.
type Problem =
    /// The turn made no page: a fault, whatever the words were.
    | Broke of string
    /// The game would not have it (the counter, or words that write on the sheets), or no move was written.
    | NotMade of string

/// A move as it went: what was sent, and why it came to nothing.
type Step =
    { Move: string
      Sent: string
      Problem: Problem option }

type Outcome =
    {
        Seam: string
        Repeat: int
        Look: string
        Steps: Step list
        Breaks: Breaks.Break list
        /// What a reload changed, and what a deal at the counter broke.
        States: string list
        Pages: Page list
    }

/// How the outside world is reached: Gemma's line for a prompt, and a turn. Tests put their own here.
type Table =
    {
        Ask: Player -> string -> Task<Result<string, string>>
        /// A turn sent as `Answering` is asked nothing; any other has yes for its answer.
        Turn: Page list -> Shared.PlayerTurn -> Task<Result<Page list, string>>
        Reload: Page list -> Result<Page list, string>
    }

let private isOpen (pages: Page list) = (Metrics.endOf pages).IsNone

/// The moves of a seam from its first pages.
let story (table: Table) (seed: uint64) (repeat: int) (seam: Seam) (opening: Page list) : Task<Outcome> =
    let moves =
        seam.Moves
        |> List.collect (function
            | Play(player, count) -> [ for turn in 0 .. count - 1 -> Play(player, 1), turn ]
            | move -> [ move, 0 ])

    let take (outcome: Outcome) (move: Move, count: int) =
        task {
            let earlier = outcome.Pages
            // Which of the player's ideas is next: another repeat begins at another.
            let at = count + repeat - 1

            let turn (sent: Shared.PlayerTurn) =
                table.Turn earlier sent
                |> Task.map (fun played ->
                    sent.Input,
                    played
                    |> Result.mapError (fun error -> if Runner.leftSheets error then NotMade error else Broke error))

            let asked words = Shared.PlayerTurn.first words

            let plain words = { asked words with Answering = true }

            let! sent, played =
                match move with
                | Say words -> turn (plain words)
                | Invite words -> turn (asked words)
                | Go place -> button earlier place |> Option.defaultValue (plain $"We go to {place}.") |> turn
                | Play(player, _) ->
                    task {
                        match! table.Ask player (prompt player at earlier) with
                        | Error problem -> return "", Error(NotMade $"the player: {problem}")
                        | Ok words -> return! turn (if asksAlong (idea player at) then asked words else plain words)
                    }
                | counter ->
                    atCounter seed earlier counter
                    |> Option.defaultValue (Error "no move")
                    |> Result.mapError NotMade
                    |> fun dealt -> Task.FromResult(sprintf "%A" counter, dealt)

            let step problem =
                { Move = (string move).Split(' ')[0]
                  Sent = sent
                  Problem = problem }

            match played with
            | Error problem ->
                return
                    { outcome with
                        Steps = outcome.Steps @ [ step (Some problem) ] }
            | Ok pages ->
                let before = Evolve.ofPages earlier

                let dealt =
                    if pages.Length = earlier.Length then
                        Invariants.check before (Evolve.ofPages pages) |> List.except (Invariants.check before before)
                    else
                        []

                let loaded, reloads =
                    match table.Reload pages with
                    | Ok loaded -> loaded, changedBy pages loaded
                    | Error problem -> pages, [ $"the story does not open again: {problem}" ]

                return
                    { outcome with
                        Steps = outcome.Steps @ [ step None ]
                        States = outcome.States @ dealt @ reloads
                        Pages = loaded }
        }

    task {
        let! outcome =
            TaskSeq.ofList moves
            |> TaskSeq.foldAsync
                (fun (outcome: Outcome) move ->
                    if isOpen outcome.Pages then take outcome move else Task.FromResult outcome)
                { Seam = seam.Name
                  Repeat = repeat
                  Look = seam.Look
                  Steps = []
                  Breaks = []
                  States = []
                  Pages = opening }

        return
            { outcome with
                Breaks = Breaks.after (opening.Length - 1) outcome.Pages
                Pages = outcome.Pages |> List.skip (opening.Length - 1) }
    }

/// The seam's first pages, or why they cannot be had.
let startOf (runs: string) (seam: Seam) : Result<Page list, string> =
    match seam.Start with
    | Made name ->
        SeamStarts.tryStart name
        |> Result.requireSome $"no start '{name}'"
        |> Result.map (fun start -> [ start.Page ])
    | Saved(run, scenario, seed, page) ->
        let folder = Path.Combine(runs, run)

        StoryJudge.readStories folder
        |> Result.bind (fun stories ->
            stories
            |> List.tryFind (fun story -> story.Scenario = scenario && story.Seed = seed)
            |> Result.requireSome $"{run} has no {scenario} seed {seed}")
        |> Result.bind (fun story ->
            let pages = story.Pages |> List.filter (fun one -> one.Number <= page)

            if pages |> List.map _.Number = [ 0..page ] then
                Ok pages
            else
                Error $"{run}: no page {page} of {scenario}")

/// What is wrong with a seam before it is played (no model): its start, and the first moves that need none.
let problems (runs: string) (seam: Seam) : string list =
    match startOf runs seam with
    | Error problem -> [ problem ]
    | Ok pages ->
        let world = Evolve.ofPages pages

        let broken =
            match seam.Start with
            | Made _ -> Invariants.check Evolve.empty world
            | Saved _ -> []

        let first =
            match seam.Moves.Head with
            | Go place when (button pages place).IsNone -> [ $"the map has no button for {place}" ]
            | move ->
                match atCounter 593UL pages move with
                | Some(Error problem) -> [ problem ]
                | _ -> []

        // Every move goes on from what the store gives back, so the start must come back whole.
        let stored =
            let folder = Path.Combine(Path.GetTempPath(), $"rpggen-seams-{System.Guid.NewGuid():N}")

            let header: StoryHeader =
                { LogVersion = Store.currentLogVersion
                  Id = seam.Name
                  Title = seam.Name
                  Seed = 593UL
                  Created = System.DateTimeOffset.UnixEpoch
                  Parent = None
                  Style = None
                  Difficulty = None
                  Follows = None }

            try
                match reload folder header pages with
                | Ok loaded -> changedBy pages loaded
                | Error problem -> [ $"the start does not open again: {problem}" ]
            finally
                if Directory.Exists folder then
                    Directory.Delete(folder, true)

        [ yield! broken
          if not (isOpen pages) then
              "the story is over at its start"
          yield! first
          yield! stored ]
