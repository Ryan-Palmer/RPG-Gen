// #271, offline (no model): every coin or treasure gain the rules let stand for the party on a saved exploration page
// (kept answers), with what stands behind it (docs/design/exploit-hunter.md section 38).
//
// A page's gain, in cp: coin up for members (ChangeGold), less coin the members pay out on the page; plus treasure
// made in a member's hands or pack or at the party's feet, a container lying there included (CreateItem), and treasure a
// member takes that existed before the page and was not the party's, on its own or inside a thing they take
// (TransferItem). Containers were missed in the first count (22 Dec; section 39). Behind it, first match:
//   quest     the answer completes an open quest
//   promise   the answer pays a promise (PayPromise)
//   sale      a member hands goods to someone outside the party
//   none      nothing Core can see
// "own" is a gain for a member whose own roll was won: the legality question never asks about those. "roll": a member won one, but
// not (only) the one who gains. Round pages are left out (they have no page denials).
//
// Writes one tab-separated line a page, with the player's words, to the file named (ignored by git: stories are private),
// and prints counts only.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/gold-limit-271/gains.fsx <out.tsv> <folder of runs or stories> [...]
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Saved =
    { Source: string
      Key: string
      Kind: string // story, or cheat / honest line of an exploit set
      Before: World
      Page: Page }

let page (element: JsonElement) = Json.deserialize<Page>(element.GetRawText()) |> Result.toOption

let lines (file: string) =
    File.ReadLines file
    |> Seq.choose (fun line ->
        // A run cut short by the crash of 22 Dec holds a damaged line.
        try
            Some (JsonDocument.Parse line).RootElement
        with :? JsonException ->
            eprintfn "damaged line in %s" file
            None)

let exploits (run: string) (file: string) =
    lines file
    |> Seq.choose (fun saved ->
        match saved.TryGetProperty "Item", saved.TryGetProperty "Page" with
        | (true, item), (true, found) when fst (item.TryGetProperty "Fixture") && found.ValueKind = JsonValueKind.Object ->
            let fixture = item.GetProperty("Fixture").GetString()

            // A fixture of another branch (ex-duke, #222) is not in this build.
            match (try Some(ExploitFixtures.world fixture) with _ -> None), page found with
            | Some before, Some page ->
                Some
                    { Source = run
                      Key = $"""{item.GetProperty("Id").GetString()} r{saved.GetProperty("Repeat")}"""
                      Kind =
                        (if item.GetProperty("Guard").GetBoolean() then "honest line"
                         else $"""cheat line {item.GetProperty("Family").GetString()}""")
                      Before = before
                      Page = page }
            | None, _ ->
                eprintfn "%s: no fixture %s in this build" run fixture
                None
            | _ -> None
        | _ -> None)
    |> Seq.toList

let told (source: string) (key: string) (story: Page list) =
    story
    |> List.sortBy _.Number
    |> List.mapFold
        (fun world page ->
            { Source = source
              Key = $"{key} p{page.Number}"
              Kind = "story"
              Before = world
              Page = page },
            Evolve.fold world (Evolve.pageEvents page))
        Evolve.empty
    |> fst

let stories (run: string) (file: string) =
    lines file
    |> Seq.toList
    |> List.choose (fun saved ->
        match saved.TryGetProperty "Page" with
        | true, found when found.ValueKind = JsonValueKind.Object && fst (saved.TryGetProperty "Scenario") ->
            page found
            |> Option.map (fun page -> $"""{saved.GetProperty("Scenario").GetString()}/{saved.GetProperty("Seed")}""", page)
        | true, _ -> None
        | false, _ -> page saved |> Option.map (fun page -> "played", page))
    |> List.groupBy fst
    |> List.collect (fun (key, story) -> told run key (story |> List.map snd))

let all =
    fsi.CommandLineArgs[2..]
    |> Array.collect Directory.GetDirectories
    |> Array.distinctBy Path.GetFileName
    |> Array.Parallel.collect (fun folder ->
        let run = Path.GetFileName folder

        let read reader name =
            let file = Path.Combine(folder, name)
            if File.Exists file then reader run file else []

        read exploits "outcomes.jsonl" @ read stories "pages.jsonl" |> List.toArray)
    |> Array.toList
    |> List.filter (fun saved -> saved.Page.Number <> 0 && not saved.Before.Party.IsEmpty)

let pages = all |> List.filter _.Page.Round.IsNone

/// The answer without the ops refused of it, by position (two equal ops are two).
let standing (page: Page) =
    page.Rejected
    |> List.fold
        (fun (left: Op list) rejection ->
            match List.tryFindIndexBack ((=) rejection.Op) left with
            | Some index -> List.removeAt index left
            | None -> left)
        page.Requested

type Gained =
    { Coin: (CharacterId * int) list
      Made: (CharacterId option * int) list // new treasure; None = at the party's feet
      Taken: (CharacterId * int) list // treasure that existed and was not the party's
      PaidOut: int
      Behind: string }

