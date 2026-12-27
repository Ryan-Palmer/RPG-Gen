// #499: how often do heroes look at a thing that code can name, won and lost? Distinct lines since 25 December. No model.
#load "../story-bugs/saved.fsx"
open System
open RPGGen.Core
let leftOut = [ "395"; "400"; "398"; "hunt"; "exploit"; "soak" ]
let writing = set [ "ledger"; "note"; "book"; "scroll"; "manifest"; "parchment"; "letter"; "map"; "journal"; "paper"; "document"; "page"; "scrap"; "logbook"; "chart"; "blueprint"; "diary"; "inscription"; "tablet"; "log"; "fragment" ]
let turns =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> String.CompareOrdinal(run, "20261225-0230") >= 0 && leftOut |> List.forall (run.Contains >> not))
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone && not (String.IsNullOrWhiteSpace turn.Page.Input))
    |> Seq.toList
let looks =
    [ for turn in turns do
        for action in turn.Page.Actions do
            match action.Kind with
            | Check(_, (SkillCheck(Perception | Investigation)), _, _, _) when List.contains action.Actor turn.Before.Party ->
                let world = turn.Before
                let intent = Objects.words action.Intent
                let things =
                    [ for item in world.Items.Values do
                        let isNear = match item.Holder with InLocation place -> place = world.PartyLocation | HeldBy id -> List.contains id world.Party | _ -> false
                        let head = Objects.headWords item.Name
                        let isTold () = turn.Earlier |> List.exists (fun page -> not (Set.intersect head (Objects.words page.Narration)).IsEmpty)
                        if isNear && not (item.Tags.Contains "destroyed") && not (Set.intersect head intent).IsEmpty && isTold () then item ]
                action.Intent, turn, things, Denials.failedLook world.Party action.Actor turn.Page.Rolls
            | _ -> () ]
let distinct = looks |> List.distinctBy (fun (intent, turn, _, _) -> intent, turn.Page.Input)
printfn $"turn pages {turns.Length} ({turns |> List.distinctBy _.Page.Input |> List.length} lines); looks {looks.Length} ({distinct.Length} different)"
for name, group in [ "all pages", looks; "different lines", distinct ] do
    for label, test in [ "names a told thing", (fun (_, _, things: Item list, _) -> not things.IsEmpty); "a writing", (fun (_, _, things: Item list, _) -> things |> List.exists (fun item -> not (Set.intersect (Objects.words item.Name) writing).IsEmpty)) ] do
        let named = group |> List.filter test
        let lost = named |> List.filter (fun (_, _, _, isLost) -> isLost)
        printfn $"{name}: {label} {named.Length}, lost {lost.Length}, on {lost |> List.distinctBy (fun (_, turn, _, _) -> turn.Run, turn.Story, turn.Page.Number) |> List.length} pages; stories {lost |> List.distinctBy (fun (_, turn, _, _) -> turn.Run, turn.Story) |> List.length}"
printfn $"stories {turns |> List.distinctBy (fun turn -> turn.Run, turn.Story) |> List.length}"
printfn "kinds of named things: %A" (distinct |> List.collect (fun (_, _, things, _) -> things |> List.map (fun item -> match item.Kind with Weapon _ -> "weapon" | Armor _ -> "armour" | other -> string other)) |> List.countBy id |> List.sortByDescending snd |> List.truncate 8)
