/// The counters a turn page keeps in its timings (#259, #326; docs/evals.md "Nets"), in one table: how often each side
/// question or code check (a "net") was asked, how long it took, and how often it changed the page. `Resolve.pageTimings`
/// writes the keys, the latency report reads the seconds and the nets report the counts. To count something new, add it
/// here and put its marker (`Shared.marker`) or its dropped op under the key's name.
module RPGGen.Engine.Nets

open RPGGen.Core

/// What a page's counters are read from.
type Counted =
    {
        /// Every side question's calls and markers: the Interpreter's side, then both of the Resolver's passes.
        Calls: Llm.CallRecord list
        /// Of the Resolver's side, the kept answer's only: a first answer the repair replaced is not counted, nor an
        /// op the repair proposed again counted twice.
        Kept: Llm.CallRecord list
        /// Ops code dropped or changed, each under its key's name.
        Dropped: (string * Op) list
    }

/// A key in a page's timings, and how it is read. None: written outside this table (`Pipeline`, and
/// `Resolve.pageTimings` for "movemade").
type Key =
    { Name: string
      Read: (Counted -> float) option }

type Net =
    {
        Name: string
        /// Questions asked, both passes.
        Asked: Key option
        Seconds: Key option
        /// Times its verdict was the one that intervened.
        Fired: Key option
        /// Times the page came out otherwise because of it; for a code drop the same as `Fired`.
        Changed: Key option
    }

/// The ops dropped under a key's name.
let droppedAs (name: string) (dropped: (string * Op) list) =
    dropped |> List.filter (fun (rule, _) -> rule = name) |> List.map snd

let private key (name: string) (read: Counted -> float) = Some { Name = name; Read = Some read }

let private by (agents: string list) (calls: Llm.CallRecord list) =
    calls |> List.filter (fun call -> List.contains call.Agent agents)

/// The seconds of these agents' calls.
let private secondsOf (name: string) (agents: string list) =
    key name (fun counted -> by agents counted.Calls |> List.sumBy _.Seconds)

let private seconds (name: string) = secondsOf name [ name ]

/// How many calls or markers of this agent the page has.
let private countOf (name: string) (agent: string) = key name (fun counted -> float (by [ agent ] counted.Calls).Length)

let private count (name: string) = countOf name name

/// The same, on the kept answer only.
let private kept (name: string) = key name (fun counted -> float (by [ name ] counted.Kept).Length)

let private drops (name: string) = key name (fun counted -> float (droppedAs name counted.Dropped).Length)

/// Written outside this table.
let private elsewhere (name: string) = Some { Name = name; Read = None }

let private net name asked seconds fired changed =
    { Name = name
      Asked = asked
      Seconds = seconds
      Fired = fired
      Changed = changed }

/// A net whose firing is its change.
let private acts name asked seconds changed = net name asked seconds changed changed

/// Ops code drops from a round page's answer, since the dice and code own them there (#99, #117): the Resolver's Damage
/// to combatants, its AwardXp, and its Prone on combatants who lost no contest. Only round pages carry these keys.
let harmDropped, xpDropped, proneDropped = "harmdropped", "xpdropped", "pronedropped"

/// Its orders for the gold that robbers ask for (#531). Only pages with such a demand carry the key.
let ransomDropped = "ransomdropped"

/// A deal in the answer to words that only ask about a price (#490).
let askingDropped = "askingdropped"

/// What takes a party on that has just got away from a fight (#585, `PartyMove.afterFlight`).
let onwardDropped = "onwarddropped"

