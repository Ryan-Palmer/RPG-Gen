/// #574, #544: typed lines that go to a known place near by, by the rule in play (`PartyMove.saysGoingTo`) asked of every
/// known place instead of only those a way was told to; what else the line holds, and what the log did. No model.
///   dotnet fsi spikes/walk-and-act-574/count.fsx <runs folder> <out.tsv: holds the lines, keep it in .run>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let going =
    Regex(@"(?i)\b(follows?|heads?|go(es)?|returns?|walks?|runs?|rush(es)?|moves?|continues?|makes? for|leaves?|travels?|sets? (out|off)|back to|towards?|steps?|climbs?|enters?|hurr(y|ies)|races?|chases?|descends?|creeps?|sneaks?)\b")

let isButton (words: string) = [ "We go to "; "We go back to " ] |> List.exists words.StartsWith && words.Length < 80 && not (words.Contains " and ")
let clean (text: string) = text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')

/// The words without what says how they walk: the dice for it would stay, since the party only moves first.
let plain (words: string) =
    let walk = Regex.Replace(words, @"(?i)\b(creep|sneak)(s?)\b", "walk$2")
    Regex.Replace(walk, @"(?i),? ?\b(moving |staying |keeping )?(quiet(ly)?|silent(ly)?|careful(ly)?|cautious(ly)?|low|unseen|unnoticed)\b", "")

let rowOf (turn: Saved.Turn) =
    let world, words = turn.Before, turn.Page.Input
    let seen = PlayersView.seenOnMap turn.Earlier world
    let named =
        world.Locations.Values
        |> Seq.filter (fun place -> place.Id <> world.PartyLocation && not (seen.Unknown.Contains place.Id))
        |> Seq.map (fun place -> place.Id, StoryArc.bareName place.Name)
        |> Seq.filter (fun (_, name) -> name <> "" && words.Contains(name, StringComparison.OrdinalIgnoreCase))
        |> Seq.sortByDescending (snd >> String.length)
        |> List.ofSeq
    if named.IsEmpty || not (going.IsMatch words) then None
    else
        let fires = named |> List.tryFind (fun (place, _) -> PartyMove.saysGoingTo turn.Earlier world words place)
        let quiet = named |> List.tryFind (fun (place, _) -> PartyMove.saysGoingTo turn.Earlier world (plain words) place)
        let place, name = fires |> Option.orElse quiet |> Option.defaultValue named.Head
        let isClear =
            (Road.enemiesAt world world.PartyLocation).IsEmpty && (Road.enemiesAt world place).IsEmpty
            && (Road.captors turn.Earlier).IsEmpty && (Dangers.live turn.Earlier world).IsNone
        let after = words.Substring(words.LastIndexOf(name, StringComparison.OrdinalIgnoreCase) + name.Length).Trim(' ', '.', '!', ',')
        let near = Road.isNear turn.Earlier world place
        let isOpen =
            Pipeline.journeyOf turn.Earlier { Input = words; Answering = false; Invites = None; Toward = Some place } |> Result.isOk
        let rolled = turn.Page.Rolls |> List.exists (fun roll -> roll.IsChecked || roll.IsContested)
        let ends = (Evolve.fold world (Evolve.pageEvents turn.Page)).PartyLocation
        let log = if ends = place then "there" elif ends = world.PartyLocation then "stayed" else "elsewhere"
        let flag name isTrue = if isTrue then name else "-"
        Some [ turn.Run; turn.Story; string turn.Page.Number; flag "fires" fires.IsSome; flag "near" near; flag "open" isOpen
               flag "today" (PartyMove.goingFor turn.Earlier world words).IsSome; flag "more" (after <> ""); flag "rolled" rolled; log
               Id.location place; clean words; flag "quiet" quiet.IsSome; flag "clear" isClear
               turn.Page.Actions |> List.choose (fun action -> match action.Kind with Check(_, kind, _, _, _) -> Some(string kind) | Contest _ -> Some "contest" | _ -> None) |> String.concat "," ]

let rows =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> [ "heldout"; "n0"; "going-blind"; "sheet-2" ] |> List.forall (run.Contains >> not))
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone && not (String.IsNullOrWhiteSpace turn.Page.Input) && not (isButton turn.Page.Input))
    |> Seq.choose (fun turn -> try rowOf turn with error -> None)
    |> List.ofSeq

File.WriteAllLines(out, rows |> List.map (String.concat "\t"))
printfn $"{rows.Length} pages name a known place with a word of going"
