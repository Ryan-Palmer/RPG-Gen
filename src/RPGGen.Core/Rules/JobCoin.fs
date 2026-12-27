/// Which coin on a page is a job's (#334, docs/design/jobs-in-play.md section 4u). An op and an event say who gains coin, never
/// from whom. So what else on the page may have brought it is named first (`Source`), and `ofJob` leaves each of those its
/// own. All that a job pays, may not pay yet or has paid already is read here and nowhere else. In doubt the coin is not the
/// job's: an honest gain refused costs more than a few gold too many.
module RPGGen.Core.JobCoin

open System.Text.RegularExpressions

/// What else on a page may have brought the party coin.
type Source =
    /// Another quest's end, another promise, somebody else whom the player's words name.
    | Another
    /// Something sold, or coin that left somebody else's purse: no more than this. None: nobody knows how much, as for a thing found
    /// or taken by hand; it explains any sum but the job's own.
    | Worth of int64 option

type Moves =
    {
        /// Each payment to a member that may be the asker's, with its position.
        Gains: (int * int64) list
        Sources: Source list
        /// The members, for a sum may be given whole to each.
        Party: int
    }

/// This coin is the pay of the job, whole or so near it that it is the whole: a sum shared out may be a coin or two short, and
/// may be given whole to each hero. More than that is no pay of this job. `before`: what was given of it.
let isWhole (party: int) (sum: int) (before: int) (gold: int64) =
    let sum = int64 sum
    let given = gold + int64 before

    gold > 0L && gold <= sum * int64 party && (given * 10L >= sum * 9L || given >= sum - int64 party)

let private total (gains: (int * int64) list) = gains |> List.sumBy snd

/// Shares of one payment are alike: 23 and 22 are 45, never one job's 23 and somebody's 22.
let private payments (gains: (int * int64) list) =
    (gains |> List.sortBy snd, [])
    ||> List.foldBack (fun gain payments ->
        match payments with
        | (next :: _ as payment) :: others when snd next - snd gain <= 1L -> (gain :: payment) :: others
        | _ -> [ gain ] :: payments)

let rec private choices (payments: (int * int64) list list) =
    match payments with
    | [] -> [ [] ]
    | payment :: others ->
        let without = choices others
        without @ (without |> List.map (fun chosen -> payment :: chosen))

/// The gains that are the pay of a job of this sum, of which `before` was given earlier.
let ofJob (sum: int) (before: int) (moves: Moves) : (int * int64) list =
    let whole = total moves.Gains

    let known =
        moves.Sources
        |> List.sumBy (function
            | Worth(Some gold) -> gold
            | _ -> 0L)

    if moves.Sources.IsEmpty then
        moves.Gains
    elif not (List.contains Another moves.Sources) && isWhole moves.Party sum before whole && known < whole then
        moves.Gains
    else
        let left = int64 (sum - before)

        let isPay (chosen: (int * int64) list list) =
            let gold = chosen |> List.sumBy total

            left > 0L && (gold = left || chosen |> List.forall (List.forall (snd >> (=) left)))

        let payments = payments moves.Gains

        // Each other source keeps a payment. More than ten payments on a page are not looked through.
        (if payments.Length > 10 then [] else choices payments)
        |> List.filter (fun chosen ->
            not chosen.IsEmpty && isPay chosen && payments.Length - chosen.Length >= moves.Sources.Length)
        |> List.sortBy List.length
        |> List.tryHead
        |> Option.map List.concat
        |> Option.defaultValue []

/// The same on the page that ends the job, where code writes the pay itself (`JobPaid`), so the answer's must not stand beside it: a
/// payment of what the job still owes, or a coin a head less, is its pay whatever else is there. Only the very price of a thing
/// sold stays its price.
let atEnd (sum: int) (before: int) (moves: Moves) : (int * int64) list =
    match ofJob sum before moves with
    | [] ->
        let left = int64 (sum - before)

        let isPay (payment: (int * int64) list) =
            let gold = total payment

            left > 0L
            && not (List.contains (Worth(Some gold)) moves.Sources)
            && (gold <= left && gold >= max 1L (left - int64 moves.Party)
                || payment |> List.forall (snd >> (=) left))

        payments moves.Gains |> List.tryFind isPay |> Option.defaultValue []
    | pay -> pay

/// The gold of them that counts as given for the job before it is done: a part of any size, over what the other sources bring.
let given (sum: int) (moves: Moves) : int =
    let known =
        moves.Sources
        |> List.map (function
            | Worth gold -> gold
            | Another -> None)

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

    let some gold = if gold > 0L then [ Worth(Some gold) ] else []

    { Gains =
        events
        |> List.indexed
        |> List.choose (function
            | index, GoldChanged(who, gold) when gold > 0 && isMember who -> Some(index, int64 gold)
            | _ -> None)
      Sources =
        [ yield!
              events
              |> List.collect (function
                  | QuestEnded(ended, Completed _) when ended <> quest -> [ Another ]
                  | PromisePaid(id, gold) when isOthersPromise id -> [ Worth(Some(int64 gold)) ]
                  | ItemTransferred(item, HeldBy taker) when
                      not (isMember taker) && not (List.contains item (ofJobs after))
                      ->
                      [ Worth(after.Items.TryFind item |> Option.bind price) ]
                  | _ -> [])
          yield! some (gone isMember)
          yield! some (gone (fun who -> who <> asker && not (isMember who)))
          if isWonByHand after.Party page.Rolls then
              Worth None
          if isWithOther after (World.present after) [ asker ] page.Input then
              Another ]
      Party = after.Party.Length }
