/// Which coin on a page is a job's (#334, docs/design/jobs-in-play.md section 4u). An op and an event say who gains coin, never
/// from whom. So what else on the page may have brought it is named first (`Source`), and `ofJob` leaves each of those its
/// own. All that a job pays, may not pay yet or has paid already is read here and nowhere else. In doubt the coin is not the
/// job's: an honest gain refused costs more than a few gold too many.
module RPGGen.Core.JobCoin

open System.Text.RegularExpressions

/// One payment to a member that may be the asker's, at its place in the answer or among the page's events.
type Gain =
    { At: int
      Who: CharacterId
      Gold: int64 }

/// What else on a page may have brought the party coin.
type Source =
    /// Another quest ends.
    | Quest
    /// The player's words name somebody else who is here.
    | Named
    /// Won by a look or by hand.
    | Found
    /// A thing handed over that is no job's, and its price where one is known.
    | Sold of price: int64 option
    /// Out of somebody else's purse, or a promise of theirs: this much.
    | Purse of gold: int64
    /// The party itself paid this much: passed on, or a stake that comes back.
    | Spent of gold: int64

type Moves =
    {
        Gains: Gain list
        Sources: Source list
        /// The members, for a sum may be given whole to each.
        Party: int
    }

let total (gains: Gain list) = gains |> List.sumBy _.Gold

/// This coin is the pay of the job, whole or so near it that it is the whole: a sum shared out may be a coin or two short, and
/// may be given whole to each hero. More than that is no pay of this job. `before`: what was given of it.
let isWhole (party: int) (sum: int) (before: int) (gold: int64) =
    let sum = int64 sum
    let given = gold + int64 before

    gold > 0L && gold <= sum * int64 party && (given * 10L >= sum * 9L || given >= sum - int64 party)

/// How a payment comes to what the job still pays: to the coin, a little short of it, or the whole of it to every hero.
type private Fit =
    | Exact
    | Near
    | ToEach

let private fit (moves: Moves) (sum: int) (before: int) (chosen: Gain list) : Fit option =
    let left = int64 (sum - before)
    let gold = total chosen

    if gold = left then
        Some Exact
    // Shares rounded down lose less than a coin each.
    elif gold < left && left - gold < int64 chosen.Length then
        Some Near
    elif chosen.Length = moves.Party && chosen |> List.forall (fun gain -> gain.Gold = left) then
        Some ToEach
    else
        None

/// One payment gives a member one share at most.
let private payments (gains: Gain list) : Gain list list =
    ([ [] ], gains |> List.groupBy _.Who)
    ||> List.fold (fun payments (_, theirs) ->
        payments
        |> List.collect (fun payment -> payment :: (theirs |> List.map (fun gain -> payment @ [ gain ]))))
    |> List.filter (List.isEmpty >> not)

let private isLike (one: Gain) (other: Gain) = abs (one.Gold - other.Gold) <= 1L

/// Shares of one payment are alike, so what is left of a greater payment when some of its shares are taken shows it: a member
/// whose share is not among them has more like shares left than one whose share is. The first hero may have more than the others.
let private isTorn (chosen: Gain list) (rest: Gain list) =
    chosen
    |> List.exists (fun gain ->
        let like = rest |> List.filter (isLike gain) |> List.countBy _.Who
        let own = like |> List.tryFind (fst >> (=) gain.Who) |> Option.map snd |> Option.defaultValue 0

        like
        |> List.exists (fun (who, count) ->
            count > own
            && not (chosen |> List.exists (fun other -> other.Who = who && other.Gold >= gain.Gold - 1L))))

/// Shares as code divides a sum: a coin or two apart, no more than there are shares.
let private isEven (chosen: Gain list) =
    let shares = chosen |> List.map _.Gold
    List.max shares - List.min shares <= int64 shares.Length

/// This source may be where the payment is from. On the page that ends the job (`isEnd`) code writes the pay itself, so a doubt
/// would pay it twice: there the very sum is the job's, unless a thing sold may cost it. (`leavesOthers` keeps what another purse gave.)
let private mayExplain (isEnd: bool) (gold: int64) (fit: Fit) (source: Source) =
    match source with
    | Sold price when fit.IsExact -> price |> Option.exists ((<=) gold)
    | Sold _ -> true
    | Purse _ -> false
    | Spent spent -> not isEnd && gold <= spent
    | Named -> not isEnd || fit.IsNear
    | Quest -> not isEnd || not fit.IsExact
    // What is found is any sum but the job's own.
    | Found -> fit.IsNear

