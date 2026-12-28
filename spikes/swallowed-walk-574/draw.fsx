// #574: players' lines off fights, for blind readers and for the question. No model.
//   dotnet build src/RPGGen.Eval; dotnet fsi spikes/swallowed-walk-574/draw.fsx <runs folder> <out folder>
// Writes packet-<half>-<n>.md (for readers: never what the log did), did.tsv (what the log did) and ids.tsv (id, run, story, page).
// The packets hold story text: keep them in .run.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1], Directory.CreateDirectory(fsi.CommandLineArgs[2]).FullName

/// Both rehearsals' own stories: all their lines, and the ones that I may read.
let isTune (run: string) = run.Contains "play-28" && not (run.Contains "unseen")
/// Lines that I do not read before the question is frozen: six new stories of the second rehearsal, all lines ...
let isUnseen (run: string) = run.Contains "play-28b-unseen"
/// ... and lines drawn by chance from the other stories since 26 December, one build's copies of whole stories left out.
let isOther (run: string) =
    String.CompareOrdinal(run, "20261226") > 0
    && [ "play-28"; "rehears"; "hunt"; "exploit"; "replay" ] |> List.forall (run.Contains >> not)

let turnsOf (isWanted: string -> bool) =
    Saved.stories runs
    |> Seq.filter (fst >> isWanted)
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn ->
        turn.Page.Round.IsNone
        && turn.Before.Combat.IsNone
        && not (String.IsNullOrWhiteSpace turn.Page.Input)
        && not (World.partyDead turn.Before))
    |> List.ofSeq

let tune = turnsOf isTune
let unseen = turnsOf isUnseen
let known = tune |> List.map _.Page.Input |> Set.ofList
let others =
    let fresh =
        turnsOf isOther
        |> List.filter (fun turn -> not (known.Contains turn.Page.Input))
        |> List.distinctBy _.Page.Input
        |> List.sortBy (fun turn -> turn.Run, turn.Story, turn.Page.Number)
        |> Array.ofList
    Random(574).Shuffle fresh
    fresh |> List.ofArray |> List.truncate 240

let moved (turn: Saved.Turn) =
    turn.Page.Events |> List.tryPick (function PartyMoved(toward, _) -> Some toward | _ -> None)

let packet (id: string, turn: Saved.Turn) =
    let seen = PlayersView.seen turn.Earlier "" turn.Before
    let here = seen.World.Locations[turn.Before.PartyLocation]
    let last = (List.last turn.Earlier).Narration.Trim()
    let places =
        [ for place in seen.World.Locations.Values do
              if place.Id <> here.Id && not (World.isRoadside turn.Before place.Id) then place.Name ]
        |> String.concat "; "
    let heroes = turn.Before.Party |> List.map (fun who -> turn.Before.Characters[who].Name) |> String.concat ", "
    $"\n## {id}\nHeroes: {heroes}\nThey are at: {here.Name} ({here.Description})\nOther known places: {places}\nThe page before ends: …{last.Substring(max 0 (last.Length - 500))}\nTHE PLAYER WRITES: {turn.Page.Input}\n"

let did (id: string, turn: Saved.Turn) =
    let page, party = turn.Page, turn.Before.Party
    let own = page.Actions |> List.filter (fun action -> List.contains action.Actor party)
    let isRolled (action: PlannedAction) = action.Kind.IsCheck || action.Kind.IsContest || action.Kind.IsAttack
    let isLook (action: PlannedAction) =
        match action.Kind with
        | Check(_, SkillCheck(Perception | Investigation), _, _, _) -> true
        | _ -> false
    let lost =
        page.Rolls
        |> List.filter (function
            | Checked(who, _, _, _, isWon) -> not isWon && List.contains who party
            | Contested(who, _, _, _, isWon) -> not isWon && List.contains who party
            | _ -> false)
    [ id
      moved turn |> Option.map Id.location |> Option.defaultValue "-"
      Id.location turn.Before.PartyLocation
      string own.Length
      string (own |> List.filter isRolled |> List.length)
      string (own |> List.filter isLook |> List.length)
      string (own |> List.filter _.Kind.IsImpossible |> List.length)
      string lost.Length
      (if Denials.foundNothing turn.Before page.Rolls then "nothing" elif party |> List.exists (fun who -> Denials.failedLook party who page.Rolls) then "look" else "-")
      (if page.Rejected.IsEmpty then "-" else "rejected")
      (if page.Timings |> Map.tryFind "movecheck" |> Option.exists (fun seconds -> seconds > 0.) then "asked" else "-") ]
    |> String.concat "\t"

let write half letter parts (turns: Saved.Turn list) =
    let mixed = Array.ofList turns
    Random(5740 + parts).Shuffle mixed
    let named = mixed |> List.ofArray |> List.mapi (fun index turn -> $"{letter}{index + 1:D3}", turn)
    for index, part in named |> List.splitInto parts |> List.indexed do
        File.WriteAllText($"{out}/packet-{half}-{index + 1}.md", part |> List.map packet |> String.concat "")
    printfn $"{half}: {named.Length} lines"
    named

let all = write "tune" "T" 5 tune @ write "gate" "G" 3 (unseen @ others)
File.WriteAllLines($"{out}/did.tsv", "id\tmoved\tfrom\tacts\trolled\tlooks\timpossible\tlost\tnothing\trejected\tasked" :: (all |> List.map did))
File.WriteAllLines($"{out}/ids.tsv", all |> List.map (fun (id, turn) -> $"{id}\t{turn.Run}\t{turn.Story}\t{turn.Page.Number}"))