/// The nets: the Interpreter's side first, then the Resolver's, then a fight's.
let all: Net list =
    [ acts "attack" (countOf "attackasked" "attacker") (seconds "attacker") (count "attackchanged")
      // A cast the Interpreter missed (#333).
      acts "missedCast" (count "spellasked") (seconds "caster") (count "spellmade")
      // A cantrip told in plain words (docs/design/blast-again.md).
      acts "blast" (count "blastasked") (seconds "blastcheck") (count "blastmade")
      // An attack with no blow in the player's words (#317).
      acts "strike" (count "strikeasked") (seconds "strikecheck") (count "strikenone")
      // A blow at a foe that a page made next door, which comes in (#541, `Combat.drawnIn`).
      acts "nextDoor" None None (count "nextdoor")
      // A blow that found nobody (docs/design/real-monsters.md, section 6): a creature that only the page has is made.
      acts "whom" (count "whomasked") (seconds "whomcheck") (count "whomnew")
      // The others of a band that is struck at (docs/design/gangs.md, `Combat.gathering`).
      acts "band" None None (count "band")
      // The walk that the player's words begin with, made as the page begins (#574, `PartyMove.walkFor`).
      acts "walkFirst" None None (count "walkedfirst")
      // A place that the words name and nobody has told of (#502): it is made, or it cannot be here.
      acts "placeNew" (count "placeasked") (seconds "placecheck") (count "placenew")
      acts "placeNowhere" None None (count "placenowhere")
      // It is a known place in other words (#589): `walkFirst` says whether they walked there.
      acts "placeKnown" None (seconds "whichplace") (count "placeknown")
      // A blow at a creature that only the encounter budget made Indifferent, which lands (#529, `Combat.atCalmed`).
      acts "calmed" None None (count "calmedstruck")
      // A held weapon that the attack question took with no word of a hand or foot (#543).
      acts "fist" (count "fistasked") (seconds "fistcheck") (count "fistarmed")
      // A later round's order with a weapon, where the words tell of a blow with the body (#558). Its seconds are in "fist".
      acts "body" (count "bodyasked") None (count "bodymade")
      // A blow at a foe who gave up (#588).
      acts "yielded" (count "yieldedasked") (seconds "yieldedcheck") (count "yieldedstruck")
      // A melee blow that would kill, by one who wants the foe alive (#546).
      acts "spare" (count "spareasked") (seconds "sparecheck") (count "spared")
      // A blow at a thing (#314).
      acts "blow" (count "blowasked") (seconds "blowcheck") (count "blowplayed")
      net "target" (countOf "targetasked" "targets") (seconds "targets") None None
      // An answer to somebody who threatens the party (#492).
      acts "obey" (count "obeyasked") (seconds "obeycheck") (count "obeyed")
      // A plain check that lost its skill (#351).
      acts "skill" (count "skillasked") (seconds "skillcheck") (count "skillfound")
      net "stickyDc" None None (count "dckept") (count "dcchanged")
      acts "objects" None (seconds "objects") (count "objectrefused")
      net "owner" (count "ownerasked") (seconds "ownercheck") (count "ownerother") None
      net "lack" (count "lackasked") (seconds "lackcheck") (count "lackfreed") None
      // The person asked (#263): the reader fires when it finds an ask, the person when they say no.
      net "asked" None (secondsOf "askedcheck" [ "asked" ]) (count "personasked") None
      net "person" (count "personasked") (seconds "personcheck") (count "personno") None
      // A gift the player's words told (#261): did the last page offer it? It fires when it did not (`Denials.Told`).
      net "offer" (count "giftasked") (seconds "offercheck") (count "gifttold") None
      // Do the words only ask about a price (#490)? With the deal that the answer then still made.
      acts "price" (count "priceasked") (seconds "pricecheck") (count "priceonly")
      // A yes to the price that the page before named (#621).
      acts "priceYes" (count "yesasked") (seconds "yescheck") (count "yestold")
      acts "undealt" None None (drops askingDropped)
      // Someone asked to join the party (#224): it fires when they come.
      net "join" (count "joinasked") (seconds "joincheck") (count "joinyes") None
      acts "roll" (count "rollasked") (seconds "rollcheck") (count "rollsettled")
      // "restadded": the check added a rest.
      net "rest" (count "restasked") (seconds "restcheck") None (count "restadded")
      acts "noMagic" (count "magicasked") (seconds "magiccheck") (count "magicrefused")
      net "ruling" (count "rulingasked") (seconds "rulingcheck") (count "rulingused") None
      // What a hero's won act gives in a fight (#398).
      net "edge" (count "edgeasked") (seconds "edgecheck") (count "edgeused") None
      // Whether an act that does nothing to the foe gets the hero out of the way (#547): it fires when it does.
      net "clear" (count "clearasked") (seconds "clearcheck") (count "clearused") None
      // What a hero has from a won try that the dice gave nothing (#400): it fires when code writes the line.
      net "wonTry" (count "wontryasked") (seconds "gaincheck") (count "wontrytold") None
      // Whether robbers want the money in a fight (#399), asked in two orders.
      net "aim" None (seconds "aimcheck") None None
      // Whether a hero goes out of a fight with the others (#397): it fires when they stay.
      net "leave" (count "leaveasked") (seconds "leavecheck") (count "leavestayed") None
      // Damage beside the same character's Fall, which does that damage (`Mechanics.fallDamage`).
      acts "fallDamage" None None (drops "falldropped")
      // Moves to where the party already is (#131, `Mechanics.shapeMoves`).
      acts "shapeMoves" None None (drops "shapedropped")
      // Results code already applied by rule (#133, `Rulings.dropApplied`, `Rulings.dropXp`), or that code alone starts
      // (#272, `SideQuests.dropStarts`).
      acts "ruleDrops" None None (drops "ruledropped")
      // Charges for SRD gear set to the SRD price (#133, `Rulings.fixPrices`), and a sale above it brought down (#329,
      // `Sales.capped`), as the Resolver wrote them.
      acts "fixPrices" None None (drops "pricefixed")
      acts "idleOps" None None (drops "idledropped")
      // A hero's thing taken with nobody saying so (#284, `LetGo.dropUntold`; #457, `BetweenHeroes.dropUntold`), or a
      // hero's weapon in a fight (#399, `LetGo.dropWeapons`; #535, `Throws.dropMoved`).
      acts "untoldTaking" None None (drops "untolddropped")
      acts "untoldLore" None None (drops "loredropped")
      // The number of things given or used, written as gold too (#611, `CountAsGold`).
      acts "countAsGold" None None (drops "countdropped")
      // Coin that repeats a treasure's worth (#413, `TreasureCoin`), or a purse its paid coin (#354, `Promises.paidFrom`).
      acts "moneyTwice" None None (drops "moneydropped")
      // Coin that is only spoken of (docs/design/coin-said.md).
      acts "coinPaidBefore" None None (drops "coinpaidbefore")
      acts "coinUnasked" None None (drops "coinunasked")
      acts "coinWrittenBack" None None (drops "coinwrittenback")
      // A thing the answer hands to the party and makes anew too (#411, `FoundTwice`).
      acts "foundTwice" None None (drops "copydropped")
      // A thing there to be taken that the answer only made, taken instead (#424, `FoundTwice.instead`).
      acts "madeTaken" None None (drops "madetaken")
      acts "hostile" (count "hostileasked") (seconds "hostilecheck") (kept "hostiledemoted")
      acts "quest" (count "questasked") (seconds "questcheck") (kept "questheld")
      // A quest's thing that the words keep or hand over, or that somebody else has (#602); a heal by nothing, a rest with a foe in
      // the way (#587, `TermsStep`).
      acts "goods" (count "goodsasked") (seconds "goodscheck") (kept "goodskept")
      acts "paidOnce" None None (kept "paidonce")
      acts "handOver" None None (kept "goodshanded")
      // Do the words part with gold that a charge takes back (#538, #603)?
      acts "spent" (count "spentasked") (seconds "spentcheck") (kept "spentnone")
      acts "wanted" (count "wantedasked") (seconds "wantedcheck") (kept "wantedheld")
      acts "heal" (count "healasked") (seconds "healcheck") (kept "healdropped")
      net "restFoe" (count "restfoeasked") (seconds "restfoecheck") (count "restrefused") None
      // A job with a place, ended on the party's word alone (#334, `JobDone`).
      acts "job" (count "jobasked") (seconds "jobcheck") (kept "jobunshown")
      // The player's words turn a job down, or only speak of its place (#334, `JobWords`).
      acts "refusal" (count "refusalasked") (seconds "refusalcheck") (count "jobrefused")
      acts "going" (count "goingasked") (seconds "goingcheck") (count "goingtold")
      // Do the player's words look for work (#334)? It fires when a job is told, by the question or by code.
      acts "work" (count "workasked") (seconds "workcheck") (count "worktold")
      // The party kept at a job's place, out of a place the page made (#334, `JobVisit.stay`).
      acts "jobStayed" None None (kept "jobstayed")
      net "jobTold" None None (elsewhere "jobtold") (elsewhere "jobadded")
      // A second report of it, accepted without a question.
      acts "jobTrusted" None None (kept "jobtrusted")
      // A reward given whole to each member (#350).
      acts "reward" None None (kept "rewardshared")
      acts "slip" (count "slipasked") (seconds "slipcheck") (kept "slipchanged")
      // A place made that is a part of the place where the party is, or a thing (#560).
      acts "part" (count "partasked") (seconds "partcheck") (kept "partdropped")
      // #274, #280.
      acts "sale" (count "saleasked") (seconds "salecheck") (kept "saleturned")
      // A promise of coin for what the promiser does (#287).
      acts "who" (count "whoasked") (seconds "whocheck") (kept "whodropped")
      // A finished deal charged again (#328).
      acts "dealTalk" (count "dealasked") (seconds "dealcheck") (kept "dealdropped")
      acts "payerGear" (count "gearasked") (seconds "gearcheck") (kept "geardropped")
      // A thing of a hero's that the words of a sale do not mean (#601).
      acts "soldGear" (count "soldasked") (seconds "soldcheck") (kept "solddropped")
      // Coin that a hero only counted out and kept, and a thing sold for nothing (#586).
      acts "coinKept" (count "coinasked") (seconds "coincheck") (kept "coinkept")
      acts "unpaidSale" (count "unpaidasked") None (kept "unpaidpaid")
      acts "coinTaken" (count "cointakenasked") None (kept "cointaken")
      acts "shopOwed" (count "shopowedasked") (seconds "owedcheck") (kept "shopowed")
      acts "shopUnsold" None None (kept "shopunsold")
      acts "tradeIn" (count "tradeasked") None (kept "tradecounted")
      // Who has a new thing the answer left on the ground (#449); "handedback": the rules refused it to the member.
      acts "handed" (count "handedasked") (seconds "handedcheck") (kept "handedset")
      // Who is tied up as the page ends (docs/design/bound.md).
      acts "bound" (count "boundasked") (seconds "boundcheck") (count "boundset")
      acts "handedBack" None None (drops "handedback")
      // How many of a hero's pile go (#582).
      acts "many" (count "manyasked") (seconds "manycheck") (kept "manyset")
      // Coins that repeat a seller's gain (#282), and coin that repeats paid care's price (#250).
      acts "coinsTwice" None None (kept "coinsdropped")
      acts "careTwice" None None (kept "caredropped")
      // A reward that was paid, told again (#430).
      acts "paidAgain" (count "paidasked") (seconds "paidcheck") (kept "paidended")
      // A healing potion that the player's words do not want used (#585).
      acts "potionKept" (count "potionasked") (seconds "potioncheck") (kept "potionkept")
      // Paid care that the player's words do not ask for (#585).
      acts "careUnasked" (count "careasked") (seconds "carecheck") (kept "careunasked")
      // What a new creature is by its look, and so its stat block (#406).
      acts
          "creature"
          (count "creatureasked")
          (secondsOf "kindcheck" [ "kindcheck"; "creaturecheck" ])
          (count "creaturechanged")
      // The question and its new-place call; "movemade": it made the kept answer's party move (#182).
      net "partyMove" None (secondsOf "movecheck" [ "movecheck"; "newplace" ]) None (elsewhere "movemade")
      // The map's button for a place near by (#435): code made the move that the answer left out.
      acts "press" None None (kept "pressmoved")
      // A move of the party on a page that keeps them where they are: by the player's words, or by the event it tells.
      acts "stay" None None (kept "stayedhere")
      // A companion's own moves and attitudes, held for them (#224); "companionstayed": of those, the ones nobody
      // parted by.
      net
          "companion"
          (count "companionasked")
          (seconds "companioncheck")
          (drops "companionheld")
          (count "companionstayed")
      // The player's words send a companion away (#604).
      acts "sent" (count "sendasked") (seconds "sendcheck") (count "sentaway")
      // The cast step's seconds are above 0 with nobody to ask, so they count no asked pages.
      net "cast" (elsewhere "castasked") None None None
      net "tiebreak" (elsewhere "tiebreakasked") None None (elsewhere "tiebreakoverturned")
      // Do the player's words speak to somebody here (#379)? It fires when they speak to nobody: no reply is asked for.
      acts "spokenTo" (count "spokenasked") (seconds "spokencheck") (count "spokennobody")
      acts "truthAskedFor" (count "truthquestion") (seconds "askedforcheck") (count "truthasked")
      // What somebody hides, pressed for with no roll (#444): it fires when code adds the roll.
      acts "hidesRolled" (count "hidesasked") (seconds "hidescheck") (count "hidesrolled")
      acts "hidesClosed" (count "sameasked") (seconds "openupcheck") (count "hidesclosed")
      // The words are put to somebody by name, or to nobody who is here (#491): code leaves nobody to answer.
      acts "addressed" None None (count "answernobody")
      // The words of the person spoken to (#379): told, and added to the page by code.
      net "reply" None None (elsewhere "replied") (elsewhere "replyadded")
      acts "foeOrders" None None (elsewhere "foefallbacks")
      acts "fightHarm" None None (elsewhere harmDropped)
      acts "fightXp" None None (elsewhere xpDropped)
      acts "fightProne" None None (elsewhere proneDropped) ]