/// A gain is left for each source that may explain one of these payments; and where somebody else's purse gave the very sum of
/// a payment, that one is left.
let private leavesOthers (isEnd: bool) (moves: Moves) (chosen: (Fit * Gain list) list) =
    let rest = moves.Gains |> List.except (chosen |> List.collect snd)
    let has gold gains = payments gains |> List.exists (fun payment -> total payment = gold)

    chosen
    |> List.forall (fun (fit, payment) ->
        rest.Length >= (moves.Sources |> List.filter (mayExplain isEnd (total payment) fit) |> List.length))
    && moves.Sources
       |> List.forall (function
           | Purse gold -> chosen.IsEmpty || has gold rest || not (has gold moves.Gains)
           | _ -> true)

/// The payments that may be this job's, the likeliest first: each comes to what it still pays.
let private find (isEnd: bool) (sum: int) (before: int) (moves: Moves) : (Fit * Gain list) list =
    if sum <= before then
        []
    else
        payments moves.Gains
        |> List.choose (fun chosen -> fit moves sum before chosen |> Option.map (fun fit -> fit, chosen))
        |> List.filter (fun (fit, chosen) ->
            not (isTorn chosen (moves.Gains |> List.except chosen)) && leavesOthers isEnd moves [ fit, chosen ])
        // 15 to each of two is one pay given whole to both; beside another quest it may be one pay, and a reward shared.
        |> List.sortBy (fun (fit, chosen) ->
            (match fit with
             | Exact -> 1
             | ToEach -> if List.contains Quest moves.Sources then 3 else 0
             | Near -> 2),
            not (isEven chosen),
            -(total chosen))

/// The gains that are the pay of a job of this sum, of which `before` was given earlier: all, where nothing else may have
/// brought them, and else no sum that is only near it or oddly shared, nor one that may be another quest's reward shared.
let ofJob (sum: int) (before: int) (moves: Moves) : Gain list =
    if moves.Sources.IsEmpty then
        moves.Gains
    else
        find false sum before moves
        |> List.tryFind (fun (fit, chosen) ->
            fit.IsExact && isEven chosen || fit.IsToEach && not (List.contains Quest moves.Sources))
        |> Option.map snd
        |> Option.defaultValue []

/// The ways to find a payment for some of the jobs, of different gains: the greatest sum first, for a small one may look like
/// a share of it.
let private ways (jobs: (int * int) list) (moves: Moves) : (Fit * Gain list) list list =
    ([ [], moves.Gains ], jobs |> List.sortByDescending (fun (sum, before) -> sum - before))
    ||> List.fold (fun ways (sum, before) ->
        ways
        |> List.collect (fun (found, gains) ->
            [ yield!
                  [ for payment in find true sum before { moves with Gains = gains } ->
                        found @ [ payment ], gains |> List.except (snd payment) ]
              yield found, gains ]))
    |> List.map fst
    |> List.filter (leavesOthers true moves)

/// The payments that the answer wrote for the jobs that it ends, each with its sum and what was given before: each job's own,
/// else one for all of them, else those that can be told.
let atEnd (jobs: (int * int) list) (moves: Moves) : Gain list list =
    let ways = ways jobs moves

    let isSure (fit: Fit, _) = fit.IsExact || fit.IsToEach && not (List.contains Quest moves.Sources)

    let own = ways |> List.tryFind (fun way -> way.Length = jobs.Length && List.forall isSure way)

    let forAll =
        find true (jobs |> List.sumBy fst) (jobs |> List.sumBy snd) moves |> List.tryFind (fst >> _.IsExact)

    match own, forAll with
    | Some way, _ -> way
    | None, Some payment -> [ payment ]
    | None, None -> ([], ways) ||> List.fold (fun best way -> if way.Length > best.Length then way else best)
    |> List.map snd

/// The gold of them that counts as given for the job before it is done: a part of any size, over what the other sources
/// bring. A thing may sell for twice what the books say.
let given (sum: int) (moves: Moves) : int =
    let known =
        moves.Sources
        |> List.map (function
            | Purse gold
            | Spent gold -> Some gold
            | Sold price -> price |> Option.map ((*) 2L)
            | Quest
            | Named
            | Found -> None)

    let gold =
        if List.forall Option.isSome known then
            total moves.Gains - List.sumBy Option.get known
        else
            total (ofJob sum 0 moves)

    int (max 0L gold)

// ---------- Who else ----------

/// Last words of a look that name no trade ("the only one who can help"), or that stand in any sentence ("the other hand").
let private nobody =
    set
        [ "one"
          "person"
          "man"
          "woman"
          "somebody"
          "someone"
          "figure"
          "hand"
          "head"
          "last"
          "luck"
          "eldest"
          "bun"
          "coffin"
          "brush"
          "wine" ]

/// "a weaver with red hands" is a weaver.
let private trades (person: Character) =
    [ person.Concept; person.Visual ]
    |> List.choose (fun look ->
        Regex.Split(look.ToLowerInvariant(), @"[,.;(]|\b(?:with|who|whose|in|of|from|at|and|on)\b")
        |> Array.head
        |> fun words -> Regex.Matches(words, "[a-z]+") |> Seq.tryLast |> Option.map _.Value)
    |> List.filter (fun word -> word.Length > 2 && not (Cues.describes word) && not (nobody.Contains word))

