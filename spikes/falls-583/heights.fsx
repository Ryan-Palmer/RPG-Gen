// #583, no model: is the height of a fall that brought a standing hero down in what the Resolver read? dotnet fsi heights.fsx
#load "../story-bugs/saved.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let words = Map [ 10, "ten"; 15, "fifteen"; 20, "twenty"; 30, "thirty"; 40, "forty"; 50, "fifty"; 60, "sixty"; 90, "ninety" ]
let runs = "I:/Repos/RPGGen/evals/runs"
for folder in Directory.GetDirectories runs |> Array.sort do
    let path = Path.Combine(folder, "pages.jsonl")
    if File.Exists path && (File.ReadLines path |> Seq.exists _.Contains("\"Fall\":")) then
        match StoryJudge.readStories folder with
        | Error _ -> ()
        | Ok found ->
            for story in found do
                for turn in Saved.turns (Path.GetFileName folder, story) do
                    let falls = turn.Page.Requested |> List.choose (function Fall(who, feet, _) -> Some(who, feet) | _ -> None)
                    if (falls |> List.countBy fst |> List.exists (fun (_, count) -> count > 1)) then printfn "TWICE %s %s p%d" turn.Run turn.Story turn.Page.Number
                    for who, feet in falls do
                        match turn.Before.Characters.TryFind who with
                        | Some person when feet >= 10 && person.Hp.Current > 0 && turn.Before.Combat.IsNone && List.contains who turn.Before.Party
                                           && turn.Page.Events |> List.exists (function Damaged(id, amount, _, _, _) -> id = who && amount >= person.Hp.Current | _ -> false) ->
                            let read = Slice.resolversState false turn.Before turn.Earlier + turn.Page.Input
                            let hits = Regex.Matches(read, $@"(?i).{{0,50}}\b({feet}|{words |> Map.tryFind feet |> Option.defaultValue (string feet)})[ -](foot|feet).{{0,30}}")
                            let where = hits |> Seq.map _.Value |> Seq.truncate 1 |> Seq.tryExactlyOne |> Option.defaultValue "NOT THERE"
                            printfn "%s %s p%d %s %d/%d fall %d: %s || > %s" (turn.Run.Substring(0, 26 |> min turn.Run.Length)) turn.Story turn.Page.Number (Id.character who) person.Hp.Current person.Hp.Max feet (where.Trim()) turn.Page.Input
                        | _ -> ()