/// Keys kept beside the nets' own.
let private others =
    [ // Of the people asked: the player's words told the answer, or their answer was yes or unclear (#263).
      count "persontold"
      count "personyes"
      count "personunclear"
      // What the reader read them as wanting (#261).
      count "askedthing"
      count "askeddeed"
      count "askedreward"
      count "askedowed"
      // The class someone who joins takes up, and how an ask to join came out (#224; "joinoutside": words that may ask it, and
      // nobody asked).
      seconds "joinclass"
      count "joinno"
      count "joinoutside"
      count "joinaside"
      // Damage the slip check dropped and gear the payer's check dropped, both passes together.
      drops "slipdropped"
      countOf "gearfound" "geardropped"
      // Promises the kept answer pays only in part (#270).
      kept "promisepart" ]
    |> List.choose id

let private keysOf (net: Net) = List.choose id [ net.Asked; net.Seconds; net.Fired; net.Changed ]

/// Every key of the table and its reading on a page, 0 included: a missing key means "not recorded".
let read (counted: Counted) =
    List.collect keysOf all @ others
    |> List.choose (fun key -> key.Read |> Option.map (fun read -> key.Name, read counted))

/// The names of the side questions' seconds.
let secondsKeys = (all |> List.choose _.Seconds |> List.map _.Name) @ [ "joinclass"; "setting" ]

/// Keep a reply that code dropped (#379), and why: a span of the turn, so calls.jsonl has it. Hidden from the DM screen
/// until the spoilers are asked for: it may say what the players must not know.
let replyDropped (why: string) (reply: Reply option) =
    match reply with
    | Some { Who = ReplierId who; Says = says } when who <> Replies.nobody ->
        use span = Telemetry.spoilerSpan "replydrop"
        span.Tag("rpggen.question", $"{why}: {who} says: {says}")
    | _ -> ()