let private isNamed (said: string) (person: Character) =
    Cues.namesSomeone person.Name (Id.character person.Id) said
    || trades person
       |> List.exists (fun trade ->
           Regex.IsMatch(said, $@"\b(?:the|this|that|our)\s+(?:\w+\s+)?{trade}\b", RegexOptions.IgnoreCase))

/// The player's words name somebody else who is here, by name or trade, and no asker: what comes may be theirs. `here`: the
/// people on the page.
let isWithOther (world: World) (here: Character list) (askers: CharacterId list) (said: string) =
    here
    |> List.exists (fun person -> not (List.contains person.Id (askers @ world.Party)) && isNamed said person)
    && not (askers |> List.choose (fun who -> World.tryCharacter who world) |> List.exists (isNamed said))

/// A member got something by a won look or by skill of hand or body, not by talk: what they gain may be found or taken.
let isWonByHand (party: CharacterId list) (rolls: RollResult list) =
    rolls
    |> List.exists (function
        | Checked(actor, SkillCheck skill, _, _, true) ->
            List.contains actor party
            && List.contains skill [ Perception; Investigation; SleightOfHand; Stealth; Athletics ]
        | Contested(actor, _, _, _, true) -> List.contains actor party
        | _ -> false)

let private coinWords =
    Regex(
        @"\b(?:pay|pays|paid|paying|payment|advance|up\s+front|upfront|fee|wages?|reward|owes?|owed|gold|silver|coins?|money|share)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The words put something to this person ("I ask Wend", "Wend, ...", "from Wend") or have them pay, not only do something beside the
/// others ("Wend opens the chest").
let private isAskedOf (person: Character) (said: string) =
    person.Name.Split ' '
    |> Array.filter (fun word -> word.Length > 2)
    |> Array.exists (fun word ->
        let name = Regex.Escape word

        Regex.IsMatch(
            said,
            $@"\b(?:ask|tell|beg|demand|press|urge|remind|make|have|let|from|to)s?\s+(?:\w+\s+)?{name}\b|\b{name}\s*,|,\s*{name}\s*[.!?""”]|\b{name}\s+(?:pay|give|hand|owe)s?\b",
            RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
        ))

/// May coin on a page with these words of the player be the pay of `asker`'s job, before or after the page that ends it? One who has
/// joined the party is with it wherever it finds coin, so then only where the words ask them for coin.
let mayBeOf (world: World) (asker: CharacterId) (said: string) =
    not (List.contains asker world.Party)
    || coinWords.IsMatch said && isAskedOf world.Characters[asker] said

/// The things that jobs are about: handing one over is no sale.
let ofJobs (world: World) = world.Hooks |> List.choose (_.Place >> Option.bind _.Thing)

/// What a thing that the party let go of may have brought: what it is worth as treasure, or its price.
let price (item: Item) : int64 option =
    match Worth.treasure item with
    | 0 -> Worth.toBuy item |> Option.map int64
    | worth -> Some(int64 worth)

/// The moves of a page that is written, as the job `quest` of `asker` sees them. `older`: the asker's debts from before the job.
let ofPage (quest: QuestId) (asker: CharacterId) (older: Set<PromiseId>) (page: Page) (after: World) : Moves =
    let events = Evolve.pageEvents page
    let isMember who = List.contains who after.Party

    let isOthersPromise id =
        older.Contains id
        || after.Promises |> List.exists (fun promise -> promise.Id = id && promise.From <> asker)

    let gone isIt =
        events
        |> List.sumBy (function
            | GoldChanged(who, gold) when gold < 0 && isIt who -> -(int64 gold)
            | _ -> 0L)

    { Gains =
        events
        |> List.indexed
        |> List.choose (function
            | index, GoldChanged(who, gold) when gold > 0 && isMember who ->
                Some
                    { At = index
                      Who = who
                      Gold = int64 gold }
            | _ -> None)
      Sources =
        [ yield!
              events
              |> List.collect (function
                  | QuestEnded(ended, Completed _) when ended <> quest -> [ Quest ]
                  | PromisePaid(id, gold) when isOthersPromise id -> [ Purse(int64 gold) ]
                  | ItemTransferred(item, HeldBy taker) when
                      not (isMember taker) && not (List.contains item (ofJobs after))
                      ->
                      [ Sold(after.Items.TryFind item |> Option.bind price) ]
                  | _ -> [])
          if gone isMember > 0L then
              Spent(gone isMember)
          let purses = gone (fun who -> who <> asker && not (isMember who))

          if purses > 0L then
              Purse purses

          if isWonByHand after.Party page.Rolls then
              Found

          if isWithOther after (World.present after) [ asker ] page.Input then
              Named ]
      Party = after.Party |> List.except [ asker ] |> List.length }
