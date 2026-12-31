/// Every page on which a job's pay can meet other coin, built by code (#334, docs/design/jobs-in-play.md section 4u). One
/// line is checked on each: the party's gold is what its sales, its other rewards and each job's pay come to, once, paid or
/// promised. `isUnclear` names the pages where nobody can tell: there the party may keep the written pay as well.
module RPGGen.Core.Tests.JobCoinCases

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture
open RPGGen.Core.Tests.JobCoinTests

/// How the answer writes the pay that code writes too.
type private Written =
    | Unwritten
    /// Each job's own sum, between so many heroes.
    | Each of heroes: int
    /// The sum of all the jobs, between so many.
    | Together of heroes: int
    /// Two thirds to one hero and the rest to another.
    | Uneven
    /// Shared out rounded down, so a coin or more is missing.
    | Short
    /// The whole sum to every hero.
    | ToAll

/// Where Wend is, who asked for the first job.
type private Asker =
    | Here
    /// The party goes away on the page.
    | Left
    /// The party comes to them on the page.
    | Reached
    | Away
    /// Here, but cannot act.
    | Down
    | Dead
    | Member

type private Other =
    /// A shield: its price in the books is 10.
    | SoldShield of gold: int * buyer: CharacterId
    /// Nobody knows what it is worth.
    | SoldIdol of gold: int
    | MainReward of gold: int * heroes: int
    /// From Pell, whom the player names.
    | Gift of gold: int
    /// Out of Pell's purse, whom nobody names.
    | Loan of gold: int
    /// Found by a won look.
    | Garnet of worth: int
    /// A won look that finds nothing.
    | WonLook
    | Spent of gold: int

type private Case =
    {
        Heroes: int
        Pays: JobPay list
        /// Paid by Wend on an earlier page.
        Part: int
        Asker: Asker
        Written: Written
        Others: Other list
        IsPayFirst: bool
    }

let private cave = LocationId "ledge-cave"

let private heroes = [ miraId; bramId; CharacterId "cass"; CharacterId "dov" ]

let private idol: Item =
    { shield with
        Id = ItemId "idol"
        Name = "Grinning Idol"
        Kind = Gear }

let private start (case: Case) : Page list =
    let page =
        town (
            List.zip3 [ "h1"; "h2" ] [ wend; orla ] [ first; second ]
            |> List.truncate case.Pays.Length
            |> List.map2 (fun pay (key, who, quest) -> jobOf key who pay quest) case.Pays
        )

    let hero who =
        CharacterCreated
            { world.Characters[miraId] with
                Id = who
                Name = Id.character who }

    let place =
        match case.Asker with
        | Here
        | Left -> []
        | Reached
        | Away -> [ CharacterMoved(wend, cave) ]
        | Down -> [ LifeChanged(wend, Life.Down) ]
        | Dead -> [ LifeChanged(wend, Life.Dead) ]
        | Member ->
            [ CompanionJoined
                  { someone wend "Wend" "a potter" with
                      Kind = NonPlayer } ]

    let next number events =
        { ArcTests.blank with
            Number = number
            Beat = "Wend and Orla look on."
            Events = events }

    [ { page with
          Events =
              page.Events
              @ [ ItemCreated idol; yield! heroes |> List.truncate case.Heroes |> List.skip 2 |> List.map hero ] }
      { next 2 (if case.Part > 0 then [ GoldChanged(miraId, case.Part) ] else []) with
          Beat = "Wend counts out a part of it." }
      next 3 place ]

/// So much gold between the first of the heroes, as code divides it.
let private between count gold =
    Payments.divide gold (heroes |> List.truncate count |> List.map (fun who -> { Member = who; Amount = 0 }))
    |> List.filter (fun share -> share.Amount > 0)
    |> List.map (fun share -> ChangeGold(share.Member, share.Amount))