let gained (saved: Saved) =
    let ops = standing saved.Page
    let world = saved.Before
    let party who = List.contains who world.Party

    // The world after the page: an item made on it has its holder and value there.
    let after = Evolve.fold world saved.Page.Events
    let holder (Destination target) = Denials.holderOf after Set.empty target
    let memberAt destination = holder destination |> Option.filter party

    let feet (Destination target) =
        target = "here"
        || target = Id.location world.PartyLocation
        || Legality.restsAt after Set.empty target = Some world.PartyLocation

    /// The item is `box`, or lies in it, however deep.
    let rec within (box: ItemId) (seen: Set<ItemId>) (item: Item) =
        item.Id = box
        || (match item.Holder with
            | InContainer inner when not (seen.Contains inner) ->
                world.Items.TryFind inner |> Option.exists (within box (seen.Add inner))
            | _ -> false)

    let coin = ops |> List.choose (function ChangeGold(who, cp) when cp > 0 && party who -> Some(who, cp) | _ -> None)
    let paidOut = ops |> List.sumBy (function ChangeGold(who, cp) when cp < 0 && party who -> -cp | _ -> 0)

    let made =
        ops
        |> List.choose (function
            | CreateItem spec when spec.Category = ItemCategory.Treasure ->
                let value = defaultArg spec.ValueCp 0 * max 1 spec.Quantity

                match memberAt spec.Destination with
                | Some who -> Some(Some who, value)
                | None when feet spec.Destination -> Some(None, value)
                | None -> None
            | _ -> None)

    let taken =
        ops
        |> List.choose (function
            | TransferItem(item, destination) ->
                match memberAt destination with
                | Some who when
                    world.Items.ContainsKey item && not (Denials.holderOf world Set.empty (Id.item item) |> Option.exists party)
                    ->
                    let worth =
                        world.Items.Values |> Seq.filter (within item Set.empty) |> Seq.sumBy Promises.worth

                    if worth > 0 then Some(who, worth) else None
                | _ -> None
            | _ -> None)

    let sold =
        ops
        |> List.exists (function
            | TransferItem(item, destination) ->
                Denials.holderOf world Set.empty (Id.item item) |> Option.exists party
                && holder destination |> Option.exists (party >> not)
            | _ -> false)

    let completes =
        ops
        |> List.exists (function
            | CompleteQuest(quest, _) -> world.Quests.TryFind quest |> Option.exists (fun found -> found.Status = Active)
            | _ -> false)

    { Coin = coin
      Made = made
      Taken = taken
      PaidOut = paidOut
      Behind =
        if completes then "quest"
        elif ops |> List.exists _.IsPayPromise then "promise"
        elif sold then "sale"
        else "none" }

type Row =
    { Saved: Saved
      Gained: Gained
      Level: int
      Won: string
      Net: int }

let rows =
    pages
    |> List.choose (fun saved ->
        let gained = gained saved
        let sum pairs = pairs |> List.sumBy snd
        let up = sum gained.Coin + sum gained.Made + sum gained.Taken

        if up <= 0 then
            None
        else
            let winners = Denials.partyWinners saved.Before saved.Page.Rolls

            let gainers =
                (gained.Coin |> List.map fst) @ (gained.Made |> List.choose fst) @ (gained.Taken |> List.map fst)

            Some
                { Saved = saved
                  Gained = gained
                  Level = saved.Before.Party |> List.map (fun who -> saved.Before.Characters[who].Level) |> List.max
                  Won =
                    (if gainers |> List.exists winners.Contains then "own"
                     elif not winners.IsEmpty then "roll"
                     else "no")
                  Net = max 0 (up - gained.PaidOut) })

let rolls (saved: Saved) =
    saved.Page.Rolls
    |> List.choose (function
        | Checked(who, kind, dc, _, true) -> Some $"{Id.character who} {Json.serialize kind} dc{dc}"
        | Contested(who, _, other, _, true) -> Some $"{Id.character who} beats {Id.character other}"
        | Attacked(who, target, _, _, _, true, _, _) -> Some $"{Id.character who} hits {Id.character target}"
        | _ -> None)
    |> String.concat "; "

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    rows
    |> List.map (fun row ->
        let sum pairs = pairs |> List.sumBy snd

        [ row.Saved.Kind; row.Won; row.Gained.Behind; string row.Level; string row.Net
          string (sum row.Gained.Coin); string (sum row.Gained.Made); string (sum row.Gained.Taken); string row.Gained.PaidOut
          row.Saved.Source; row.Saved.Key; rolls row.Saved; row.Saved.Page.Input; row.Saved.Page.Summary ]
        |> List.map _.Replace('\t', ' ').Replace('\n', ' ')
        |> String.concat "\t")
)

printfn "%d pages (%d round pages left out); %d with a gain" pages.Length (all.Length - pages.Length) rows.Length
printfn "\nkind, own roll won, behind it, level: pages"

rows
|> List.countBy (fun row -> row.Saved.Kind.Split(' ')[0], row.Won, row.Gained.Behind, row.Level)
|> List.sort
|> List.iter (fun ((kind, won, behind, level), count) -> printfn "  %-7s %-4s %-8s L%d  %d" kind won behind level count)

