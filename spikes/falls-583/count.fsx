// #583, no model: every Fall that hurt somebody in the saved runs, once each. Usage, after a build: dotnet fsi count.fsx > falls.tsv
#load "../story-bugs/saved.fsx"
open System.IO
open System.Collections.Generic
open RPGGen.Core
open RPGGen.Eval
let seen = HashSet<string>()
let clean (text: string) = text.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ")
let withFalls =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let path = Path.Combine(folder, "pages.jsonl")
          if File.Exists path && (File.ReadLines path |> Seq.exists _.Contains("\"Fall\":")) then
              match StoryJudge.readStories folder with
              | Ok found -> for story in found do Path.GetFileName folder, story
              | Error _ -> () ]
let isLost (who: CharacterId) (roll: RollResult) =
    match roll with
    | Checked(actor, kind, _, _, false) when actor = who -> Some(string kind)
    | _ -> None
let checkOf (who: CharacterId) (rolls: RollResult list) =
    match rolls |> List.tryPick (isLost who), rolls |> List.exists (function Checked(actor, _, _, _, true) -> actor = who | _ -> false) with
    | Some kind, _ -> "LOST " + clean kind
    | None, true -> "won"
    | None, false -> if rolls |> List.exists (function Checked(_, _, _, _, false) -> true | _ -> false) then "lost by another" else "none"
printfn "run\tstory\tpage\twho\tcheck\tfeet\tbefore\tmax\tdamage\tlife\tfight\treason\tinput\tbeat"
for run, story in withFalls do
    for turn in Saved.turns (run, story) do
        if seen.Add(string turn.Page.Number + turn.Page.Narration) then
            for op in turn.Page.Requested do
                match op with
                | Fall(who, feet, reason) ->
                    let world = turn.Before
                    match world.Characters.TryFind who with
                    | Some person ->
                        let hurt = turn.Page.Events |> List.tryPick (function Damaged(id, amount, _, why, _) when id = who && why = reason -> Some amount | _ -> None)
                        let life = turn.Page.Events |> List.choose (function LifeChanged(id, life) when id = who -> Some(string life) | _ -> None) |> List.tryLast |> Option.defaultValue "-"
                        let side = if List.contains who world.Party then "" else "NPC "
                        printfn "%s\t%s\t%d\t%s\t%s\t%d\t%d\t%d\t%s\t%s\t%s\t%s\t%s\t%s"
                            run turn.Story turn.Page.Number (side + Id.character who) (checkOf who turn.Page.Rolls) feet person.Hp.Current person.Hp.Max
                            (hurt |> Option.map string |> Option.defaultValue "-") life (if world.Combat.IsSome || turn.Page.Round.IsSome then "fight" else "") (clean reason) (clean turn.Page.Input) (clean turn.Page.Beat)
                    | None -> ()
                | _ -> ()
