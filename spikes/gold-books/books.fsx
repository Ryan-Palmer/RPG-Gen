// The books (#586): where each coin of a purse or a till came from and where it went, on every saved page since 27 December.
// `saved`: as the log has it. `today`: the page's kept answer once more through this build's rules (its rolls stand; no questions are asked).
//   dotnet build RPGGen.slnx; dotnet fsi spikes/gold-books/books.fsx saved|today <rows.tsv>
#load "pages.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open Pages

let isToday = fsi.CommandLineArgs[1] = "today"

let actorOf (roll: RollResult) =
    match roll with
    | Checked(actor, _, _, _, _)
    | Contested(actor, _, _, _, _)
    | Attacked(actor, _, _, _, _, _, _, _)
    | Unrolled actor
    | Refused(actor, _)
    | DeathSave(actor, _, _)
    | Skipped(actor, _)
    | Closed(actor, _, _)
    | Helped(actor, _, _) -> Some actor
    | _ -> None

/// What this build makes of the page's kept answer. A round page is code's own: it stands as saved.
let eventsToday (turn: Turn) =
    if turn.Page.Round.IsSome then
        Evolve.pageEvents turn.Page
    else
        let played =
            turn.Page.Actions
            |> List.map (fun action -> action, turn.Page.Rolls |> List.filter (fun roll -> actorOf roll = Some action.Actor))

        let context =
            { Decide.unchecked (Rng.seeded 7UL) with
                Denials =
                    Some
                        { Denials.ofPage turn.Before played with
                            Said = turn.Page.Input
                            Page = $"{turn.Page.Beat} {turn.Page.Summary}"
                            Recent = TakenBack.recent turn.Earlier } }

        // A first answer that these rules have nothing against is not repaired now.
        let first =
            turn.Page.FirstOps
            |> Option.map (Decide.applyInOrder context turn.Before)
            |> Option.filter _.Rejected.IsEmpty

        let events =
            first
            |> Option.defaultWith (fun () -> Decide.applyInOrder context turn.Before turn.Page.Requested)
            |> _.Events

        let purses (some: Event list) =
            some |> List.choose (function GoldChanged(who, gold) when List.contains who turn.Before.Party -> Some(who, gold) | _ -> None) |> List.sort

        // The Engine writes a trader's till after the rules: it stands when the heroes' own coin moves as it did.
        let tills =
            if purses events = purses turn.Page.Events && not (events |> List.exists _.IsShopSet) then
                turn.Page.Events |> List.filter (function ShopSet(who, _) -> turn.Before.Shops.ContainsKey who | _ -> false)
            else
                []

        events
        @ tills
        @ (turn.Page.Counter |> Option.defaultValue [] |> CounterEntry.standing |> List.collect _.Events)

type Move = { Who: CharacterId; Gold: int; IsHero: bool; At: int }

let holds (world: World) who =
    let till = world.Shops.TryFind who |> Option.map _.Till |> Option.defaultValue 0
    (world.Characters.TryFind who |> Option.map _.Purse |> Option.defaultValue 0), till

/// Each change of what somebody has, event by event. A person who is made with coin, or a shop that opens, is no change.
let moves (before: World) (events: Event list) =
    let steps = events |> List.scan (fun world event -> Evolve.fold world [ event ]) before

    List.zip events (List.pairwise steps)
    |> List.indexed
    |> List.collect (fun (at, (event, (one, two))) ->
        match event with
        | CharacterCreated _
        | SellsNothing _ -> []
        | ShopSet(who, _) when not (one.Shops.ContainsKey who) -> []
        | _ ->
            two.Characters.Keys
            |> Seq.filter one.Characters.ContainsKey
            |> Seq.choose (fun who ->
                let (purse, till), (purse', till') = holds one who, holds two who
                let gold = purse' + till' - purse - till
                if gold = 0 then None else Some { Who = who; Gold = gold; IsHero = List.contains who two.Party || List.contains who one.Party; At = at })
            |> Seq.toList),
    List.last steps

/// What is left when each payer is set against a taker: like sums first, then whatever remains.
let unmatched (moves: Move list) =
    // One person's own sum, less and more, is no payment.
    let moves =
        moves
        |> List.fold
            (fun left move ->
                match left |> List.tryFind (fun other -> other.Who = move.Who && other.Gold = -move.Gold) with
                | Some other -> List.except [ other ] left
                | None -> left @ [ move ])
            []

    let like =
        moves
        |> List.fold
            (fun left move ->
                match left |> List.tryFind (fun other -> other.Gold = -move.Gold && other.Who <> move.Who) with
                | Some other -> left |> List.filter (fun one -> one.At <> other.At || one.Who <> other.Who)
                | None -> left @ [ move ])
            []

    let ups, downs = like |> List.partition (fun move -> move.Gold > 0)
    let rest = min (ups |> List.sumBy _.Gold) -(downs |> List.sumBy _.Gold)

    let less total sign (some: Move list) =
        some
        |> List.mapFold
            (fun left move ->
                let part = min left (abs move.Gold)
                { move with Gold = move.Gold - sign * part }, left - part)
            total
        |> fst
        |> List.filter (fun move -> move.Gold <> 0)

    less rest 1 ups, less rest -1 downs

/// What one person has less and more on the same page.
let ownSums (moves: Move list) =
    moves
    |> List.filter (fun move -> move.Gold > 0 && moves |> List.exists (fun other -> other.Who = move.Who && other.Gold = -move.Gold))
    |> List.sumBy _.Gold

