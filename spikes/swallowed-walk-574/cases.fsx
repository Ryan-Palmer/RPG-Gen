// #574: the lines that the question is asked about, by the rule itself (WalkStep.candidate) on the saved acts and dice. No model.
//   dotnet fsi spikes/swallowed-walk-574/cases.fsx <runs folder> <out folder>
// tune: both rehearsals' own stories. gate: every other story since 22 December, each line once; nobody on this ticket reads
// them before the question is frozen. Writes <half>.tsv (id, run, story, page, here, place, moved) and
// cases-<half>-<n>.md for blind readers (story text: keep it in .run).
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let isTune (run: string) = run.Contains "play-28" && not (run.Contains "unseen")
let isGate (run: string) =
    String.CompareOrdinal(run, "20261222") > 0 && not (isTune run) && [ "hunt"; "exploit"; "replay" ] |> List.forall (run.Contains >> not)

let casesOf (isWanted: string -> bool) =
    Saved.stories runs
    |> Seq.filter (fst >> isWanted)
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone && not (String.IsNullOrWhiteSpace turn.Page.Input))
    |> Seq.choose (fun turn ->
        WalkStep.candidate turn.Earlier turn.Before turn.Page.Actions turn.Page.Rolls turn.Page.Input |> Option.map (fun place -> turn, place))
    |> List.ofSeq
    |> List.distinctBy (fun (turn, _) -> turn.Page.Input)

let packet (id: string, (turn: Saved.Turn, place: LocationId)) =
    let seen = PlayersView.seen turn.Earlier "" turn.Before
    let here = seen.World.Locations[turn.Before.PartyLocation]
    let last = (List.last turn.Earlier).Narration.Trim()
    let heroes = turn.Before.Party |> List.map (fun who -> turn.Before.Characters[who].Name) |> String.concat ", "
    $"\n## {id}\nHeroes: {heroes}\nThey are at: {here.Name} ({here.Description})\nThe page before ends: …{last.Substring(max 0 (last.Length - 500))}\nTHE PLAYER WRITES: {turn.Page.Input}\nThe place asked about: {World.placeName turn.Before place}\n"

let write half letter parts cases =
    let mixed = Array.ofList cases
    Random(5741 + parts).Shuffle mixed
    let named = mixed |> List.ofArray |> List.mapi (fun index case -> $"{letter}{index + 1:D3}", case)
    for index, part in named |> List.splitInto parts |> List.indexed do
        File.WriteAllText($"{out}/cases-{half}-{index + 1}.md", part |> List.map packet |> String.concat "")
    File.WriteAllLines(
        $"{out}/{half}.tsv",
        named
        |> List.map (fun (id, (turn, place)) ->
            let moved = turn.Page.Events |> List.tryPick (function PartyMoved(toward, _) -> Some(Id.location toward) | _ -> None) |> Option.defaultValue "-"
            String.concat "\t" [ id; turn.Run; turn.Story; string turn.Page.Number; Id.location turn.Before.PartyLocation; Id.location place; moved ]))
    printfn $"{half}: {named.Length} lines"

/// The lines that the rule would ask about if a hero had rolled: where nobody did, or where the way was lost.
let named (turn: Saved.Turn) =
    let look: PlannedAction = { Actor = turn.Before.Party.Head; Intent = "looks"; Kind = Check("", SkillCheck Perception, Medium, Normal, None) }
    WalkStep.candidate turn.Earlier turn.Before [ look ] [] turn.Page.Input |> Option.map (fun place -> turn, place)

let isButton (turn: Saved.Turn) = [ "We go to "; "We go back to " ] |> List.exists turn.Page.Input.StartsWith

let first = casesOf isGate
let tune = casesOf isTune
if fsi.CommandLineArgs.Length > 3 then
    // The second gate (section 7): lines not asked before. First those the rule asks about, all from before 22 December;
    // then, by chance, lines that name a place near by where it would not ask, for the question itself.
    let asked = first @ tune |> List.map (fun (turn, _) -> turn.Page.Input) |> Set.ofList
    let isNew (turn: Saved.Turn) = not (isTune turn.Run || asked.Contains turn.Page.Input || isButton turn)
    let real = casesOf (isGate >> not) |> List.filter (fst >> isNew)
    let realWords = real |> List.map (fun (turn, _) -> turn.Page.Input) |> Set.ofList
    let more =
        Saved.stories runs
        |> Seq.collect Saved.turns
        |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone && isNew turn && not (realWords.Contains turn.Page.Input) && not (String.IsNullOrWhiteSpace turn.Page.Input))
        |> Seq.choose named
        |> List.ofSeq
        |> List.distinctBy (fun (turn, _) -> turn.Page.Input)
        |> Array.ofList
    Random(5742).Shuffle more
    printfn $"{real.Length} that the rule asks about, {more.Length} others"
    real @ (more |> List.ofArray |> List.truncate (max 0 (240 - real.Length))) |> write "gate-2" "K" 2
else
    first |> write "gate" "H" 2
    tune |> write "tune" "U" 1