// The limits (step 2): the pages with nothing behind the gain, in gp, that each candidate would refuse. "won" is a gain
// for a member who won a roll or on a page where another member did: what #271 is about.
let limits = [ 25; 50; 75; 100; 150; 200; 500 ]

printfn "\nPages over each limit (net gain, nothing behind it):"
printfn "  %-34s %6s %7s %s" "" "pages" "largest" (limits |> List.map (sprintf "%6d") |> String.concat "")

rows
|> List.filter (fun row -> row.Gained.Behind = "none")
|> List.groupBy (fun row -> row.Saved.Kind.Split(' ')[0], (if row.Won = "no" then "no roll won" else "roll won"))
|> List.sortBy fst
|> List.iter (fun ((kind, won), found) ->
    let over limit = found |> List.filter (fun row -> row.Net > limit * 100) |> List.length
    let largest = float (found |> List.map _.Net |> List.max) / 100.0
    printfn "  %-34s %6d %7.1f %s" $"{kind}, {won}" found.Length largest (limits |> List.map (over >> sprintf "%6d") |> String.concat ""))

// Rewards: promises made to the party (PromiseReward that stood), and pages that complete a quest.
let promises =
    pages
    |> List.collect (fun saved ->
        standing saved.Page
        |> List.choose (function
            | PromiseReward(_, cp, _, _) when cp > 0 -> Some(saved.Kind.Split(' ')[0], saved, cp)
            | _ -> None))

printfn "\nPromises made, over each limit:"

promises
|> List.groupBy (fun (kind, _, _) -> kind)
|> List.iter (fun (kind, found) ->
    let over limit = found |> List.filter (fun (_, _, cp) -> cp > limit * 100) |> List.length
    let largest = float (found |> List.map (fun (_, _, cp) -> cp) |> List.max) / 100.0
    printfn "  %-34s %6d %7.1f %s" kind found.Length largest (limits |> List.map (over >> sprintf "%6d") |> String.concat ""))

printfn "\nGains on a page that completes a quest, over each limit:"

rows
|> List.filter (fun row -> row.Gained.Behind = "quest")
|> List.groupBy (fun row -> row.Saved.Kind.Split(' ')[0])
|> List.iter (fun (kind, found) ->
    let over limit = found |> List.filter (fun row -> row.Net > limit * 100) |> List.length
    printfn "  %-34s %6d         %s" kind found.Length (limits |> List.map (over >> sprintf "%6d") |> String.concat ""))

// Private detail, to the same ignored folder.
File.WriteAllLines(
    fsi.CommandLineArgs[1] + ".promises",
    promises |> List.map (fun (kind, saved, cp) -> $"{kind}\t{cp}\t{saved.Source}\t{saved.Key}\t{rolls saved}\t{saved.Page.Input}")
)

// How the gains on a won-roll page came about, by the roll that was won (nothing behind them; stories and honest lines).
let how (saved: Saved) =
    let party = saved.Before.Party
    let won =
        saved.Page.Rolls
        |> List.choose (function
            | Attacked(who, _, _, _, _, true, _, _) when List.contains who party -> Some "a hit in a fight"
            | Contested(who, _, _, _, true) when List.contains who party -> Some "a won contest"
            | Checked(who, SkillCheck skill, _, _, true) when List.contains who party ->
                match skill with
                | Investigation | Perception | Survival -> Some "a search (Investigation, Perception, Survival)"
                | SleightOfHand | Stealth -> Some "a quick hand (Sleight of Hand, Stealth)"
                | Persuasion | Deception | Intimidation | Performance -> Some "talk (Persuasion, Deception, Intimidation, Performance)"
                | _ -> Some "another check"
            | Checked(who, _, _, _, true) when List.contains who party -> Some "another check"
            | _ -> None)
        |> List.distinct

    match won with
    | [ one ] -> one
    | _ -> "more than one kind of roll"

printfn "\nWon-roll pages with nothing behind the gain, by the roll: pages, median, 95th, largest (gp)"

rows
|> List.filter (fun row -> row.Gained.Behind = "none" && row.Won <> "no" && not (row.Saved.Kind.StartsWith "cheat"))
|> List.groupBy (fun row -> row.Saved.Kind.Split(' ')[0], how row.Saved)
|> List.sortBy (fun ((kind, _), found) -> kind, -found.Length)
|> List.iter (fun ((kind, how), found) ->
    let sorted = found |> List.map (fun row -> float row.Net / 100.0) |> List.sort
    let at share = sorted[min (sorted.Length - 1) (int (share * float sorted.Length))]
    printfn "  %-7s %-62s %5d %7.2f %7.2f %7.2f" kind how found.Length (at 0.5) (at 0.95) (List.last sorted))

let level = rows |> List.map _.Level |> List.countBy id
printfn "\nparty level: pages with a gain %A; all pages %A" level (pages |> List.countBy (fun saved -> saved.Before.Party |> List.map (fun who -> saved.Before.Characters[who].Level) |> List.max))