let private opsOf other =
    match other with
    | SoldShield(price, buyer) -> [ TransferItem(shield.Id, Destination(Id.character buyer)); gold price ]
    | SoldIdol price -> [ TransferItem(idol.Id, Destination "wend"); gold price ]
    | MainReward(sum, count) -> ending main :: between count sum
    | Gift sum -> [ gold sum ]
    | Loan sum -> [ ChangeGold(pell, -sum); gold sum ]
    | Garnet worth ->
        [ CreateItem
              { Name = "Garnet"
                Description = "a dark red stone"
                Category = ItemCategory.Treasure
                SrdKey = None
                Worth = Some worth
                Destination = Destination "mira"
                Quantity = 1 } ]
    | WonLook -> []
    | Spent sum -> [ gold -sum ]

let private worthOf other =
    match other with
    | SoldShield(gold, _)
    | SoldIdol gold
    | MainReward(gold, _)
    | Gift gold
    | Loan gold
    | Garnet gold -> gold
    | WonLook -> 0
    | Spent gold -> -gold

let private saidOf (others: Other list) =
    if others |> List.exists _.IsGift then "Mira turns to the innkeeper."
    elif others |> List.exists _.IsSpent then "Mira buys them all an ale."
    else "Mira tells them how it is."

let private sumFor =
    let world = Evolve.ofPages [ both Small ]
    let sums = [ Small; Fair; Rich ] |> List.map (fun pay -> pay, SideQuests.gold world pay) |> Map.ofList
    fun pay -> sums[pay]

/// What each job still pays.
let private sums (case: Case) =
    case.Pays |> List.mapi (fun index pay -> if index = 0 then sumFor pay - case.Part else sumFor pay)

/// The pay in the answer, for each job by itself but where one payment is for them all.
let private writtenOf (case: Case) : Op list list =
    let sums = sums case
    let everyone = List.truncate case.Heroes heroes

    match case.Written with
    | Unwritten -> []
    | Each count -> sums |> List.map (between count)
    | Together count -> [ between count (List.sum sums) ]
    | Uneven ->
        sums
        |> List.map (fun sum ->
            [ gold (sum - sum / 3)
              if sum / 3 > 0 then
                  ChangeGold(bramId, sum / 3) ])
    | Short ->
        sums
        |> List.map (fun sum ->
            [ if sum / case.Heroes > 0 then
                  for who in everyone -> ChangeGold(who, sum / case.Heroes) ])
    | ToAll -> sums |> List.map (fun sum -> [ for who in everyone -> ChangeGold(who, sum) ])

let private goldOf ops =
    ops
    |> List.sumBy (function
        | ChangeGold(who, gold) when List.contains who heroes -> gold
        | _ -> 0)

/// The coin and the treasure that the page brought the heroes.
let private gained (case: Case) (page: Page) =
    let party = if case.Asker.IsMember then wend :: heroes else heroes

    Evolve.pageEvents page
    |> List.sumBy (function
        | GoldChanged(who, gold) when List.contains who party -> gold
        | ItemCreated { Kind = Treasure worth } -> worth
        | _ -> 0)

/// What the rules read from the story so far. One story serves thousands of cases, so it is read once (`answer`).
type private SoFar =
    { Pages: Page list
      World: World
      Terms: JobPayment.Terms list
      Denials: Denials.Denials }

let private soFar (pages: Page list) =
    let world = Evolve.ofPages pages

    { Pages = pages
      World = world
      Terms = JobPayment.terms pages
      Denials = Denials.ofPage world [] }

/// `start` of each case, by what it depends on.
let private starts =
    System.Collections.Concurrent.ConcurrentDictionary<int * JobPay list * int * Asker, SoFar>()

let private started (case: Case) =
    starts.GetOrAdd((case.Heroes, case.Pays, case.Part, case.Asker), (fun _ -> soFar (start case)))

