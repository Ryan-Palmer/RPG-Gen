// #499: every failed look in the saved runs since 22 December, with what was known before it. No model.
// dotnet fsi looks.fsx [<packet.md> <key.tsv>]
#load "../story-bugs/saved.fsx"
open System
open System.IO
open System.Text
open RPGGen.Core
open RPGGen.Engine
let runs = "I:/Repos/RPGGen/evals/runs"
let leftOut = [ "395"; "400"; "398"; "hunt"; "exploit"; "soak" ]
type Look = { Turn: Saved.Turn; Actor: string; Intent: string; Against: ObstacleId option; OthersWon: bool }
let looks =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> String.CompareOrdinal(run, "20261222") >= 0 && leftOut |> List.forall (run.Contains >> not))
    |> Seq.collect Saved.turns
    |> Seq.filter (fun t -> t.Page.Round.IsNone && t.Before.Combat.IsNone && not (String.IsNullOrWhiteSpace t.Page.Input))
    |> Seq.collect (fun t ->
        t.Page.Actions |> List.choose (fun action ->
            match action.Kind with
            | Check(_, (SkillCheck Perception | SkillCheck Investigation), _, _, against) when Denials.failedLook t.Before.Party action.Actor t.Page.Rolls ->
                Some { Turn = t; Actor = t.Before.Characters[action.Actor].Name; Intent = action.Intent; Against = against
                       OthersWon = Denials.partyWon t.Before t.Page.Rolls }
            | _ -> None))
    |> Seq.toList
/// What the state holds that can be looked at where they are: things here and carried, facts, lore.
let known (t: Saved.Turn) =
    let world = t.Before
    [ for item in world.Items.Values do
        match item.Holder with
        | InLocation place when place = world.PartyLocation -> $"{item.Name}: {item.Description}"
        | HeldBy id when List.contains id world.Party && item.Description <> "" -> $"{item.Name} (carried): {item.Description}"
        | _ -> ()
      yield! world.Facts.Values
      yield! world.Lore ] |> List.distinct
let sha (text: string) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("499 " + text)))
let one = looks |> List.sortBy (fun l -> sha (l.Turn.Run + l.Turn.Story + string l.Turn.Page.Number + l.Intent)) |> List.distinctBy _.Intent |> List.distinctBy _.Turn.Page.Input
// Since both writers read the last page (#393).
let since = "20261225-0230"
let recent, older = one |> List.partition (fun l -> String.CompareOrdinal(l.Turn.Run, since) >= 0)
printfn "failed looks %d, on %d pages; different %d, of them since #393 %d" looks.Length (looks |> List.distinctBy (fun l -> l.Turn.Run, l.Turn.Story, l.Turn.Page.Number) |> List.length) one.Length recent.Length
let against (ls: Look list) = ls |> List.countBy (fun l -> match l.Against with None -> "nothing" | Some(ObstacleId id) -> (if l.Turn.Before.Items.ContainsKey(ItemId id) then "a thing" else "a way or person"))

// --- 27 December: does the look's own intent name a thing that is here or carried, by code? ---
let named (l: Look) =
    let world = l.Turn.Before
    let intent = Objects.words l.Intent
    world.Items.Values
    |> Seq.filter (fun item ->
        let isNear =
            match item.Holder with
            | InLocation place -> place = world.PartyLocation
            | HeldBy id -> List.contains id world.Party
            | _ -> false
        let head = Objects.headWords item.Name
        isNear && not (item.Tags.Contains "destroyed") && not head.IsEmpty && not (Set.intersect head intent).IsEmpty)
    |> List.ofSeq
/// Has a page before this one spoken of it by its head word?
let told (l: Look) (item: Item) =
    let head = Objects.headWords item.Name
    l.Turn.Earlier |> List.exists (fun page -> not (Set.intersect head (Objects.words page.Narration)).IsEmpty)
let tagged (l: Look) =
    let world = l.Turn.Before
    let intent = Objects.words l.Intent
    world.Locations.TryFind world.PartyLocation |> Option.map (fun place -> place.Tags |> Set.filter (fun tag -> not (Set.intersect (Objects.headWords tag) intent).IsEmpty) |> List.ofSeq) |> Option.defaultValue []
for name, set in [ "older", older; "recent", recent ] do
    let n = set |> List.filter (named >> List.isEmpty >> not)
    let t = n |> List.filter (fun l -> named l |> List.exists (told l))
    let g = set |> List.filter (tagged >> List.isEmpty >> not)
    printfn "%s: %d looks; names a thing here or carried %d, told before %d; names a tag of the place %d" name set.Length n.Length t.Length g.Length
// The sample: recent looks that were not in the first 160; 80 that name a told thing, 80 that do not. dotnet fsi named.fsx <folder>
match List.ofArray fsi.CommandLineArgs[1..] with
| [ folder ] ->
    let read = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "key.tsv")) |> Array.map (fun line -> (line.Split '\t')[4]) |> Set.ofArray
    let fresh = recent |> List.filter (fun l -> not (read.Contains $"{l.Turn.Run}|{l.Turn.Story}|{l.Turn.Page.Number}"))
    let names, others = fresh |> List.partition (fun l -> named l |> List.exists (told l))
    printfn "fresh %d: names %d, others %d" fresh.Length names.Length others.Length
    let drawn = List.truncate 80 names @ List.truncate 80 others |> List.sortBy (fun l -> sha ("order2" + l.Turn.Run + l.Intent)) |> List.indexed
    let block (i, l) =
        let last = List.last l.Turn.Earlier
        let lines = known l.Turn |> List.mapi (fun n line -> $"{n + 1}. {line}") |> String.concat "\n"
        $"## N{i + 1:D3}\nTHE PAGE BEFORE: {last.Narration}\n\nKNOWN:\n{lines}\n\nPLAYER: {l.Turn.Page.Input}\nTHE LOOK THAT FAILED ({l.Actor}): {l.Intent}\n\nTHE PAGE THAT ANSWERED: {l.Turn.Page.Narration}\n"
    for part, blocks in drawn |> List.chunkBySize 80 |> List.indexed do
        for reader in [ "a"; "b" ] do
            let home = Path.Combine(folder, $"{reader}{part + 1}")
            Directory.CreateDirectory home |> ignore
            File.WriteAllText(Path.Combine(home, "cases.md"), blocks |> List.map block |> String.concat "\n")
            File.Copy(Path.Combine(__SOURCE_DIRECTORY__, "named-brief.md"), Path.Combine(home, "brief.md"), true)
    File.WriteAllLines(Path.Combine(__SOURCE_DIRECTORY__, "named-key.tsv"), drawn |> List.map (fun (i, l) ->
        let things = named l |> List.filter (told l) |> List.map _.Name |> String.concat "; "
        $"N{i + 1:D3}\t{things}\t{l.OthersWon}\t{l.Turn.Run}|{l.Turn.Story}|{l.Turn.Page.Number}"))
| _ -> ()
