// Plain ability checks in saved pages (#351): what the reason opens with, and whether the hero is trained in a skill of
// that ability, so that the plain check costs them something. No model. Usage: dotnet fsi checks.fsx <first stamp> <out.txt>
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1
let runs = "I:/Repos/RPGGen/evals/runs"

let rows =
    Directory.GetDirectories runs
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, args[0]) >= 0 && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        let stories = try Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.defaultValue [] with _ -> []

        [| for _, _, pages in stories do
               let worlds = Pacing.worldsOf pages |> Array.ofList

               for index in 1 .. min pages.Length worlds.Length - 1 do
                   let page = pages[index]

                   for action in page.Interpreted |> Option.map _.Answer |> Option.defaultValue [] do
                       match action.Kind, worlds[index - 1].Characters.TryFind action.Actor with
                       | Check(reason, check, difficulty, _, _), Some hero ->
                           {| Reason = reason; Check = check; Hero = hero; Intent = action.Intent; Input = page.Input
                              DC = difficulty; Fight = page.Round.IsSome; Run = Path.GetFileName run |}
                       | _ -> () |])
    |> Array.distinctBy (fun row -> row.Input, row.Intent, row.Reason, row.Check)

let opens (skill: string) (reason: string) = Regex.IsMatch(reason, $"^{skill}", RegexOptions.IgnoreCase)

printfn "checks, each once: %d" rows.Length
for skill in [ "Athletics"; "Acrobatics"; "Stealth"; "Sleight" ] do
    let named = rows |> Array.filter (fun row -> opens skill row.Reason)
    printfn "reason opens with %s: %d, %A" skill named.Length (named |> Array.countBy _.Check)

let skillsOf ability =
    match ability with
    | Strength -> [ Athletics ]
    | Dexterity -> [ Acrobatics; Stealth; SleightOfHand ]
    | _ -> []

let plain = rows |> Array.choose (fun row -> match row.Check with AbilityCheck ability -> Some(row, ability) | _ -> None)
let trained (hero: Character) ability = skillsOf ability |> List.filter hero.SkillProficiencies.Contains
printfn "plain: %d, by ability %A" plain.Length (plain |> Array.countBy snd)
let costs = plain |> Array.filter (fun (row, ability) -> not (trained row.Hero ability).IsEmpty)
printfn "plain, of a hero trained in a skill of that ability: %d (outside a fight %d)" costs.Length (costs |> Array.filter (fun (row, _) -> not row.Fight) |> _.Length)

File.WriteAllLines(args[1],
    costs |> Array.map (fun (row, ability) -> $"{row.Run}\t{ability}\t{trained row.Hero ability}\tfight={row.Fight}\t{row.Reason}\t| {row.Intent}\t| {row.Input}"))