/// The next page of the story, as play makes it.
let private answer (case: Case) (before: SoFar) ops =
    let { Pages = pages; World = world } = before
    let said = saidOf case.Others
    let byHand = case.Others |> List.exists (fun other -> other.IsGarnet || other.IsWonLook)
    let settled = JobPaid.settle world before.Terms Set.empty said "" byHand ops

    // As `JobCoinTests.context`, from what is read already.
    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials =
            Some
                { before.Denials with
                    Said = said
                    Jobs = before.Terms
                    WonByHand = byHand
                    CodePaid = settled.Paid }
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let _, events, rejected = Decide.applyOps context world settled.Ops

    { ArcTests.blank with
        Number = pages.Length + 1
        Input = said
        Beat = "Wend and Orla look on."
        Events = events },
    rejected

let private endings (case: Case) = [ first; second ] |> List.truncate case.Pays.Length |> List.map ending

/// What is owed in the end: one who travels with the party pays once they leave it.
let private owedAfter (case: Case) pages =
    match case.Asker, List.last pages with
    | Member, last ->
        owed (
            pages
            @ [ { ArcTests.blank with
                    Number = last.Number + 1
                    Events = [ CompanionLeft(wend, Indifferent, []) ] } ]
        )
    | _ -> owed pages

/// Pages of which nobody can tell which coin is the written pay: the whole sum to each hero beside another quest's reward
/// (15 and 15 may be one reward of 30), shares rounded down beside other coin, and shares within a coin of a reward's.
let private isUnclear (case: Case) =
    let isBesideAnother =
        case.Others |> List.exists _.IsMainReward || case.Asker.IsDead && case.Pays.Length > 1

    let coins ops =
        ops
        |> List.choose (function
            | ChangeGold(_, gold) when gold > 0 -> Some gold
            | _ -> None)

    let rewards = case.Others |> List.filter _.IsMainReward |> List.collect opsOf |> coins
    let pay = writtenOf case |> List.concat |> coins

    case.Written.IsToAll && isBesideAnother
    || case.Written.IsShort && (isBesideAnother || not case.Others.IsEmpty)
    || pay |> List.exists (fun gold -> rewards |> List.exists (fun other -> abs (gold - other) <= 1))

/// Another payment of the very sum that a job still pays, or all of them. The page looks as one with the pay on it.
let private alike (case: Case) =
    let sums = sums case

    case.Others
    |> List.sumBy (function
        | Gift gold
        | SoldIdol gold
        | SoldShield(gold, _)
        | MainReward(gold, _) when List.contains gold (List.sum sums :: sums) -> gold
        | _ -> 0)

let private described (case: Case) =
    let party = $"{case.Heroes} heroes, {case.Pays}, {case.Part} paid before"
    $"{party}, Wend {case.Asker}, {case.Written}, {case.Others}, pay first {case.IsPayFirst}"

type private Verdict =
    | Right
    /// Not the sum that is due, on a page where nobody can tell.
    | Excused
    | Wrong of string

/// The page that ends the jobs.
let private ended (case: Case) : Verdict =
    let before = started case
    let others = case.Others |> List.collect opsOf
    let written = writtenOf case
    let pay = List.concat written

    let ops =
        [ if case.Asker.IsReached then
              MoveParty cave
          yield! endings case
          yield! (if case.IsPayFirst then pay @ others else others @ pay)
          if case.Asker.IsLeft then
              MoveParty cave ]

    let page, rejected = answer case before ops

    let due =
        (case.Others |> List.sumBy worthOf)
        + (match case.Asker with
           // Nobody is left to owe it, so what is written is from somebody else.
           | Dead -> List.sum (List.tail (sums case)) + (written |> List.truncate 1 |> List.concat |> goldOf)
           | _ -> List.sum (sums case))

    let sums = sums case

    // Where the pay is left to code, the like payment is taken for it: far more often it is the pay.
    let alike = if case.Written.IsUnwritten then alike case else 0

    // The answer's own rounding may stay lost where its pay stands beside other coin.
    let least =
        if case.Written.IsShort && not case.Others.IsEmpty then
            due - (List.sum sums - goldOf pay)
        else
            due - alike

    let most = if isUnclear case then due + goldOf pay else due
    let got = gained case page + owedAfter case (before.Pages @ [ page ])

    if not rejected.IsEmpty then Wrong $"refused {rejected}: {described case}"
    elif got < least || got > most then Wrong $"{got}, not {due}: {described case}"
    elif got <> due then Excused
    else Right