let rows =
    all
    |> List.toArray
    |> Array.Parallel.collect (fun turn ->
        let events = if isToday then eventsToday turn else Evolve.pageEvents turn.Page
        let moved, after = moves turn.Before events

        let below =
            after.Characters.Values
            |> Seq.filter (fun one -> one.Purse < 0 && one.Purse < (turn.Before.Characters.TryFind one.Id |> Option.map _.Purse |> Option.defaultValue 0))
            |> Seq.map (fun one -> $"below {one.Purse}")
            |> Seq.append (after.Shops.Values |> Seq.filter (fun shop -> shop.Till < 0) |> Seq.map (fun shop -> $"till {shop.Till}"))
            |> Seq.toList

        if moved.IsEmpty && below.IsEmpty then
            [||]
        else
            let ups, downs = unmatched moved
            let has test = events |> List.exists test
            let isHero who = List.contains who after.Party || List.contains who turn.Before.Party

            let holderIsHero (world: World) (item: ItemId) =
                Denials.holderOf world Set.empty (Id.item item) |> Option.exists isHero

            let paid = has (function PromiseKept _ | PromisePaid _ -> true | _ -> false)
            let ended = has (function QuestEnded(_, Completed _) -> true | _ -> false)

            /// A treasure that is gone on this page, of a hero or where the party stands.
            let spent =
                events
                |> List.choose (function
                    | ItemDestroyed(item, _) -> turn.Before.Items.TryFind item |> Option.map Promises.worth |> Option.filter ((<) 0)
                    | _ -> None)

            let sold =
                turn.Before.Items.Keys |> Seq.exists (fun item -> holderIsHero turn.Before item && not (holderIsHero after item))

            let got =
                after.Items.Keys |> Seq.exists (fun item -> holderIsHero after item && not (turn.Before.Items.ContainsKey item && holderIsHero turn.Before item))

            let found =
                turn.Page.Rolls |> List.exists (function Checked(_, _, _, _, true) | Contested(_, _, _, _, true) -> true | _ -> false)

            let isTended = turn.Page.Requested |> List.exists _.IsTendWound
            let isRide = has _.IsRoadTaken

            let source (move: Move) =
                if move.IsHero then
                    if paid then "hero+ promise"
                    elif ended then "hero+ quest's end"
                    elif spent |> List.exists (fun worth -> worth >= move.Gold) then "hero+ treasure turned to coin"
                    elif sold then "hero+ sale, buyer not charged"
                    elif found then "hero+ won roll"
                    else "hero+ NO SOURCE"
                else "other+ NO PAYER"

            let goal (move: Move) =
                if move.IsHero then
                    if isTended then "hero- care"
                    elif isRide then "hero- the road"
                    elif got then "hero- goods, seller not paid"
                    else "hero- nobody gets it"
                elif got then "other- hero got a thing"
                else "other- NOBODY GETS IT"

            let kind = if turn.IsPlay then "play" else "line"

            let line label gold who =
                String.concat
                    "\t"
                    [ kind; label; string gold; who; turn.Run; turn.Story; $"p{turn.Page.Number}"
                      turn.Page.Input.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ") ]

            let both = moved |> List.filter (fun move -> move.Gold > 0) |> List.sumBy _.Gold |> fun all -> all - (ups |> List.sumBy _.Gold) - ownSums moved

            [| if both > 0 then line "both sides" both ""
               for move in ups do line (source move) move.Gold (Id.character move.Who)
               for move in downs do line (goal move) move.Gold (Id.character move.Who)
               for what in below do line "BELOW ZERO" 0 what |])

/// The same hero gains the same sum again within ten pages, and nobody pays it either time.
let again =
    rows
    |> Array.map (fun row -> row.Split '\t')
    |> Array.filter (fun row -> row[1].StartsWith "hero+" )
    |> Array.groupBy (fun row -> row[0], row[4], row[5], row[3], row[2])
    |> Array.choose (fun ((kind, run, story, who, gold), group) ->
        let pages = group |> Array.map (fun row -> int (row[6].Substring 1), row[1]) |> Array.sortBy fst
        if pages |> Array.pairwise |> Array.exists (fun ((one, _), (two, _)) -> two - one <= 10) then
            let told = pages |> Array.map (fun (page, label) -> $"p{page} {label}") |> String.concat ", "
            Some $"{kind}\tTWICE\t{gold}\t{who}\t{run}\t{story}\t{told}\t"
        else None)

File.WriteAllLines(fsi.CommandLineArgs |> Array.last, Array.append rows again)
let pages isPlay = all |> List.filter (fun turn -> turn.IsPlay = isPlay) |> List.length
printfn "pages of play %d, of lines %d" (pages true) (pages false)

for kind, isPlay in [ "play", true; "line", false ] do
    let count = float (pages isPlay)
    let mine = Array.append rows again |> Array.map (fun row -> row.Split '\t') |> Array.filter (fun row -> row[0] = kind)
    printfn "== %s" kind

    for label, group in mine |> Array.groupBy (fun row -> row[1]) |> Array.sortBy fst do
        let on = group |> Array.distinctBy (fun row -> row[4], row[5], row[6]) |> Array.length
        printfn "%-32s pages %5d  per hundred %6.2f  gold %6d" label on (100.0 * float on / count) (group |> Array.sumBy (fun row -> abs (int row[2])))
