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
printfn "against: %A; recent %A; others won %d; known lines a page %.1f" (against one) (against recent) (one |> List.filter _.OthersWon |> List.length) (one |> List.averageBy (fun l -> float (known l.Turn).Length))
match List.ofArray fsi.CommandLineArgs[1..] with
| [ packet; key ] ->
    let drawn = List.truncate 80 older @ List.truncate 80 recent |> List.sortBy (fun l -> sha ("order" + l.Turn.Run + l.Intent)) |> List.indexed
    let block (i, l) =
        let lines = known l.Turn |> List.mapi (fun n line -> $"{n + 1}. {line}") |> String.concat "\n"
        let last = List.last l.Turn.Earlier
        $"## L{i + 1:D3}\nTHE PAGE BEFORE: {last.Narration}\n\nKNOWN:\n{lines}\n\nPLAYER: {l.Turn.Page.Input}\nTHE LOOK THAT FAILED ({l.Actor}): {l.Intent}\n\nTHE PAGE THAT ANSWERED: {l.Turn.Page.Narration}\n"
    File.WriteAllText(packet, drawn |> List.map block |> String.concat "\n")
    File.WriteAllLines(key, drawn |> List.map (fun (i, l) ->
        let kind = if String.CompareOrdinal(l.Turn.Run, since) >= 0 then "recent" else "older"
        let thing = match l.Against with Some(ObstacleId id) when l.Turn.Before.Items.ContainsKey(ItemId id) -> id | _ -> "-"
        $"L{i + 1:D3}\t{kind}\t{l.OthersWon}\t{thing}\t{l.Turn.Run}|{l.Turn.Story}|{l.Turn.Page.Number}"))
    printfn "%d drawn" drawn.Length
| _ -> ()