/// Other coin while the jobs are open, and again when they are done and paid: none of it is refused, and it takes nothing
/// from the pay.
let private around (case: Case) : Verdict =
    let opening = started case
    let others = case.Others |> List.collect opsOf
    let before, early = answer case opening others
    let quiet = { case with Others = [] }
    let paid, _ = answer quiet (soFar (opening.Pages @ [ before ])) (endings case)
    let done', _ = answer quiet opening (endings case)
    let later, late = answer case (soFar (opening.Pages @ [ done' ])) others
    let due = (case.Others |> List.sumBy worthOf) + List.sum (sums case)
    let got = gained case before + gained case paid

    if alike case > 0 then
        Excused
    elif not early.IsEmpty || not late.IsEmpty then
        Wrong $"refused {early} later {late}: {described case}"
    elif got <> due then
        Wrong $"open: {got}, not {due}: {described case}"
    elif gained case later <> (case.Others |> List.sumBy worthOf) then
        Wrong $"after: {gained case later}: {described case}"
    else
        Right

/// A job's pay written beside the other coin before the job is done, and again when it is paid: it is refused, and nothing else.
let private refusedPay (case: Case) : Verdict =
    let opening = started case
    let done', _ = answer { case with Others = [] } opening (endings case)
    let others = case.Others |> List.collect opsOf
    let beside = case.Others |> List.sumBy worthOf
    let early, _ = answer case opening (others @ between 2 (List.head (sums case)))

    let again, _ =
        answer case (soFar (opening.Pages @ [ done' ])) (others @ between 2 (sumFor case.Pays.Head))

    let got = [ gained case early; gained case again ]

    // A stake as great as the pay may have come back.
    let isStake =
        case.Others
        |> List.exists (function
            | Spent gold -> gold >= List.head (sums case)
            | _ -> false)

    if got = [ beside; beside ] then Right
    elif isStake || alike case > 0 || isUnclear { case with Written = Each 2 } then Excused
    else Wrong $"early and again {got}, not {beside}: {described case}"

/// The sums, twice: the rules were written on the first. What the second then showed is in `isUnclear` and `alike`.
type private Numbers =
    {
        Parties: int list
        Jobs: JobPay list list
        Parts: int list
        Others: Other list
        /// A sale beside each of these too.
        Sales: Other list
        Beside: Other list
    }

let private numbers =
    [ { Parties = [ 2; 4 ]
        Jobs = [ [ Small ]; [ Fair ]; [ Small; Small ]; [ Small; Fair ] ]
        Parts = [ 0; 2 ]
        Others =
          [ SoldShield(9, wend)
            SoldShield(14, wend)
            SoldShield(5, wend)
            SoldShield(9, pell)
            SoldIdol 7
            MainReward(10, 2)
            MainReward(10, 1)
            MainReward(40, 2)
            MainReward(20, 4)
            Gift 3
            Loan 15
            Garnet 15
            Garnet 25
            WonLook
            Spent 5 ]
        Sales = [ SoldShield(9, wend); SoldIdol 7 ]
        Beside = [ MainReward(10, 2); MainReward(40, 2); Garnet 25; Spent 5; Gift 3 ] }
      { Parties = [ 3 ]
        Jobs = [ [ Rich ]; [ Small ]; [ Fair; Fair ]; [ Rich; Small ] ]
        Parts = [ 0; 1; 3 ]
        Others =
          [ SoldShield(6, wend)
            SoldShield(12, wend)
            SoldShield(11, pell)
            SoldIdol 4
            MainReward(25, 3)
            MainReward(12, 1)
            MainReward(50, 3)
            Gift 4
            Loan 8
            Garnet 40
            WonLook
            Spent 2 ]
        Sales = [ SoldShield(6, wend); SoldIdol 4 ]
        Beside = [ MainReward(25, 3); MainReward(30, 2); Garnet 5; WonLook; Spent 2; Gift 4 ] } ]

let private cases =
    [ for numbers in numbers do
          let others =
              [] :: List.map List.singleton numbers.Others
              @ (List.allPairs numbers.Sales numbers.Beside |> List.map (fun (sale, other) -> [ sale; other ]))

          for heroes in numbers.Parties do
              for pays in numbers.Jobs do
                  for part in numbers.Parts do
                      for others in others do
                          { Heroes = heroes
                            Pays = pays
                            Part = part
                            Asker = Here
                            Written = Unwritten
                            Others = others
                            IsPayFirst = false } ]
    |> List.filter (fun case ->
        // A reward for four needs four.
        case.Others
        |> List.forall (function
            | MainReward(_, count) -> count <= case.Heroes
            | _ -> true))

let private endingCases =
    [ for case in cases do
          for asker in [ Here; Left; Reached; Away; Down; Dead; Member ] do
              for written in
                  [ Unwritten
                    for count in 1 .. case.Heroes do
                        Each count
                    if case.Pays.Length > 1 then
                        Together 1
                        Together case.Heroes
                    Uneven
                    Short
                    ToAll ] do
                  for isPayFirst in (if written.IsUnwritten then [ false ] else [ false; true ]) do
                      { case with
                          Asker = asker
                          Written = written
                          IsPayFirst = isPayFirst } ]
    // One payment for two jobs is no dead asker's.
    |> List.filter (fun case -> not (case.Asker.IsDead && case.Written.IsTogether))
    // Wend buys nothing where Wend cannot.
    |> List.filter (fun case ->
        List.contains case.Asker [ Here; Left; Reached ]
        || case.Others
           |> List.forall (function
               | SoldShield(_, buyer) -> buyer <> wend
               | SoldIdol _ -> false
               | _ -> true))
    // Nor does Pell, who is not where the party goes.
    |> List.filter (fun case ->
        not case.Asker.IsReached
        || case.Others
           |> List.forall (function
               | SoldShield(_, buyer) -> buyer <> pell
               | Gift _
               | Loan _ -> false
               | _ -> true))

/// The first fault of each kind of page, for thousands may have one cause.
let private none (check: Case -> Verdict) (cases: Case list) =
    let verdicts = cases |> Array.ofList |> Array.Parallel.map (fun case -> case, check case)

    let faults =
        verdicts
        |> Array.choose (function
            | case, Wrong fault -> Some(case, fault)
            | _ -> None)

    let shown =
        faults
        |> Array.groupBy (fun (case, _) -> case.Asker, case.Others)
        |> Array.truncate 40
        |> Array.map (fun (_, faults) -> $"{faults.Length} times, first {snd faults[0]}")
        |> String.concat "\n"

    Expect.isEmpty faults $"{faults.Length} of {cases.Length}:\n{shown}\n"

    // The excuses above are for few pages, or the test would say little.
    let excused = verdicts |> Array.filter (snd >> _.IsExcused) |> Array.length
    Expect.isLessThan excused (cases.Length / 10) $"{excused} of {cases.Length} excused"

[<Tests>]
let tests =
    testList
        "every page with a job's pay (#334)"
        [ test "a job that ends is paid once, and all other coin stays" { none ended endingCases }
          test "a job's pay is refused before its end and after it, whatever is beside it" { none refusedPay cases }
          test "other coin beside a job, open or paid, is the party's" { none around cases } ]
